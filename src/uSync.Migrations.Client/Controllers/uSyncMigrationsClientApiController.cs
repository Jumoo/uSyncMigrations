using Asp.Versioning;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

using uSync.BackOffice;
using uSync.BackOffice.Hubs;
using uSync.Migrations.Core.Import;
using uSync.Migrations.Core.Inventory;
using uSync.Migrations.Core.Upgrade;
using uSync.Migrations.Core.Upload;
using uSync.Migrations.Engine.Files;
using uSync.Migrations.Engine.Inventory;

namespace uSync.Migrations.Client.Controllers;

[ApiVersion("1.0")]
[ApiExplorerSettings(GroupName = "Migrations")]
public class uSyncMigrationsClientApiController : uSyncMigrationsClientApiControllerBase
{
    private readonly ILogger<uSyncMigrationsClientApiController> _logger;
    private readonly ISyncUpgradeService _upgradeService;
    private readonly ISyncMigrationImportService _importService;
    private readonly ISyncMigrationInventoryService _inventoryService;
    private readonly ISyncLegacyUploadService _uploadService;

    private readonly IHubContext<SyncHub> _hubContext;

    public uSyncMigrationsClientApiController(
        ILogger<uSyncMigrationsClientApiController> logger,
        ISyncUpgradeService upgradeService,
        ISyncMigrationImportService importService,
        ISyncMigrationInventoryService inventoryService,
        ISyncLegacyUploadService uploadService,
        IHubContext<SyncHub> hubContext)
    {
        _inventoryService = inventoryService;
        _uploadService = uploadService;
        _logger = logger;
        _upgradeService = upgradeService;
        _importService = importService;
        _hubContext = hubContext;
    }

    [HttpGet("check")]
    [ProducesResponseType<SyncUpgradeCheckResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Check()
    {
        var hasLegacy = _upgradeService.TryGetLatestLegacyFolder(out var legacyFolder);

        var result = new SyncUpgradeCheckResponse
        {
            HasLegacyFolder = hasLegacy,
            LegacyFolderPath = legacyFolder,
            LagacyTypes = [],
            LastestFolder = _upgradeService.LatestFolder,
            LatestVersion = _upgradeService.LatestVersion,
            IgnoredFolders = [.. _upgradeService.GetIgnoredLegacyFolders()],
            HasVersionSevenFolder = _upgradeService.HasVersionSevenFolder(),
            HasDefaultFolderConfig = _upgradeService.HasDefaultFolderConfig()
        };

        return Ok(result);
    }

    [HttpGet("inventory")]
    [ProducesResponseType<SyncMigrationInventory>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Inventory()
    {
        if (_upgradeService.TryGetLatestLegacyFolder(out var legacyFolder) is false)
            return BadRequest("No legacy folder found to analyze");

        return Ok(await _inventoryService.GetInventoryAsync(legacyFolder));
    }

    /// <summary>
    ///  upload a zip of uSync files from an older site. 
    /// </summary>
    [HttpPost("upload")]
    [RequestSizeLimit(_maxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = _maxUploadBytes)]
    [ProducesResponseType<SyncLegacyUploadResult>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Upload(IFormFile file, [FromQuery] int? sourceVersion = null, [FromQuery] bool replace = false)
    {
        if (file is null || file.Length == 0)
            return BadRequest("No file uploaded");

        try
        {
            await using var stream = file.OpenReadStream();
            return Ok(await _uploadService.UploadAsync(stream, sourceVersion, replace));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred uploading the legacy files.");
            return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("restore")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult Restore([FromQuery] int version)
        => _upgradeService.RestoreLegacyFolder(version)
            ? Ok()
            : BadRequest("No ignored folder found for that version");

    /// <summary>
    ///  uSync zips are just config files, but big sites have a lot of them. 
    /// </summary>
    private const long _maxUploadBytes = 512L * 1024 * 1024;

    [HttpPost("upgrade")]
    [ProducesResponseType<List<SyncUpgradeMessage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Upgrade()
    {
        try
        {
            if (_upgradeService.TryGetLatestLegacyFolder(out var legacyFolder) is false)
                return BadRequest("No legacy folder found to upgrade");

            var result = await _upgradeService.UpgradeFolderAsync(legacyFolder, _upgradeService.LatestFolder);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred during the upgrade process.");
            return StatusCode(StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("ignore")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Ignore()
    {   
        if (_upgradeService.TryGetLatestLegacyFolder(out var legacyFolder) is false)
            return BadRequest("No legacy folder found to ignore");

        var result = await _upgradeService.IgnoreLegacyFolderAsync(legacyFolder,
            "This folder has been marked to be ignored by uSync for upgrades.");

        return result
            ? Ok()
            : StatusCode(StatusCodes.Status500InternalServerError);
    }

    [HttpPost("analyze")]
    [ProducesResponseType<IEnumerable<SyncUpgradeMessage>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Analyze()
    {
        if (_upgradeService.TryGetLatestLegacyFolder(out var legacyFolder) is false)
            return BadRequest("No legacy folder found to analyze");
        
        var result = await _upgradeService.AnalyseFolderAsync(legacyFolder);
       
        return Ok(result);
    }

    [HttpPost("import")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> Import(string? clientId)
    {
        try
        {
            _importService.ImportInBackground(true, GetCallbacksForClient(clientId));
            return Ok();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpGet("import-status")]
    [ProducesResponseType<SyncMigrationImportStatus>(StatusCodes.Status200OK)]
    public IActionResult ImportStatus()
        => Ok(_importService.GetStatus());

    private uSyncCallbacks? GetCallbacksForClient(string? clientId)
    {
        var hubClient = clientId is null ? null :
            new HubClientService(_hubContext, clientId);

        return hubClient?.Callbacks() ?? null;

    }


    public class SyncUpgradeCheckResponse
    {
        public bool HasLegacyFolder { get; set; }
        public string? LegacyFolderPath { get; set; }
        public string[] LagacyTypes { get; set; } = [];
        public required string LastestFolder { get; set; }
        public required string LatestVersion { get; set; }
        public string[] IgnoredFolders { get; set; } = [];
        public bool HasVersionSevenFolder { get; set; }
        public bool HasDefaultFolderConfig { get; set; }
    }
}