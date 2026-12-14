using System.CommandLine;

using uSync.Migrations.Cli.Site;
using uSync.Migrations.Engine.Files;
using uSync.Migrations.Engine.Inventory;

namespace uSync.Migrations.Cli.Commands;

/// <summary>
///  analyse legacy uSync files: a local zip or folder (offline), or the files already on a site.
/// </summary>
internal static class AnalyseCommand
{
    public static Command Create()
    {
        var path = new Argument<string?>("path")
        {
            Description = "A uSync zip or folder to analyse. Leave it out to analyse the files already on the site (--site).",
            Arity = ArgumentArity.ZeroOrOne
        };

        var command = new Command("analyse", "Show what's in legacy uSync files, and what will happen to each property editor.")
        {
            path
        };
        command.Aliases.Add("analyze");

        command.SetAction((result, ct) =>
        {
            var source = result.GetValue(path);
            return source is null
                ? AnalyseSiteAsync(result, ct)
                : Task.FromResult(AnalyseLocal(result, source));
        });

        return command;
    }

    private static int AnalyseLocal(ParseResult result, string path)
    {
        var json = result.GetValue(Json.JsonOption);
        var files = SyncLegacyFileSet.Load(path);

        if (files.Version == 7)
        {
            // still worth showing the inventory, but they need the v13 edition.
            if (json is false)
            {
                Output.Error("These are Umbraco 7 uSync files. This version of uSync.Migrations can't convert them: " +
                    "use the v13 edition to migrate them to Umbraco 13 first.");
            }
        }

        var inventory = new SyncMigrationInventoryBuilder(findMigrator: null)
            .Build(files.Root.Length == 0 ? files.Source : $"{files.Source}/{files.Root}", files.Files.Select(x => x.Node));

        if (json)
        {
            Json.Write(new
            {
                source = files.Source,
                root = files.Root,
                version = files.Version,
                unreadable = files.Unreadable,
                inventory
            });
        }
        else
        {
            Console.WriteLine($"Source:  {files.Source}");
            Console.WriteLine($"Root:    {(files.Root.Length == 0 ? "(top)" : files.Root)}");
            Console.WriteLine($"Version: {(files.Version is null ? "unknown" : $"uSync v{files.Version}")}");
            if (files.Unreadable.Count > 0)
                Output.Error($"{files.Unreadable.Count} file(s) couldn't be read: {string.Join(", ", files.Unreadable.Take(5))}");

            Output.Inventory(inventory);
        }

        if (files.Version == 7) return ExitCodes.Attention;
        return Output.ExitCodeFor(inventory);
    }

    private static async Task<int> AnalyseSiteAsync(ParseResult result, CancellationToken ct)
    {
        using var client = new MigrationsSiteClient(SiteSettings.From(result));

        var check = await client.CheckAsync(ct);
        if (check.HasLegacyFolder is false)
        {
            throw new CliException("The site has no legacy uSync files to analyse. " +
                "Use 'usync-migrate push <zip>' to put them there, or pass a local zip or folder.");
        }

        var inventory = await client.InventoryAsync(ct);
        var messages = await client.AnalyseAsync(ct);

        if (result.GetValue(Json.JsonOption))
        {
            Json.Write(new { check.LegacyFolderPath, inventory, messages });
        }
        else
        {
            Console.WriteLine($"Site folder: {check.LegacyFolderPath}");
            Output.Inventory(inventory);
            Messages.Write(messages);
        }

        var code = Output.ExitCodeFor(inventory);
        return messages.Any(x => x.Status is "Warning" or "Error") ? Math.Max(code, ExitCodes.Attention) : code;
    }
}

internal static class Messages
{
    public static void Write(IReadOnlyCollection<SiteUpgradeMessage> messages)
    {
        var shown = messages.Where(x => x.Status != "Success").ToList();
        if (shown.Count == 0) return;

        Output.Heading("Messages");
        foreach (var message in shown)
        {
            Output.Coloured($"  {message.Status,-8}", message.Status switch
            {
                "Error" => ConsoleColor.Red,
                "Warning" => ConsoleColor.Yellow,
                _ => ConsoleColor.Gray
            });
            Console.WriteLine($" {message.FileName}: {message.Message}");
        }
    }
}
