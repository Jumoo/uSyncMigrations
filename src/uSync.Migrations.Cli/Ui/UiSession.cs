using uSync.Migrations.Cli.Site;
using uSync.Migrations.Engine.Files;

namespace uSync.Migrations.Cli.Ui;

/// <summary>
///  what the local UI is working with: the zip the user picked, and the site they connected to.
/// </summary>
/// <remarks>
///  in memory only. Nothing (and never the API user's secret) is written to disk,
///  apart from the uploaded zip, which goes in a temp folder that is deleted on exit.
/// </remarks>
internal sealed class UiSession : IDisposable
{
    private readonly Lock _lock = new();
    private readonly string _tempFolder = Path.Combine(Path.GetTempPath(), "usync-migrate", Guid.NewGuid().ToString("N"));

    private SiteSettings? _settings;
    private MigrationsSiteClient? _client;

    public UiSession(SiteSettings? settings, bool fromEnvironment)
    {
        if (settings is not null) Connect(settings);
        SettingsFromEnvironment = fromEnvironment && settings is not null;
    }

    public bool SettingsFromEnvironment { get; private set; }

    public SiteSettings? Settings { get { lock (_lock) return _settings; } }

    /// <summary>
    ///  the zip the user picked, and what's in it.
    /// </summary>
    public UiLocalFile? File { get; private set; }

    public MigrationsSiteClient Client
    {
        get
        {
            lock (_lock)
            {
                return _client ?? throw new CliException("Not connected to a site.");
            }
        }
    }

    public void Connect(SiteSettings settings)
    {
        lock (_lock)
        {
            _client?.Dispose();
            _settings = settings;
            _client = new MigrationsSiteClient(settings);
            SettingsFromEnvironment = false;
        }
    }

    public void Disconnect()
    {
        lock (_lock)
        {
            _client?.Dispose();
            _client = null;
            _settings = null;
            SettingsFromEnvironment = false;
        }
    }

    /// <summary>
    ///  save an uploaded zip to the temp folder, and load it.
    /// </summary>
    public async Task<UiLocalFile> SetFileAsync(string name, Stream stream, CancellationToken ct)
    {
        Directory.CreateDirectory(_tempFolder);
        var path = Path.Combine(_tempFolder, $"{Guid.NewGuid():N}.zip");

        await using (var file = System.IO.File.Create(path))
        {
            await stream.CopyToAsync(file, ct);
        }

        SyncLegacyFileSet files;
        try
        {
            files = SyncLegacyFileSet.Load(path);
        }
        catch
        {
            System.IO.File.Delete(path);
            throw;
        }

        var previous = File;
        File = new UiLocalFile(Path.GetFileName(name), path, files);

        if (previous is not null && System.IO.File.Exists(previous.Path))
            System.IO.File.Delete(previous.Path);

        return File;
    }

    public void Dispose()
    {
        _client?.Dispose();
        try
        {
            if (Directory.Exists(_tempFolder)) Directory.Delete(_tempFolder, true);
        }
        catch (IOException)
        {
            // the OS will tidy the temp folder up eventually.
        }
    }
}

internal sealed record UiLocalFile(string Name, string Path, SyncLegacyFileSet Files);
