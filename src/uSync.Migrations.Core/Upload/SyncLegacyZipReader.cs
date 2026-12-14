using System.IO.Compression;

namespace uSync.Migrations.Core.Upload;

/// <summary>
///  a file in a uSync zip that we want to extract.
/// </summary>
/// <param name="Entry">the zip entry</param>
/// <param name="RelativePath">path relative to the uSync folder root (e.g. DataTypes/textstring.config)</param>
public record SyncLegacyZipFile(ZipArchiveEntry Entry, string RelativePath);

/// <summary>
///  works out which files in a zip are the uSync files.
/// </summary>
/// <remarks>
///  people zip things up in all sorts of ways (uSync/v9/..., v9/..., just the folders,
///  the whole site). so we look for the uSync handler folders and work out the root from them.
///
///  no dependency on the site, so it can be used outside of it.
/// </remarks>
public static class SyncLegacyZipReader
{
    /// <summary>
    ///  folders that uSync puts things in (v8 - v13)
    /// </summary>
    public static readonly string[] HandlerFolders = [
        "ContentTypes", "DocumentTypes", "DataTypes", "Content", "Media", "MediaTypes",
        "MemberTypes", "Templates", "Languages", "Dictionary", "Macros", "Domains",
        "RelationTypes", "Blueprints", "ContentTemplates", "Forms", "config"
    ];

    /// <summary>
    ///  file types we will extract, everything else is ignored
    /// </summary>
    /// <remarks>
    ///  .config is the uSync files, the .js/.json are the grid config files in the config folder.
    /// </remarks>
    public static readonly string[] AllowedExtensions = [".config", ".js", ".json"];

    /// <summary>
    ///  find the uSync files in a zip.
    /// </summary>
    /// <returns>the files, or an empty list if we can't find any uSync folders</returns>
    public static IReadOnlyList<SyncLegacyZipFile> GetFiles(ZipArchive archive)
    {
        var root = FindRoot(archive);
        if (root is null) return [];

        var files = new List<SyncLegacyZipFile>();

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue; // folder

            var path = NormalizePath(entry.FullName);
            if (path.StartsWith(root, StringComparison.OrdinalIgnoreCase) is false) continue;

            var relativePath = path[root.Length..];
            if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Contains("..")) continue;

            var extension = Path.GetExtension(relativePath);
            if (AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) is false) continue;

            // only things in the handler folders (or the usync.config file at the root)
            var firstSegment = relativePath.Split('/')[0];
            if (HandlerFolders.Contains(firstSegment, StringComparer.OrdinalIgnoreCase) is false
                && relativePath.Equals("usync.config", StringComparison.OrdinalIgnoreCase) is false)
                continue;

            files.Add(new SyncLegacyZipFile(entry, relativePath));
        }

        return files;
    }

    /// <summary>
    ///  the root of the uSync folder in the zip - the path above the handler folders.
    /// </summary>
    /// <returns>
    ///  the root (with a trailing slash, or empty for the top of the zip), or null if
    ///  there are no uSync handler folders in the zip.
    /// </returns>
    public static string? FindRoot(ZipArchive archive)
    {
        var roots = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var entry in archive.Entries)
        {
            if (Path.GetExtension(entry.Name).Equals(".config", StringComparison.OrdinalIgnoreCase) is false)
                continue;

            var segments = NormalizePath(entry.FullName).Split('/');

            // the last segment is the file, so a handler folder must be before it.
            for (var n = 0; n < segments.Length - 1; n++)
            {
                if (HandlerFolders.Contains(segments[n], StringComparer.OrdinalIgnoreCase))
                {
                    var root = n == 0 ? string.Empty : string.Join('/', segments[..n]) + "/";
                    roots[root] = roots.TryGetValue(root, out var count) ? count + 1 : 1;
                    break;
                }
            }
        }

        if (roots.Count == 0) return null;

        // the root with the most files in it wins.
        return roots.OrderByDescending(x => x.Value).ThenBy(x => x.Key.Length).First().Key;
    }

    private static string NormalizePath(string path)
        => path.Replace('\\', '/').TrimStart('/');
}
