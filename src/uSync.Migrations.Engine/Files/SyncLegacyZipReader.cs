using System.IO.Compression;

namespace uSync.Migrations.Engine.Files;

/// <summary>
///  a file in a uSync zip that we want to extract.
/// </summary>
/// <param name="Entry">the zip entry</param>
/// <param name="RelativePath">path relative to the uSync folder root (e.g. DataTypes/textstring.config)</param>
public record SyncLegacyZipFile(ZipArchiveEntry Entry, string RelativePath);

/// <summary>
///  works out which files in a zip are the uSync files.
/// </summary>
public static class SyncLegacyZipReader
{
    /// <summary>
    ///  find the uSync files in a zip.
    /// </summary>
    /// <returns>the files, or an empty list if we can't find any uSync folders</returns>
    public static IReadOnlyList<SyncLegacyZipFile> GetFiles(ZipArchive archive)
    {
        var files = archive.Entries.Where(x => string.IsNullOrEmpty(x.Name) is false).ToList();

        var root = SyncLegacyPaths.FindRoot(files.Select(x => x.FullName));
        if (root is null) return [];

        return [.. files
            .Select(x => (Entry: x, RelativePath: SyncLegacyPaths.GetRelativePath(x.FullName, root)))
            .Where(x => x.RelativePath is not null)
            .Select(x => new SyncLegacyZipFile(x.Entry, x.RelativePath!))];
    }

    /// <summary>
    ///  the root of the uSync folder in the zip - the path above the handler folders.
    /// </summary>
    public static string? FindRoot(ZipArchive archive)
        => SyncLegacyPaths.FindRoot(archive.Entries.Select(x => x.FullName));
}
