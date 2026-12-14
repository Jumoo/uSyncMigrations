using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace uSync.Migrations.Engine.Files;

/// <summary>
///  works out which version of uSync a set of files came from, so people
///  don't have to tell us.
/// </summary>
/// <remarks>
///  for the upgrade the version is only a label (the legacy folder name, e.g. uSync/v8):
///  the upgraders look at each file's content. What matters is spotting files we can't
///  migrate here (Umbraco 7) and files that don't need migrating (already the current version).
/// </remarks>
public static class SyncLegacyVersion
{
    /// <summary>
    ///  the legacy folder version to use when we can't tell (uSync 9 - 16 files
    ///  and uSync 8 files upgrade the same way).
    /// </summary>
    public const int Default = 9;

    /// <summary>
    ///  folder names only uSync 7 used (uSync 8 onwards uses the plural names).
    /// </summary>
    private static readonly string[] _versionSevenFolders = [
        "DocumentType", "DataType", "MediaType", "MemberType", "Template",
        "Language", "DictionaryItem", "Macro", "Domain"
    ];

    /// <summary>
    ///  how many files we'll read to look at their content (zips can be huge).
    /// </summary>
    private const int _sampleSize = 50;

    /// <summary>
    ///  the uSync version of the files in a zip (7, 8, 9 ...), or null if we can't tell.
    /// </summary>
    public static int? Detect(ZipArchive archive)
    {
        var root = SyncLegacyZipReader.FindRoot(archive);
        if (root is null) return null;

        // the zip was made from a uSync/vN (or uSync/data) folder.
        var fromRoot = SyncLegacyPaths.GetVersionFromRoot(root);
        if (fromRoot is not null) return fromRoot;

        var files = SyncLegacyZipReader.GetFiles(archive);

        if (files.Any(x => _versionSevenFolders.Contains(FirstFolder(x.RelativePath), StringComparer.OrdinalIgnoreCase)))
            return 7;

        var sample = files
            .Where(x => x.RelativePath.EndsWith(".config", StringComparison.OrdinalIgnoreCase)
                && SyncLegacyPaths.IsConfigFile(x.RelativePath) is false)
            .Take(_sampleSize)
            .Select(x => Load(x.Entry))
            .OfType<XElement>();

        return SyncLegacyFileSet.LooksLikeVersionSeven(sample) ? 7 : null;
    }

    private static string FirstFolder(string relativePath)
        => relativePath.Split('/')[0];

    private static XElement? Load(ZipArchiveEntry entry)
    {
        try
        {
            using var stream = entry.Open();
            return XElement.Load(stream);
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
