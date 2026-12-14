using uSync.BackOffice;

namespace uSync.Migrations.Core.Import;

public interface ISyncMigrationImportService
{
    void ImportInBackground(bool force, uSyncCallbacks? callbacks);

    /// <summary>
    ///  the status of the current (or last) background import. 
    /// </summary>
    SyncMigrationImportStatus GetStatus();
}