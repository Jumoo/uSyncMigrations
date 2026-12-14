using System.Diagnostics.CodeAnalysis;

namespace uSync.Migrations.Core.Upgrade;

/// <summary>
///  upgrades files from older versions of uSync to be compatible with the latest version.
/// </summary>
public interface ISyncUpgradeService
{
    string LatestFolder { get; }
    string LatestVersion { get; }

    /// <summary>
    ///  upgrades a folder to the latest version of uSync.
    /// </summary>
    /// <param name="folderPath"></param>
    /// <returns></returns>
    Task<List<SyncUpgradeMessage>> UpgradeFolderAsync(string folderPath, string targetFolder);

    /// <summary>
    ///  fetches the latest legacy folder from disk. will return false if no legacy folder is found, 
    ///  or if the folder is not compatible with the upgrade process.
    /// </summary>
    bool TryGetLatestLegacyFolder([NotNullWhen(true)] out string? folderPath);


    /// <summary>
    ///  mark a folder to be ignored. 
    /// </summary>
    Task<bool> IgnoreLegacyFolderAsync(string folderPath, string message);

    /// <summary>
    ///  remove the ignore marker from a legacy folder, so it is picked up again.
    /// </summary>
    /// <param name="version">the version of the folder (e.g 8 for ~/uSync/v8)</param>
    bool RestoreLegacyFolder(int version);

    /// <summary>
    ///  legacy folders that have been marked as ignored.
    /// </summary>
    IEnumerable<string> GetIgnoredLegacyFolders();

    /// <summary>
    ///  is there a v7 (uSync/data) folder on disk? we can't upgrade it, but we can tell people why.
    /// </summary>
    bool HasVersionSevenFolder();

    /// <summary>
    ///  are the uSync folders set to the defaults? (if not, we don't go looking for legacy folders)
    /// </summary>
    bool HasDefaultFolderConfig();
    Task<IEnumerable<SyncUpgradeMessage>> AnalyseFolderAsync(string folderPath);
}
