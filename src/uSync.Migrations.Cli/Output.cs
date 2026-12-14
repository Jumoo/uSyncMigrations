using System.CommandLine;
using System.Text.Json;
using System.Text.Json.Serialization;

using uSync.Migrations.Engine.Inventory;

namespace uSync.Migrations.Cli;

/// <summary>
///  exit codes, so scripts, CI and agents can act on the result.
/// </summary>
internal static class ExitCodes
{
    /// <summary>everything is fine</summary>
    public const int Ok = 0;

    /// <summary>it worked, but something needs a person (unknown editors, warnings)</summary>
    public const int Attention = 1;

    /// <summary>it didn't work</summary>
    public const int Error = 2;
}

/// <summary>
///  a problem we can explain to the user (no stack trace needed).
/// </summary>
internal sealed class CliException(string message) : Exception(message);

internal static class Json
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static readonly Option<bool> JsonOption = new("--json")
    {
        Description = "Write the result as JSON (for scripts and agents).",
        Recursive = true
    };

    public static void Write<T>(T value)
        => Console.WriteLine(JsonSerializer.Serialize(value, Options));
}

internal static class Output
{
    public static void Heading(string text)
    {
        Console.WriteLine();
        Console.WriteLine(text);
        Console.WriteLine(new string('-', text.Length));
    }

    public static void Error(string message)
    {
        var colour = Console.ForegroundColor;
        Console.ForegroundColor = ConsoleColor.Red;
        Console.Error.WriteLine(message);
        Console.ForegroundColor = colour;
    }

    public static void Coloured(string text, ConsoleColor colour)
    {
        var current = Console.ForegroundColor;
        Console.ForegroundColor = colour;
        Console.Write(text);
        Console.ForegroundColor = current;
    }

    public static void Inventory(SyncMigrationInventory inventory)
    {
        Heading("Items");
        foreach (var item in inventory.Items)
            Console.WriteLine($"  {item.ItemType,-20} {item.Count,6}");

        Heading("Property editors");
        var width = Math.Max(20, inventory.Editors.Select(x => x.EditorAlias.Length).DefaultIfEmpty(0).Max());

        foreach (var editor in inventory.Editors)
        {
            Console.Write($"  {editor.EditorAlias.PadRight(width)}  ");
            Coloured($"{StatusLabel(editor.Status),-16}", StatusColour(editor.Status));
            Console.Write($"  {editor.DataTypes.Count} datatypes, {editor.PropertyCount} properties");
            if (editor.Status == SyncEditorMigrationStatus.Converted)
                Console.Write($"  -> {editor.TargetEditorAlias}");
            Console.WriteLine();
        }

        Console.WriteLine();
        foreach (var line in Summary(inventory))
            Console.WriteLine(line);
    }

    public static IEnumerable<string> Summary(SyncMigrationInventory inventory)
    {
        var needsV13 = inventory.Editors.Count(x => x.Status == SyncEditorMigrationStatus.NeedsV13Edition);
        var unknown = inventory.Editors.Count(x => x.Status == SyncEditorMigrationStatus.Unknown);
        var unchecked_ = inventory.Editors.Count(x => x.Status == SyncEditorMigrationStatus.Unchecked);

        if (needsV13 > 0)
            yield return $"{needsV13} editor(s) can only be migrated by the v13 edition of uSync.Migrations. Migrate to Umbraco 13 first.";
        if (unknown > 0)
            yield return $"{unknown} editor(s) have no migrator and aren't installed on the site.";
        if (unchecked_ > 0)
            yield return $"{unchecked_} editor(s) weren't checked against a site. Use --site to see which have migrators.";
        if (needsV13 + unknown + unchecked_ == 0)
            yield return "Every editor has a migrator, or will import as it is.";
    }

    public static int ExitCodeFor(SyncMigrationInventory inventory)
        => inventory.Editors.Any(x => x.Status is SyncEditorMigrationStatus.NeedsV13Edition or SyncEditorMigrationStatus.Unknown)
            ? ExitCodes.Attention
            : ExitCodes.Ok;

    private static string StatusLabel(SyncEditorMigrationStatus status) => status switch
    {
        SyncEditorMigrationStatus.Safe => "as is",
        SyncEditorMigrationStatus.Converted => "converted",
        SyncEditorMigrationStatus.Updated => "updated",
        SyncEditorMigrationStatus.NeedsV13Edition => "needs v13 edition",
        SyncEditorMigrationStatus.Unknown => "unknown",
        SyncEditorMigrationStatus.Unchecked => "unchecked",
        _ => status.ToString()
    };

    private static ConsoleColor StatusColour(SyncEditorMigrationStatus status) => status switch
    {
        SyncEditorMigrationStatus.NeedsV13Edition => ConsoleColor.Red,
        SyncEditorMigrationStatus.Unknown => ConsoleColor.Yellow,
        SyncEditorMigrationStatus.Converted or SyncEditorMigrationStatus.Updated => ConsoleColor.Green,
        _ => ConsoleColor.Gray
    };
}
