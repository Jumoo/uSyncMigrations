using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using uSync.Migrations.Engine.Files;
using uSync.Migrations.Engine.Inventory;

namespace uSync.Migrations.Cli.Site;

/// <summary>
///  talks to the uSync.Migrations API on an Umbraco site, signed in as an API user.
/// </summary>
/// <remarks>
///  API users sign in with client credentials (Users > API users in the backoffice).
///  The migrations API needs admin access, so the API user must be an administrator.
/// </remarks>
internal sealed class MigrationsSiteClient : IDisposable
{
    private const string _apiBase = "umbraco/usync-migrations/api/v1/";
    private const string _tokenPath = "umbraco/management/api/v1/security/back-office/token";

    private readonly HttpClient _http;
    private readonly SiteSettings _settings;
    private string? _token;

    public MigrationsSiteClient(SiteSettings settings)
    {
        _settings = settings;

        var handler = new HttpClientHandler();
        if (settings.Insecure)
        {
            // local dev sites often run on a self-signed certificate.
            handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
        }

        _http = new HttpClient(handler)
        {
            BaseAddress = settings.Site,
            Timeout = TimeSpan.FromMinutes(10)
        };
    }

    public Task<SiteCheckResponse> CheckAsync(CancellationToken ct)
        => GetAsync<SiteCheckResponse>("check", ct);

    public Task<SyncMigrationInventory> InventoryAsync(CancellationToken ct)
        => GetAsync<SyncMigrationInventory>("inventory", ct);

    public Task<List<SiteUpgradeMessage>> AnalyseAsync(CancellationToken ct)
        => SendAsync<List<SiteUpgradeMessage>>(HttpMethod.Post, "analyze", null, ct);

    public Task<List<SiteUpgradeMessage>> UpgradeAsync(CancellationToken ct)
        => SendAsync<List<SiteUpgradeMessage>>(HttpMethod.Post, "upgrade", null, ct);

    public Task<SiteImportStatus> ImportStatusAsync(CancellationToken ct)
        => GetAsync<SiteImportStatus>("import-status", ct);

    public async Task ImportAsync(CancellationToken ct)
        => await SendAsync<object?>(HttpMethod.Post, "import", null, ct, readBody: false);

    public async Task<SyncLegacyUploadResult> UploadAsync(string zipPath, int sourceVersion, bool replace, CancellationToken ct)
    {
        await using var stream = File.OpenRead(zipPath);
        using var content = new MultipartFormDataContent();
        var file = new StreamContent(stream);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        content.Add(file, "file", Path.GetFileName(zipPath));

        var path = $"upload?sourceVersion={sourceVersion}&replace={replace.ToString().ToLowerInvariant()}";
        return await SendAsync<SyncLegacyUploadResult>(HttpMethod.Post, path, content, ct);
    }

    private Task<T> GetAsync<T>(string path, CancellationToken ct)
        => SendAsync<T>(HttpMethod.Get, path, null, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken ct, bool readBody = true)
    {
        await EnsureTokenAsync(ct);

        using var request = new HttpRequestMessage(method, _apiBase + path) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _token);

        using var response = await _http.SendAsync(request, ct);

        if (response.IsSuccessStatusCode is false)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new SiteException(response.StatusCode, Describe(response.StatusCode, body));
        }

        if (readBody is false) return default!;

        return await response.Content.ReadFromJsonAsync<T>(Json.Options, ct)
            ?? throw new SiteException(response.StatusCode, "The site returned an empty response.");
    }

    private async Task EnsureTokenAsync(CancellationToken ct)
    {
        if (_token is not null) return;

        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = _settings.ClientId,
            ["client_secret"] = _settings.ClientSecret,
        });

        using var response = await _http.PostAsync(_tokenPath, form, ct);
        if (response.IsSuccessStatusCode is false)
        {
            throw new SiteException(response.StatusCode,
                "Couldn't sign in to the site. Check the API user's client id and secret, " +
                $"and that the site is running Umbraco 17 at {_settings.Site}.");
        }

        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(Json.Options, ct);
        _token = token?.Access_token ?? throw new SiteException(response.StatusCode, "The site didn't return an access token.");
    }

    private static string Describe(HttpStatusCode status, string body) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            "The API user isn't allowed to run migrations. Add it to the Administrators group.",
        HttpStatusCode.NotFound =>
            "The site doesn't have the uSync.Migrations API. Is uSync.Migrations installed on it?",
        _ => string.IsNullOrWhiteSpace(body) ? $"The site returned {(int)status} {status}." : body.Trim('"')
    };

    public void Dispose() => _http.Dispose();
}

internal sealed class SiteException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}
