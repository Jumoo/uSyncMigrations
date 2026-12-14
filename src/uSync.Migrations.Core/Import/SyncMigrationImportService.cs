using Microsoft.Extensions.Logging;

using Umbraco.Cms.Core.HostedServices;
using Umbraco.Cms.Core.Web;

using uSync.BackOffice;
using uSync.BackOffice.Configuration;
using uSync.BackOffice.SyncHandlers;
using uSync.BackOffice.SyncHandlers.Models;

namespace uSync.Migrations.Core.Import;

/// <summary>
///  handles the importing, (in the background). 
/// </summary>
internal class SyncMigrationImportService : ISyncMigrationImportService
{
    private readonly ISyncConfigService _syncConfigService;
    private readonly ISyncService _syncService;
    private readonly ISyncHandlerFactory _syncHandlerFactory;

    private readonly IBackgroundTaskQueue? _backgroundTaskQueue;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly ILogger<SyncMigrationImportService> _logger;

    private const int _maxErrorItems = 50;
    private readonly Lock _statusLock = new();
    private SyncMigrationImportStatus _status = new();

    public SyncMigrationImportService(
        ISyncConfigService syncConfigService,
        ISyncService syncService,
        ISyncHandlerFactory syncHandlerFactory,
        IBackgroundTaskQueue? backgroundTaskQueue,
        IUmbracoContextFactory umbracoContextFactory,
        ILogger<SyncMigrationImportService> logger)
    {
        _logger = logger;
        _syncConfigService = syncConfigService;
        _syncService = syncService;
        _syncHandlerFactory = syncHandlerFactory;
        _backgroundTaskQueue = backgroundTaskQueue;
        _umbracoContextFactory = umbracoContextFactory;
    }

    public SyncMigrationImportStatus GetStatus()
    {
        lock (_statusLock)
        {
            return new SyncMigrationImportStatus
            {
                State = _status.State,
                Stage = _status.Stage,
                Changes = _status.Changes,
                Errors = _status.Errors,
                Message = _status.Message,
                Started = _status.Started,
                Finished = _status.Finished,
                ErrorItems = [.. _status.ErrorItems]
            };
        }
    }

    private void UpdateStatus(Action<SyncMigrationImportStatus> update)
    {
        lock (_statusLock) { update(_status); }
    }

    public void ImportInBackground(bool force, uSyncCallbacks? callbacks)
    {
        if (_backgroundTaskQueue == null)
            throw new InvalidOperationException("Background task queue is not available.");

        lock (_statusLock)
        {
            if (_status.State == SyncMigrationImportState.Running)
                throw new InvalidOperationException("A migration import is already running.");

            _status = new SyncMigrationImportStatus
            {
                State = SyncMigrationImportState.Running,
                Stage = "Queued",
                Started = DateTime.UtcNow
            };
        }
        _backgroundTaskQueue.QueueBackgroundWorkItem(cancellationToken =>
        {
            using (ExecutionContext.SuppressFlow())
            {
                Task.Run(async () => await RunMigrationImports(force, callbacks), cancellationToken);
                return Task.CompletedTask;
            }
        });
    }

    private async Task RunMigrationImports(bool force, uSyncCallbacks? callbacks)
    {
        try
        {
            await Import("settings", force, callbacks);
            await Import("All", force, callbacks);

            UpdateStatus(s =>
            {
                s.State = s.Errors > 0 ? SyncMigrationImportState.Failed : SyncMigrationImportState.Complete;
                s.Message = s.Errors > 0 ? $"Import finished with {s.Errors} errors" : "Import complete";
                s.Finished = DateTime.UtcNow;
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Migration import failed");
            UpdateStatus(s =>
            {
                s.State = SyncMigrationImportState.Failed;
                s.Message = ex.Message;
                s.Finished = DateTime.UtcNow;
            });
        }
    }


    private async Task<bool> Import(string group, bool force, uSyncCallbacks? callbacks)
    {
        using (var reference = _umbracoContextFactory.EnsureUmbracoContext())
        {
            var folders = _syncConfigService.GetFolders();
            var set = _syncConfigService.Settings.DefaultSet;
            return await Import(folders, set, group, force, callbacks);
        }
    }

    private async Task<bool> Import(string[] folders, string set, string group, bool force, uSyncCallbacks? callbacks)
    {
        var options = new SyncHandlerOptions
        {
            Action = HandlerActions.Import,
            Group = group,
            Set = set,
        };

        var handlers = _syncHandlerFactory.GetValidHandlers(options);

        UpdateStatus(s => s.Stage = group);

        var result = await _syncService.ImportAsync(folders, force, handlers, options, callbacks);

        UpdateStatus(s =>
        {
            s.Changes += result.CountChanges();
            s.Errors += result.CountErrors();
            s.ErrorItems.AddRange(result
                .Where(x => x.Success is false)
                .Take(Math.Max(0, _maxErrorItems - s.ErrorItems.Count))
                .Select(x => new SyncMigrationImportError
                {
                    Name = x.Name ?? x.FileName ?? "(unknown)",
                    ItemType = x.ItemType,
                    Message = x.Message ?? x.Exception?.Message
                }));
        });

        return result.ContainsErrors() == false;
    }
}
