using System.Xml.Linq;

using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.PropertyEditors;

using uSync.BackOffice.Services;
using uSync.Core.DataTypes;
using uSync.Migrations.Engine.Inventory;

namespace uSync.Migrations.Core.Inventory;

public interface ISyncMigrationInventoryService
{
    /// <summary>
    ///  build an inventory of the items and property editors in a legacy folder.
    /// </summary>
    Task<SyncMigrationInventory> GetInventoryAsync(string folderPath);
}

internal class SyncMigrationInventoryService : ISyncMigrationInventoryService
{
    private readonly ISyncFileService _syncFileService;
    private readonly ConfigurationSerializerCollection _configurationSerializers;
    private readonly DataEditorCollection _dataEditors;
    private readonly ILogger<SyncMigrationInventoryService> _logger;

    public SyncMigrationInventoryService(
        ISyncFileService syncFileService,
        ConfigurationSerializerCollection configurationSerializers,
        DataEditorCollection dataEditors,
        ILogger<SyncMigrationInventoryService> logger)
    {
        _syncFileService = syncFileService;
        _configurationSerializers = configurationSerializers;
        _dataEditors = dataEditors;
        _logger = logger;
    }

    public async Task<SyncMigrationInventory> GetInventoryAsync(string folderPath)
    {
        var builder = new SyncMigrationInventoryBuilder(FindMigrator, EditorExists);
        return builder.Build(folderPath, await LoadNodesAsync(folderPath));
    }

    private SyncEditorMigratorInfo? FindMigrator(string editorAlias)
    {
        // tracking serializers say yes to every editor, they don't migrate anything.
        var serializers = _configurationSerializers.GetSerializers(editorAlias)?
            .Where(x => x is not IConfigurationTrackingSerializer)
            .ToList() ?? [];
        if (serializers.Count == 0) return null;

        var targetAlias = serializers
            .Select(x => x.GetEditorAlias())
            .FirstOrDefault(x => x is not null && x.Equals(editorAlias, StringComparison.OrdinalIgnoreCase) is false)
            ?? editorAlias;

        return new SyncEditorMigratorInfo(
            string.Join(", ", serializers.Select(x => x.GetType().Name)),
            targetAlias);
    }

    private bool EditorExists(string editorAlias)
        => _dataEditors.Any(x => x.Alias.Equals(editorAlias, StringComparison.OrdinalIgnoreCase));

    private async Task<List<XElement>> LoadNodesAsync(string folderPath)
    {
        var nodes = new List<XElement>();
        if (_syncFileService.DirectoryExists(folderPath) is false) return nodes;

        foreach (var folder in _syncFileService.GetDirectories(folderPath))
        {
            // the config folder has site config files (for the grid), not uSync items.
            if (Path.GetFileName(folder.TrimEnd('/', '\\')).Equals("config", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var file in _syncFileService.GetFiles(folder, "*.config"))
            {
                try
                {
                    nodes.Add(await _syncFileService.LoadXElementAsync(file));
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Unable to load {file} for the migration inventory", file);
                }
            }
        }

        return nodes;
    }
}
