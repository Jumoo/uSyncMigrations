using System.IO.Compression;
using System.Xml.Linq;

namespace uSync.Migrations.Engine.Files;

/// <summary>
///  a uSync file loaded from a zip or folder.
/// </summary>
public record SyncLegacyFile(string RelativePath, XElement Node);

/// <summary>
///  the uSync files from a zip or a folder on disk, ready to analyse.
/// </summary>
public class SyncLegacyFileSet
{
    public required string Source { get; init; }

    /// <summary>
    ///  where the uSync folders were found, relative to the source (empty for the top).
    /// </summary>
    public required string Root { get; init; }

    /// <summary>
    ///  the uSync folder version, if we can tell (7, 8, 9 ...)
    /// </summary>
    public int? Version { get; init; }

    /// <summary>
    ///  the uSync item files (not the site config files in the config folder).
    /// </summary>
    public List<SyncLegacyFile> Files { get; init; } = [];

    /// <summary>
    ///  files we couldn't read as XML.
    /// </summary>
    public List<string> Unreadable { get; init; } = [];

    /// <summary>
    ///  load from a zip file or a folder.
    /// </summary>
    /// <exception cref="FileNotFoundException">the path doesn't exist</exception>
    /// <exception cref="InvalidDataException">there are no uSync files at the path</exception>
    public static SyncLegacyFileSet Load(string path)
    {
        if (File.Exists(path)) return LoadZip(path);
        if (Directory.Exists(path)) return LoadFolder(path);
        throw new FileNotFoundException($"No file or folder at {path}", path);
    }

    private static SyncLegacyFileSet LoadZip(string path)
    {
        using var archive = ZipFile.OpenRead(path);

        var paths = archive.Entries.Where(x => string.IsNullOrEmpty(x.Name) is false).Select(x => x.FullName).ToList();
        var root = SyncLegacyPaths.FindRoot(paths)
            ?? throw new InvalidDataException($"No uSync folders found in {path}");

        var set = new SyncLegacyFileSet { Source = path, Root = root, Version = SyncLegacyPaths.GetVersionFromRoot(root) };

        foreach (var file in SyncLegacyZipReader.GetFiles(archive))
        {
            if (IsItemFile(file.RelativePath) is false) continue;

            using var stream = file.Entry.Open();
            set.Add(file.RelativePath, () => XElement.Load(stream));
        }

        return set.WithVersion();
    }

    private static SyncLegacyFileSet LoadFolder(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var paths = Directory.EnumerateFiles(fullPath, "*.config", SearchOption.AllDirectories)
            .Select(x => Path.GetRelativePath(fullPath, x))
            .ToList();

        var root = SyncLegacyPaths.FindRoot(paths)
            ?? throw new InvalidDataException($"No uSync folders found in {path}");

        // the root might be the folder itself (e.g. uSync/v9), so look at its name for the version.
        var versionRoot = root.Length > 0 ? root : SyncLegacyPaths.Normalize(fullPath) + "/";

        var set = new SyncLegacyFileSet { Source = path, Root = root, Version = SyncLegacyPaths.GetVersionFromRoot(versionRoot) };

        foreach (var file in paths)
        {
            var relativePath = SyncLegacyPaths.GetRelativePath(file, root);
            if (relativePath is null || IsItemFile(relativePath) is false) continue;

            set.Add(relativePath, () => XElement.Load(Path.Combine(fullPath, file)));
        }

        return set.WithVersion();
    }

    private static bool IsItemFile(string relativePath)
        => relativePath.EndsWith(".config", StringComparison.OrdinalIgnoreCase)
            && SyncLegacyPaths.IsConfigFile(relativePath) is false
            && relativePath.Equals("usync.config", StringComparison.OrdinalIgnoreCase) is false;

    private void Add(string relativePath, Func<XElement> load)
    {
        try
        {
            Files.Add(new SyncLegacyFile(relativePath, load()));
        }
        catch (System.Xml.XmlException)
        {
            Unreadable.Add(relativePath);
        }
    }

    /// <summary>
    ///  if the path didn't tell us the version, the files might.
    /// </summary>
    private SyncLegacyFileSet WithVersion()
    {
        if (Version is not null) return this;
        if (LooksLikeVersionSeven(Files.Select(x => x.Node)) is false) return this;

        return new SyncLegacyFileSet
        {
            Source = Source,
            Root = Root,
            Version = 7,
            Files = Files,
            Unreadable = Unreadable
        };
    }

    /// <summary>
    ///  v7 uSync files have DocumentType nodes, and DataTypes with the editor
    ///  alias in an Id attribute (v8+ have ContentType nodes and an Info element)
    /// </summary>
    public static bool LooksLikeVersionSeven(IEnumerable<XElement> nodes)
        => nodes.Any(x => x.Name.LocalName == "DocumentType"
            || (x.Name.LocalName == "DataType" && x.Attribute("Id") is not null && x.Element("Info") is null));
}
