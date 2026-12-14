using System.Xml.Linq;

namespace uSync.Migrations.Engine.Inventory;

/// <summary>
///  what a migrator will do with an editor (as far as we can tell before we run it)
/// </summary>
/// <param name="Migrator">name of the thing that will do the migration</param>
/// <param name="TargetEditorAlias">the editor alias after the migration</param>
public record SyncEditorMigratorInfo(string Migrator, string TargetEditorAlias);

/// <summary>
///  builds an inventory from the nodes in a legacy uSync folder.
/// </summary>
/// <remarks>
///  this only works on the XML, it has no dependency on the site, so it
///  can be used anywhere we can read the files (e.g. a command line tool)
/// </remarks>
public class SyncMigrationInventoryBuilder
{
    private static readonly string[] _propertyContainerTypes = ["ContentType", "MediaType", "MemberType"];

    private readonly Func<string, SyncEditorMigratorInfo?>? _findMigrator;
    private readonly Func<string, bool> _editorExists;

    /// <param name="findMigrator">
    ///  returns the migrator for an editor alias, or null if there isn't one. 
    ///  pass null when there is no site to ask (editors are then 'Unchecked')
    /// </param>
    /// <param name="editorExists">
    ///  does the target site have an editor with this alias (so the values can import as they are)
    /// </param>
    public SyncMigrationInventoryBuilder(Func<string, SyncEditorMigratorInfo?>? findMigrator, Func<string, bool>? editorExists = null)
    {
        _findMigrator = findMigrator;
        _editorExists = editorExists ?? (_ => false);
    }

    public SyncMigrationInventory Build(string folderPath, IEnumerable<XElement> nodes)
    {
        var itemCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        // datatype key => (name, editor alias)
        var dataTypes = new Dictionary<Guid, (string Name, string EditorAlias)>();

        // properties, by datatype key (or editor alias, when there is no key)
        var propertyDefinitions = new List<(Guid? DataTypeKey, string? EditorAlias)>();

        foreach (var node in nodes)
        {
            var itemType = node.Name.LocalName;

            // empty nodes are deletes/renames - they don't count.
            if (itemType.Equals("Empty", StringComparison.OrdinalIgnoreCase)) continue;

            itemCounts[itemType] = itemCounts.TryGetValue(itemType, out var count) ? count + 1 : 1;

            if (itemType.Equals("DataType", StringComparison.OrdinalIgnoreCase))
            {
                var info = node.Element("Info");
                var editorAlias = info?.Element("EditorAlias")?.Value;
                if (string.IsNullOrWhiteSpace(editorAlias)) continue;

                var name = info?.Element("Name")?.Value
                    ?? node.Attribute("Alias")?.Value
                    ?? editorAlias;

                if (Guid.TryParse(node.Attribute("Key")?.Value, out var key))
                    dataTypes[key] = (name, editorAlias);
                else
                    dataTypes[Guid.NewGuid()] = (name, editorAlias);
            }
            else if (_propertyContainerTypes.Contains(itemType, StringComparer.OrdinalIgnoreCase))
            {
                foreach (var property in node.Element("GenericProperties")?.Elements("GenericProperty") ?? [])
                {
                    Guid? definition = Guid.TryParse(property.Element("Definition")?.Value, out var key) ? key : null;
                    propertyDefinitions.Add((definition, property.Element("Type")?.Value));
                }
            }
        }

        var editors = new Dictionary<string, SyncEditorInventoryItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var (_, (name, editorAlias)) in dataTypes)
        {
            GetOrAddEditor(editors, editorAlias).DataTypes.Add(name);
        }

        foreach (var (dataTypeKey, editorAlias) in propertyDefinitions)
        {
            var alias = dataTypeKey is not null && dataTypes.TryGetValue(dataTypeKey.Value, out var dataType)
                ? dataType.EditorAlias
                : editorAlias;

            if (string.IsNullOrWhiteSpace(alias)) continue;
            GetOrAddEditor(editors, alias).PropertyCount++;
        }

        return new SyncMigrationInventory
        {
            FolderPath = folderPath,
            Items = [.. itemCounts
                .OrderBy(x => x.Key)
                .Select(x => new SyncItemTypeCount { ItemType = x.Key, Count = x.Value })],
            Editors = [.. editors.Values
                .OrderBy(x => StatusOrder(x.Status))
                .ThenBy(x => x.EditorAlias)]
        };
    }

    private SyncEditorInventoryItem GetOrAddEditor(Dictionary<string, SyncEditorInventoryItem> editors, string editorAlias)
    {
        if (editors.TryGetValue(editorAlias, out var existing)) return existing;

        var item = new SyncEditorInventoryItem { EditorAlias = editorAlias };

        var migrator = _findMigrator?.Invoke(editorAlias);
        if (migrator is not null)
        {
            item.Migrator = migrator.Migrator;
            item.TargetEditorAlias = migrator.TargetEditorAlias;
            item.Status = migrator.TargetEditorAlias.Equals(editorAlias, StringComparison.OrdinalIgnoreCase)
                ? SyncEditorMigrationStatus.Updated
                : SyncEditorMigrationStatus.Converted;
        }
        else if (SyncEditorAliases.Safe.Contains(editorAlias, StringComparer.OrdinalIgnoreCase)
            || _editorExists(editorAlias))
        {
            item.Status = SyncEditorMigrationStatus.Safe;
        }
        else if (SyncEditorAliases.V13EditionOnly.Contains(editorAlias, StringComparer.OrdinalIgnoreCase))
        {
            item.Status = SyncEditorMigrationStatus.NeedsV13Edition;
        }
        else
        {
            item.Status = _findMigrator is null
                ? SyncEditorMigrationStatus.Unchecked
                : SyncEditorMigrationStatus.Unknown;
        }

        editors[editorAlias] = item;
        return item;
    }

    /// <summary>
    ///  the things people need to look at go to the top of the list.
    /// </summary>
    private static int StatusOrder(SyncEditorMigrationStatus status) => status switch
    {
        SyncEditorMigrationStatus.NeedsV13Edition => 0,
        SyncEditorMigrationStatus.Unknown => 1,
        SyncEditorMigrationStatus.Unchecked => 2,
        SyncEditorMigrationStatus.Converted => 3,
        SyncEditorMigrationStatus.Updated => 4,
        _ => 5
    };
}
