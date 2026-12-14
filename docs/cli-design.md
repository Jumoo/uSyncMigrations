# uSync.Migrations CLI and local UI: design

Status: phases 1 and 2 scaffolded (`src/uSync.Migrations.Engine`, `src/uSync.Migrations.Cli`),
phase 3 (the local UI) started: `usync-migrate ui` works end to end against a test site.
Packaging (phase 4) is not started. The tool is built in CI but not packed or published yet,
and CI doesn't build the UI's front end yet.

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

The step-by-step screen in the browser (build its front end once first):

```powershell
cd src/uSync.Migrations.Cli/ui-client
npm ci
npm run build
cd ../../..
dotnet run --project src/uSync.Migrations.Cli -- ui
```

With the `USYNC_MIGRATE_*` variables set it connects straight away; otherwise it asks for the
site and the API user on the page.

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
usync-migrate ui [--port N] [--no-browser]           open the step-by-step screen in the browser
```

- Site details come from `--site`, plus `USYNC_MIGRATE_CLIENT_ID` and
  `USYNC_MIGRATE_CLIENT_SECRET` env vars (or user secrets). Never secrets on the command line.
- Exit codes: `0` fine, `1` warnings (unknown editors), `2` errors. Agents and CI can gate on them.
- `--json` on every command, with the same shapes the backoffice API returns.

### Local UI

- `usync-migrate ui` starts Kestrel on `127.0.0.1` (a free port unless `--port` is given) and
  opens the browser. Code: `src/uSync.Migrations.Cli/Ui`.
- The front end is its own small Lit app in `src/uSync.Migrations.Cli/ui-client`, built with
  `@umbraco-ui/uui` (no backoffice), into the tool's `wwwroot` (git ignored, like the
  backoffice bundle). It follows the backoffice tab: same steps, same inventory table and
  status labels, but the components are copies, not shared (decision 3 below).
- Six steps: pick the old site's zip (analysed on this machine by the engine, nothing sent),
  connect to the new site, send the files, analyse against the site, upgrade, import (polls
  `import-status` and lists the failed items).
- The page calls the tool's local API, which calls the site. The API user's secret is held in
  the tool's memory only: never written to disk and never sent back to the page.
- The local API needs a random token, passed to the browser in the URL fragment (so it's not in
  logs or history), then kept in session storage. Requests without it get 401, and the Host
  header must be the loopback address, so other web pages (and DNS rebinding) can't drive it.
- An uploaded zip goes to a temp folder that is deleted when the tool exits.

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
   For now it's its own small app with copies of the inventory and messages views. A shared
   package is worth it once the screens settle.
