# uSync.Migrations CLI and local UI: design

Status: phases 1 and 2 scaffolded (`src/uSync.Migrations.Engine`, `src/uSync.Migrations.Cli`).
The local UI (phase 3) and packaging (phase 4) are not started. The tool is built in CI but
not packed or published yet.

## Trying it

```powershell
dotnet run --project src/uSync.Migrations.Cli -- analyse .\usync-export.zip
```

Against a site, sign in as an API user (Users > API users, in the Administrators group):

```powershell
$env:USYNC_MIGRATE_SITE = "https://localhost:44349"
$env:USYNC_MIGRATE_CLIENT_ID = "umbraco-back-office-usync-migrate"
$env:USYNC_MIGRATE_CLIENT_SECRET = "<the API user's secret>"
dotnet run --project src/uSync.Migrations.Cli -- push .\usync-export.zip
dotnet run --project src/uSync.Migrations.Cli -- analyse
dotnet run --project src/uSync.Migrations.Cli -- upgrade --yes
dotnet run --project src/uSync.Migrations.Cli -- import --wait
```

Every command takes `--json`. Exit codes: 0 fine, 1 needs attention, 2 error.

## Why

- The backoffice Migrate tab only helps people who already have a v17 site with the package
  installed, and who find the tab.
- A command line tool works the same for a person, a CI job, or an AI agent. With `--json`
  output and stable exit codes, Claude Code (or anything else) can run a migration, read the
  inventory, and write the missing migrators.
- A local web UI served by the same tool gives people the guided, step-by-step screen without
  an Electron app to sign, package and update.

## What runs where today

| Piece | Needs a running Umbraco site? |
| --- | --- |
| Finding the uSync files in a zip (`SyncLegacyZipReader`) | No |
| Inventory of items and property editors (`SyncMigrationInventoryBuilder`) | No, but the migrator lookup does |
| Knowing which migrators exist (uSync `ConfigurationSerializerCollection`) | Yes (DI, installed packages) |
| File upgraders (grid, macros) | Yes (serializers, content type lookups) |
| Value migration during import | Yes (uSync import, Umbraco services) |

So a fully offline migration means pulling the uSync serializers out of Umbraco's DI. That is
the big, slow refactor. Most of the value doesn't need it.

## Recommendation: a client over the site, with an offline analyse

The CLI and local UI talk to a v17 site that has uSync.Migrations installed, through the same
API the backoffice tab uses, signed in as an Umbraco **API user** (client credentials). The
site does the migration, so there is one engine, and it knows what is installed.

The site-free parts move to a small `uSync.Migrations.Engine` project with no Umbraco
references, so `analyse` also works offline (no site), with less detail.

### Commands

```text
usync-migrate analyse <zip|folder> [--json]          offline: items, editors, v7 detection
usync-migrate analyse --site <url>                   full inventory of the files on the site
usync-migrate push <zip> --version 8|9 [--replace]   upload the files to the site
usync-migrate upgrade [--json]                       run the upgraders on the site
usync-migrate import [--wait]                        import settings then content, show progress
usync-migrate status                                 legacy files on the site, last import and its errors
usync-migrate ui [--port 5050]                       open the local web UI in the browser (not built yet)
```

- Site details come from `--site`, plus `USYNC_MIGRATE_CLIENT_ID` and
  `USYNC_MIGRATE_CLIENT_SECRET` env vars (or user secrets). Never secrets on the command line.
- Exit codes: `0` fine, `1` warnings (unknown editors), `2` errors. Agents and CI can gate on them.
- `--json` on every command, with the same shapes the backoffice API returns.

### Local UI

- `usync-migrate ui` starts Kestrel on localhost and opens the browser.
- The page is the same Lit components as the backoffice tab (get started, upload, inventory,
  results), built against `@umbraco-ui/uui` directly rather than the backoffice, so the two
  screens stay in step.
- The UI calls the tool's own local endpoints, which call the site. The browser never holds the
  API user's secret.

### Site-side changes needed

- An import status endpoint the CLI can poll (the backoffice uses SignalR for progress). Done:
  `import-status`, with the failed items.
- Docs for creating the API user and adding it to the Administrators group (the endpoints
  require admin access).
- Optional: let `upgrade` return the converted files as a zip, so people can review or commit
  them before importing.

## Where AI fits

- `analyse --json` lists every editor with no migrator. An agent can take that list, look at
  the legacy files, and write a `IConfigurationSerializer` / value mapper for it. That is what
  the dev.to author did by hand with ChatGPT.
- Ship a `SKILL.md` in the tool package that tells an agent the steps, the commands and what the
  statuses mean.
- The fixture harness (Claude builds matching v13 and v17 sites, diffs the uSync output) gives
  the golden files to test those generated migrators against.

## Phases

| Phase | What | Rough size |
| --- | --- | --- |
| 1 | `uSync.Migrations.Engine` project (zip reader, inventory, editor lists); offline `analyse` | 1 week |
| 2 | API user auth, `push`, `analyse --site`, `upgrade`, `import --wait`, import status endpoint | 1-2 weeks |
| 3 | Local UI (`ui` command), components shared with the backoffice tab | 1-2 weeks |
| 4 | Pack as a `dotnet tool` on NuGet, docs, agent skill | 2-3 days |

Later, if offline conversion turns out to matter: move serializers that don't need Umbraco
services into the engine one by one, so `convert <zip> -o out/` can run without a site.

## Decisions needed

1. Tool name: `usync-migrate`?
2. Auth: API user only, or also a device-code sign-in for people who don't want to make an API user?
3. Does the local UI reuse the backoffice components (shared package), or is it its own small app?
