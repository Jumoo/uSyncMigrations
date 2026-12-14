using System.CommandLine;

using uSync.Migrations.Cli.Site;
using uSync.Migrations.Engine.Files;

namespace uSync.Migrations.Cli.Commands;

/// <summary>
///  commands that work on a site: status, push, upgrade, import.
/// </summary>
internal static class SiteCommands
{
    public static Command Status()
    {
        var command = new Command("status", "Show whether the site has legacy uSync files ready to migrate, and how the last import went.");

        command.SetAction(async (result, ct) =>
        {
            using var client = new MigrationsSiteClient(SiteSettings.From(result));
            var check = await client.CheckAsync(ct);
            var import = await client.ImportStatusAsync(ct);

            if (result.GetValue(Json.JsonOption))
            {
                Json.Write(new { check, import });
                return ExitCodes.Ok;
            }

            Console.WriteLine(check.HasLegacyFolder
                ? $"Legacy files: {check.LegacyFolderPath} (will upgrade into {check.LastestFolder})"
                : "Legacy files: none. Use 'usync-migrate push <zip>' to upload them.");

            if (check.IgnoredFolders.Length > 0)
                Console.WriteLine($"Ignored:      {string.Join(", ", check.IgnoredFolders)}");
            if (check.HasVersionSevenFolder)
                Output.Error("The site has a uSync/data (Umbraco 7) folder. Use the v13 edition of uSync.Migrations for those files.");
            if (check.HasDefaultFolderConfig is false)
                Output.Error("uSync on the site isn't using the default folders, so legacy folders won't be found.");

            Console.WriteLine($"Last import:  {import.State}{(import.Message is null ? "" : $" - {import.Message}")}");
            ImportErrors(import);
            return ExitCodes.Ok;
        });

        return command;
    }

    public static Command Push()
    {
        var zip = new Argument<string>("zip") { Description = "The uSync export zip from the old site." };
        var version = new Option<int?>("--version", "-v")
        {
            Description = "The uSync folder version the files came from: 8 (Umbraco 8) or 9 (Umbraco 9 - 13). Worked out from the zip if it can be."
        };
        var replace = new Option<bool>("--replace")
        {
            Description = "Replace (and back up) legacy files already on the site for this version."
        };

        var command = new Command("push", "Upload a uSync zip from an old site to the new site, ready to upgrade.")
        {
            zip, version, replace
        };

        command.SetAction(async (result, ct) =>
        {
            var path = result.GetValue(zip)!;
            if (File.Exists(path) is false) throw new CliException($"No zip file at {path}");

            // check it locally first, so we don't upload something the site will refuse.
            var files = SyncLegacyFileSet.Load(path);
            var sourceVersion = result.GetValue(version) ?? files.Version
                ?? throw new CliException("Couldn't tell which version of uSync the zip came from. Use --version 8 or --version 9.");

            if (sourceVersion < 8)
            {
                throw new CliException("These are Umbraco 7 uSync files. Use the v13 edition of uSync.Migrations " +
                    "to migrate them to Umbraco 13 first, then push the uSync/v9 folder from that site.");
            }

            using var client = new MigrationsSiteClient(SiteSettings.From(result));
            var upload = await client.UploadAsync(path, sourceVersion, result.GetValue(replace), ct);

            if (result.GetValue(Json.JsonOption))
                Json.Write(upload);
            else if (upload.Success)
                Console.WriteLine(upload.Message);
            else
                Output.Error(upload.Message ?? "Upload failed");

            return upload.Success ? ExitCodes.Ok : ExitCodes.Error;
        });

        return command;
    }

    public static Command Upgrade()
    {
        var yes = new Option<bool>("--yes", "-y")
        {
            Description = "Don't ask before upgrading (the site's current uSync folder is backed up and replaced)."
        };

        var command = new Command("upgrade", "Convert the legacy files on the site into the current uSync folder.")
        {
            yes
        };

        command.SetAction(async (result, ct) =>
        {
            using var client = new MigrationsSiteClient(SiteSettings.From(result));
            var check = await client.CheckAsync(ct);
            if (check.HasLegacyFolder is false)
                throw new CliException("The site has no legacy uSync files to upgrade. Use 'usync-migrate push <zip>' first.");

            if (result.GetValue(yes) is false
                && Confirm($"This backs up and replaces {check.LastestFolder} on the site with the upgraded files from {check.LegacyFolderPath}. Continue?") is false)
            {
                return ExitCodes.Error;
            }

            var messages = await client.UpgradeAsync(ct);

            if (result.GetValue(Json.JsonOption))
                Json.Write(messages);
            else
            {
                Console.WriteLine($"Upgraded {check.LegacyFolderPath} into {check.LastestFolder}.");
                Messages.Write(messages);
            }

            if (messages.Any(x => x.Status == "Error")) return ExitCodes.Error;
            return messages.Any(x => x.Status == "Warning") ? ExitCodes.Attention : ExitCodes.Ok;
        });

        return command;
    }

    public static Command Import()
    {
        var wait = new Option<bool>("--wait", "-w")
        {
            Description = "Wait for the import to finish, showing progress."
        };

        var command = new Command("import", "Import the upgraded files into the site (settings, then content).")
        {
            wait
        };

        command.SetAction(async (result, ct) =>
        {
            using var client = new MigrationsSiteClient(SiteSettings.From(result));
            await client.ImportAsync(ct);

            var json = result.GetValue(Json.JsonOption);
            if (result.GetValue(wait) is false)
            {
                if (json) Json.Write(new { started = true });
                else Console.WriteLine("Import started. Use 'usync-migrate status' to see how it's going.");
                return ExitCodes.Ok;
            }

            SiteImportStatus status;
            string? lastStage = null;
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
                status = await client.ImportStatusAsync(ct);

                if (json is false && status.Stage != lastStage)
                {
                    Console.WriteLine($"Importing: {status.Stage}");
                    lastStage = status.Stage;
                }

                if (status.State is not "Running") break;
            }

            if (json)
                Json.Write(status);
            else
            {
                Console.WriteLine($"{status.Message} ({status.Changes} changes, {status.Errors} errors).");
                ImportErrors(status);
                Console.WriteLine("When you're happy with the site, run a clean export in uSync.");
            }

            return status.State == "Complete" ? ExitCodes.Ok : ExitCodes.Error;
        });

        return command;
    }

    private static void ImportErrors(SiteImportStatus status)
    {
        if (status.ErrorItems is not { Count: > 0 }) return;

        Output.Heading("Import errors");
        foreach (var error in status.ErrorItems)
        {
            Output.Coloured($"  {error.ItemType,-14}", ConsoleColor.Red);
            Console.WriteLine($" {error.Name}: {error.Message}");
        }

        if (status.Errors > status.ErrorItems.Count)
            Console.WriteLine($"  ... and {status.Errors - status.ErrorItems.Count} more (see the uSync results in the backoffice)");
    }

    private static bool Confirm(string question)
    {
        if (Console.IsInputRedirected)
            throw new CliException("Not asking in a non-interactive session. Use --yes to confirm.");

        Console.Write($"{question} [y/N] ");
        var answer = Console.ReadLine();
        return answer?.Trim().Equals("y", StringComparison.OrdinalIgnoreCase) is true
            || answer?.Trim().Equals("yes", StringComparison.OrdinalIgnoreCase) is true;
    }
}
