using System.IO.Compression;

using Microsoft.Extensions.Logging;

using uSync.BackOffice.Services;
using uSync.Migrations.Engine.Files;

namespace uSync.Migrations.Core.Upload;

public interface ISyncLegacyUploadService
{
    /// <summary>
    ///  extract the uSync files from a zip into the legacy folder for the given version
    ///  (e.g. ~/uSync/v8 or ~/uSync/v9) so they can be analysed and upgraded.
    /// </summary>
    /// <param name="zipStream">the zip file</param>
    /// <param name="sourceVersion">
    ///  the uSync folder version the files came from (8 for Umbraco 8, 9 for Umbraco 9 - 13),
    ///  or null to work it out from the files.
    /// </param>
    /// <param name="replace">replace (and backup) the folder if it already exists</param>
    Task<SyncLegacyUploadResult> UploadAsync(Stream zipStream, int? sourceVersion, bool replace);
}

internal class SyncLegacyUploadService : ISyncLegacyUploadService
{
    /// <summary>
    ///  limits on what we will extract, uSync zips are config files, so
    ///  these are generous.
    /// </summary>
    private const int _maxFiles = 250_000;
    private const long _maxUncompressedBytes = 2L * 1024 * 1024 * 1024; // 2GB

    private static readonly int _currentVersion = BackOffice.uSync.Version.Major;

    private readonly ISyncFileService _syncFileService;
    private readonly ILogger<SyncLegacyUploadService> _logger;

    public SyncLegacyUploadService(ISyncFileService syncFileService, ILogger<SyncLegacyUploadService> logger)
    {
        _syncFileService = syncFileService;
        _logger = logger;
    }

    public async Task<SyncLegacyUploadResult> UploadAsync(Stream zipStream, int? sourceVersion, bool replace)
    {
        ZipArchive archive;
        try
        {
            archive = new ZipArchive(zipStream, ZipArchiveMode.Read);
        }
        catch (InvalidDataException)
        {
            return Fail("The file isn't a valid zip file.");
        }

        using (archive)
        {
            var files = SyncLegacyZipReader.GetFiles(archive);
            if (files.Count == 0)
            {
                return Fail("We couldn't find any uSync files in the zip. " +
                    "It should contain the uSync folders (e.g. ContentTypes, DataTypes, Content).");
            }

            if (files.Count > _maxFiles)
                return Fail($"The zip contains too many files ({files.Count:N0}).");

            if (files.Sum(x => x.Entry.Length) > _maxUncompressedBytes)
                return Fail("The zip is too big to extract.");

            // what's in the files wins over what we were told: v7 files can't be migrated here.
            var detected = SyncLegacyVersion.Detect(archive);
            var version = detected == 7 ? 7 : sourceVersion ?? detected ?? SyncLegacyVersion.Default;

            if (version < 8)
            {
                return Fail("These are Umbraco 7 uSync files, which can't be migrated by this version of uSync.Migrations. " +
                    "Use the v13 edition of uSync.Migrations to migrate them to Umbraco 13 first, and then bring them to this site.");
            }

            if (version >= _currentVersion)
            {
                return Fail($"These files are already from uSync {version}, so they don't need migrating. " +
                    $"Copy them into uSync/v{_currentVersion} and import them with uSync.");
            }

            var folderPath = $"~/uSync/v{version}";

            if (_syncFileService.DirectoryExists(folderPath)
                && _syncFileService.DirectoryHasChildren(folderPath))
            {
                if (replace is false)
                {
                    return Fail($"There is already a {folderPath} folder on this site. " +
                        "Choose 'replace' to back it up and replace it with the files in the zip.");
                }

                var backup = $"{folderPath}-backup-{DateTime.Now:yyyyMMdd-HHmmss}";
                _syncFileService.CopyFolder(folderPath, backup);
                _syncFileService.DeleteFolder(folderPath, false);
                _logger.LogInformation("Moved existing legacy folder {folder} to {backup}", folderPath, backup);
            }

            var root = Path.GetFullPath(_syncFileService.GetAbsPath(folderPath));
            Directory.CreateDirectory(root);
            var rootWithSeparator = root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;

            foreach (var file in files)
            {
                var target = Path.GetFullPath(Path.Combine(root, file.RelativePath));

                // never write outside the folder.
                if (target.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase) is false)
                {
                    _logger.LogWarning("Skipping zip entry {entry} it is outside the target folder", file.Entry.FullName);
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);

                await using var source = file.Entry.Open();
                await using var destination = File.Create(target);
                await source.CopyToAsync(destination);
            }

            _logger.LogInformation("Extracted {count} legacy uSync files to {folder}", files.Count, folderPath);

            return new SyncLegacyUploadResult
            {
                Success = true,
                FolderPath = folderPath,
                FileCount = files.Count,
                Message = $"Extracted {files.Count:N0} files to {folderPath}"
            };
        }
    }

    private static SyncLegacyUploadResult Fail(string message)
        => new() { Success = false, Message = message };
}
