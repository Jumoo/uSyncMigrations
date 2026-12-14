using Microsoft.Extensions.DependencyInjection;

using Umbraco.Cms.Core.DependencyInjection;

using uSync.Migrations.Core.Import;
using uSync.Migrations.Core.Inventory;
using uSync.Migrations.Core.Tracking;
using uSync.Migrations.Core.Upgrade;
using uSync.Migrations.Core.Upload;

namespace uSync.Migrations.Core;

public static class MigrationsBuilderExtension
{
    public static IUmbracoBuilder AddSyncMigrations(this IUmbracoBuilder builder)
    {
        builder.AddSyncMigrationTracking();

        builder.Services.AddSingleton<ISyncMigrationImportService, SyncMigrationImportService>();
        builder.Services.AddSingleton<ISyncUpgradeService, SyncUpgradeService>();
        builder.Services.AddSingleton<ISyncMigrationInventoryService, SyncMigrationInventoryService>();
        builder.Services.AddSingleton<ISyncLegacyUploadService, SyncLegacyUploadService>();

        // load the loaders. 
        builder.WithCollectionBuilder<SyncFileUpgraderCollectionBuilder>()
            .Add(() => builder.TypeLoader.GetTypes<ISyncFileUpgrader>());

        return builder;
    }
}
