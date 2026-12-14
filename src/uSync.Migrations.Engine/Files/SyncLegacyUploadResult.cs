namespace uSync.Migrations.Engine.Files;

/// <summary>
///  the result of putting legacy uSync files onto a site. 
/// </summary>
public class SyncLegacyUploadResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public string? FolderPath { get; set; }
    public int FileCount { get; set; }
}
