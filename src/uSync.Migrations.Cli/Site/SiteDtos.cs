namespace uSync.Migrations.Cli.Site;

// shapes returned by the uSync.Migrations backoffice API. Kept here (not shared with
// the site) so the tool doesn't depend on Umbraco.

public record SiteCheckResponse(
    bool HasLegacyFolder,
    string? LegacyFolderPath,
    string LastestFolder,
    string LatestVersion,
    string[] IgnoredFolders,
    bool HasVersionSevenFolder,
    bool HasDefaultFolderConfig);

public record SiteUpgradeMessage(string Status, string Upgrader, string FileName, string? Message);

public record SiteImportStatus(
    string State,
    string? Stage,
    int Changes,
    int Errors,
    string? Message,
    DateTime? Started,
    DateTime? Finished,
    List<SiteImportError>? ErrorItems);

public record SiteImportError(string Name, string? ItemType, string? Message);

internal record TokenResponse(string Access_token, int Expires_in);
