using System.Text.Json.Serialization;

namespace uSync.Migrations.Engine.Inventory;

/// <summary>
///  what we think will happen to a property editor during the migration.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<SyncEditorMigrationStatus>))]
public enum SyncEditorMigrationStatus
{
    /// <summary>
    ///  the editor hasn't changed, the values will import as they are.
    /// </summary>
    Safe,

    /// <summary>
    ///  a migrator will convert this editor to a different editor.
    /// </summary>
    Converted,

    /// <summary>
    ///  a migrator will update the config/values, but the editor stays the same.
    /// </summary>
    Updated,

    /// <summary>
    ///  this version can't migrate the editor, but the v13 edition of uSync.Migrations can.
    /// </summary>
    NeedsV13Edition,

    /// <summary>
    ///  we don't know about this editor, it will import as is (and might not work).
    /// </summary>
    Unknown,

    /// <summary>
    ///  not checked against a site, so we don't know which migrators are installed.
    /// </summary>
    Unchecked
}

/// <summary>
///  a property editor found in the legacy folder, and what we think will happen to it.
/// </summary>
public class SyncEditorInventoryItem
{
    public required string EditorAlias { get; set; }
    public string? TargetEditorAlias { get; set; }
    public SyncEditorMigrationStatus Status { get; set; }
    public string? Migrator { get; set; }

    /// <summary>
    ///  names of the datatypes that use this editor.
    /// </summary>
    public List<string> DataTypes { get; set; } = [];

    /// <summary>
    ///  number of properties (on doctypes, media types and member types) that use this editor.
    /// </summary>
    public int PropertyCount { get; set; }
}

/// <summary>
///  number of items of a given type in the legacy folder (e.g ContentType, Content)
/// </summary>
public class SyncItemTypeCount
{
    public required string ItemType { get; set; }
    public int Count { get; set; }
}

/// <summary>
///  an inventory of what is in a legacy uSync folder.
/// </summary>
public class SyncMigrationInventory
{
    public required string FolderPath { get; set; }
    public List<SyncItemTypeCount> Items { get; set; } = [];
    public List<SyncEditorInventoryItem> Editors { get; set; } = [];
}
