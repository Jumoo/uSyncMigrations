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
    private DateTime _tokenExpires;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);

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

    public async Task<SyncLegacyUploadResult> UploadAsync(string zipPath, int? sourceVersion, bool replace, CancellationToken ct)
    {
        // a new body each try (a retry can't resend a stream that's been read).
        HttpContent CreateContent()
        {
            var content = new MultipartFormDataContent();
            var file = new StreamContent(File.OpenRead(zipPath));
            file.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            content.Add(file, "file", Path.GetFileName(zipPath));
            return content;
        }

        // no version: the site works it out from the files.
        var path = $"upload?replace={replace.ToString().ToLowerInvariant()}"
            + (sourceVersion is null ? string.Empty : $"&sourceVersion={sourceVersion}");
        return await SendAsync<SyncLegacyUploadResult>(HttpMethod.Post, path, CreateContent, ct);
    }

    private Task<T> GetAsync<T>(string path, CancellationToken ct)
        => SendAsync<T>(HttpMethod.Get, path, null, ct);

    private async Task<T> SendAsync<T>(HttpMethod method, string path, Func<HttpContent>? createContent, CancellationToken ct, bool readBody = true)
    {
        var token = await GetTokenAsync(ct);
        var response = await SendOnceAsync(method, path, createContent, token, ct);

        // the token can expire, or the site can restart and stop accepting it (the UI can be
        // open for a long time). Sign in again once and retry.
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            response.Dispose();
            token = await GetTokenAsync(ct, refresh: token);
            response = await SendOnceAsync(method, path, createContent, token, ct);
        }

        using var _ = response;

        if (response.IsSuccessStatusCode is false)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new SiteException(response.StatusCode, Describe(response.StatusCode, body));
        }

        if (readBody is false) return default!;

        return await response.Content.ReadFromJsonAsync<T>(Json.Options, ct)
            ?? throw new SiteException(response.StatusCode, "The site returned an empty response.");
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpMethod method, string path, Func<HttpContent>? createContent, string token, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, _apiBase + path) { Content = createContent?.Invoke() };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _http.SendAsync(request, ct);
    }

    /// <summary>
    ///  the access token, signing in when there isn't one, it's about to expire, or the
    ///  site turned down the one passed in <paramref name="refresh"/>.
    /// </summary>
    private async Task<string> GetTokenAsync(CancellationToken ct, string? refresh = null)
    {
        await _tokenLock.WaitAsync(ct);
        try
        {
            var stale = _token is null
                || DateTime.UtcNow >= _tokenExpires
                || (refresh is not null && refresh == _token);

            if (stale) await SignInAsync(ct);
            return _token!;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private async Task SignInAsync(CancellationToken ct)
    {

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
        // renew a minute early.
        var lifetime = token.Expires_in > 120 ? token.Expires_in - 60 : 240;
        _tokenExpires = DateTime.UtcNow.AddSeconds(lifetime);
    }

    private static string Describe(HttpStatusCode status, string body) => status switch
    {
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            "The API user isn't allowed to run migrations. Add it to the Administrators group.",
        HttpStatusCode.NotFound =>
            "The site doesn't have the uSync.Migrations API. Is uSync.Migrations installed on it?",
        _ => string.IsNullOrWhiteSpace(body) ? $"The site returned {(int)status} {status}." : body.Trim('"')
    };

    public void Dispose()
    {
        _http.Dispose();
        _tokenLock.Dispose();
    }
}

internal sealed class SiteException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}
