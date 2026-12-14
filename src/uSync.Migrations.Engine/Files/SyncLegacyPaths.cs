namespace uSync.Migrations.Engine.Files;

/// <summary>
///  works out where the uSync files are in a set of paths (from a zip, or a folder on disk).
/// </summary>
/// <remarks>
///  people zip things up in all sorts of ways (uSync/v9/..., v9/..., just the folders,
///  the whole site). so we look for the uSync handler folders and work out the root from them.
/// </remarks>
public static class SyncLegacyPaths
{
    /// <summary>
    ///  folders that uSync puts things in (v7 - v13)
    /// </summary>
    public static readonly string[] HandlerFolders = [
        "ContentTypes", "DocumentTypes", "DocumentType", "DataTypes", "DataType", "Content", "Media",
        "MediaTypes", "MediaType", "MemberTypes", "MemberType", "Templates", "Template", "Languages",
        "Language", "Dictionary", "DictionaryItem", "Macros", "Macro", "Domains", "Domain",
        "RelationTypes", "Blueprints", "ContentTemplates", "Forms", "config"
    ];

    /// <summary>
    ///  file types we want, everything else is ignored
    /// </summary>
    /// <remarks>
    ///  .config is the uSync files, the .js/.json are the grid config files in the config folder.
    /// </remarks>
    public static readonly string[] AllowedExtensions = [".config", ".js", ".json"];

    /// <summary>
    ///  the root of the uSync folder - the path above the handler folders.
    /// </summary>
    /// <returns>
    ///  the root (with a trailing slash, or empty for the top), or null if
    ///  there are no uSync handler folders in the paths.
    /// </returns>
    public static string? FindRoot(IEnumerable<string> paths)
    {
        var roots = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in paths)
        {
            if (Path.GetExtension(path).Equals(".config", StringComparison.OrdinalIgnoreCase) is false)
                continue;

            var segments = Normalize(path).Split('/');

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

    /// <summary>
    ///  the path of a file relative to the uSync root, or null if it isn't a uSync file we want.
    /// </summary>
    public static string? GetRelativePath(string path, string root)
    {
        var normalized = Normalize(path);
        if (normalized.StartsWith(root, StringComparison.OrdinalIgnoreCase) is false) return null;

        var relativePath = normalized[root.Length..];
        if (string.IsNullOrWhiteSpace(relativePath) || relativePath.Split('/').Contains("..")) return null;

        var extension = Path.GetExtension(relativePath);
        if (AllowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase) is false) return null;

        // only things in the handler folders (or the usync.config file at the root)
        var firstSegment = relativePath.Split('/')[0];
        if (HandlerFolders.Contains(firstSegment, StringComparer.OrdinalIgnoreCase) is false
            && relativePath.Equals("usync.config", StringComparison.OrdinalIgnoreCase) is false)
            return null;

        return relativePath;
    }

    /// <summary>
    ///  is the file in the config folder (site config files, not uSync items)
    /// </summary>
    public static bool IsConfigFile(string relativePath)
        => relativePath.StartsWith("config/", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    ///  guess the uSync folder version from the root path (e.g. uSync/v8/ => 8, uSync/data/ => 7)
    /// </summary>
    public static int? GetVersionFromRoot(string root)
    {
        var segments = Normalize(root).TrimEnd('/').Split('/');
        var last = segments.LastOrDefault() ?? string.Empty;

        if (last.Length > 1 && (last[0] == 'v' || last[0] == 'V') && int.TryParse(last[1..], out var version))
            return version;

        if (last.Equals("data", StringComparison.OrdinalIgnoreCase)
            && segments.Length > 1 && segments[^2].Equals("uSync", StringComparison.OrdinalIgnoreCase))
            return 7;

        return null;
    }

    public static string Normalize(string path)
        => path.Replace('\\', '/').TrimStart('/');
}
