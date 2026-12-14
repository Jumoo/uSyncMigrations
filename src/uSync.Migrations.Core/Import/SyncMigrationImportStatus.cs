using System.Text.Json.Serialization;

namespace uSync.Migrations.Core.Import;

[JsonConverter(typeof(JsonStringEnumConverter<SyncMigrationImportState>))]
public enum SyncMigrationImportState
{
    Idle,
    Running,
    Complete,
    Failed
}

/// <summary>
///  where the background migration import is up to, so things that
///  can't listen to SignalR (e.g. the command line tool) can poll it.
/// </summary>
public class SyncMigrationImportStatus
{
    public SyncMigrationImportState State { get; set; } = SyncMigrationImportState.Idle;

    /// <summary>
    ///  the group being imported (settings, then everything)
    /// </summary>
    public string? Stage { get; set; }

    public int Changes { get; set; }
    public int Errors { get; set; }
    public string? Message { get; set; }
    public DateTime? Started { get; set; }
    public DateTime? Finished { get; set; }

    /// <summary>
    ///  the items that failed (the first few, the backoffice has the full list).
    /// </summary>
    public List<SyncMigrationImportError> ErrorItems { get; set; } = [];
}

public class SyncMigrationImportError
{
    public required string Name { get; set; }
    public string? ItemType { get; set; }
    public string? Message { get; set; }
}
