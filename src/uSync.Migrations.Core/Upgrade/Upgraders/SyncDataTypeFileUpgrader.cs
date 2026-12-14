using System.Xml.Linq;

using uSync.Core;
using uSync.Core.DataTypes;
using uSync.Migrations.Engine;

namespace uSync.Migrations.Core.Upgrade.Upgraders;

internal class SyncDataTypeFileUpgrader : SyncItemTypeFileUpgraderBase, ISyncFileUpgrader
{

    private static readonly string[] _safeEditorAliases = SyncEditorAliases.Safe;

    private readonly ConfigurationSerializerCollection _configurationSerializers;

    public SyncDataTypeFileUpgrader(SyncFileUpgraderCollection fileUpgraders, ConfigurationSerializerCollection configurationSerializers)
        : base(fileUpgraders)
    {
        _configurationSerializers = configurationSerializers;
    }

    public override string ItemType => "DataType";

    protected override string? GetItemKey(XElement node)
        => node.Element("Info")?.Element("EditorAlias").ValueOrDefault<string?>(null);

    public override async Task<IEnumerable<SyncUpgradeMessage>> AnalyseFilesAsync(SyncUpgradeFile file)
    {
        List<SyncUpgradeMessage> results = [.. await base.AnalyseFilesAsync(file)];

        var editorAlias = GetItemKey(file.Node);
        if (editorAlias is not null)
        {
            // tracking serializers match every editor, but don't migrate anything.
            var serializer = _configurationSerializers.GetSerializers(editorAlias)?
                .FirstOrDefault(x => x is not IConfigurationTrackingSerializer);
            if (serializer is null)
            {
                if (_safeEditorAliases.Contains(editorAlias, StringComparer.InvariantCultureIgnoreCase) is false)
                {
                    results.Add(new SyncUpgradeMessage
                    {
                        Status = SyncUpgradeStatus.Warning,
                        Upgrader = nameof(SyncDataTypeFileUpgrader),
                        FileName = file.Filename,
                        Message = $"No serializer found for editor alias {editorAlias}"
                    });
                }
            }
            else
            {
                var newEdtiorAlias = serializer.GetEditorAlias() ?? editorAlias;
                if (editorAlias.Equals(newEdtiorAlias, StringComparison.InvariantCultureIgnoreCase) == false)
                {
                    results.Add(new SyncUpgradeMessage
                    {
                        Status = SyncUpgradeStatus.Info,
                        Upgrader = nameof(SyncDataTypeFileUpgrader),
                        FileName = file.Filename,
                        Message = $"Serializer {serializer.GetType().Name} will migrate from {editorAlias} to {newEdtiorAlias}"
                    });
                }
            }
        }



        return results;
    }

}