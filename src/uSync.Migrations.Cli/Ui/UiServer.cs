using System.Security.Cryptography;
using System.Text;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;

using uSync.Migrations.Cli.Site;
using uSync.Migrations.Engine.Inventory;

namespace uSync.Migrations.Cli.Ui;

/// <summary>
///  the local web UI: a small Kestrel server on 127.0.0.1, serving the front end
///  and an API that calls the site (and the engine, for the offline analysis).
/// </summary>
/// <remarks>
///  it's only reachable from this machine, but any web page the user has open could
///  try to call it. So every API call needs the token from the URL we open, and the
///  Host header must be the local address (stops DNS rebinding).
/// </remarks>
internal static class UiServer
{
    public const string TokenHeader = "X-Usync-Migrate-Token";
    private const long _maxUploadBytes = 512L * 1024 * 1024;

    public static WebApplication Build(UiSession session, int port, string token, string webRoot)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            WebRootPath = webRoot,
            ContentRootPath = AppContext.BaseDirectory
        });

        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");
        builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = _maxUploadBytes);
        builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = _maxUploadBytes);
        builder.Services.Configure<JsonOptions>(o =>
        {
            foreach (var converter in Json.Options.Converters)
                o.SerializerOptions.Converters.Add(converter);
        });

        var app = builder.Build();

        app.Use(async (context, next) =>
        {
            if (IsLocalHost(context.Request.Host) is false)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            if (context.Request.Path.StartsWithSegments("/api") && HasToken(context, token) is false)
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers.XFrameOptions = "DENY";
            await next();
        });

        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = new PhysicalFileProvider(webRoot) });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(webRoot) });

        MapApi(app, session);

        return app;
    }

    private static void MapApi(WebApplication app, UiSession session)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/session", () => SessionResult(session));

        api.MapPost("/connect", async (ConnectRequest request, CancellationToken ct) => await Handle(async () =>
        {
            if (string.IsNullOrWhiteSpace(request.ClientId) || string.IsNullOrWhiteSpace(request.ClientSecret))
                throw new CliException("Enter the API user's client id and secret.");

            var settings = new SiteSettings(SiteSettings.ParseSite(request.Site ?? string.Empty),
                request.ClientId.Trim(), request.ClientSecret, request.Insecure);

            // check the details work before we keep them.
            using (var client = new MigrationsSiteClient(settings))
                await client.CheckAsync(ct);

            session.Connect(settings);
            return SessionResult(session);
        }));

        api.MapPost("/disconnect", () =>
        {
            session.Disconnect();
            return SessionResult(session);
        });

        api.MapPost("/files", async (HttpRequest request, CancellationToken ct) => await Handle(async () =>
        {
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file") ?? throw new CliException("No file uploaded.");

            await using var stream = file.OpenReadStream();
            var local = await session.SetFileAsync(file.FileName, stream, ct);
            return LocalAnalysis(local);
        }));

        api.MapGet("/files", () => session.File is null ? Results.NoContent() : Results.Ok(LocalAnalysis(session.File)));

        api.MapPost("/push", async (PushRequest request, CancellationToken ct) => await Handle(async () =>
        {
            var file = session.File ?? throw new CliException("Pick a uSync zip first.");
            if (file.Files.Version is 7)
                throw new CliException("Umbraco 7 files need the v13 edition of uSync.Migrations first.");

            // the site works out the version from the files.
            return await session.Client.UploadAsync(file.Path, null, request.Replace, ct);
        }));

        var site = api.MapGroup("/site");

        site.MapGet("/check", async (CancellationToken ct) => await Handle(() => session.Client.CheckAsync(ct)));

        site.MapPost("/analyse", async (CancellationToken ct) => await Handle(async () => new
        {
            inventory = await session.Client.InventoryAsync(ct),
            messages = await session.Client.AnalyseAsync(ct)
        }));

        site.MapPost("/upgrade", async (CancellationToken ct) => await Handle(() => session.Client.UpgradeAsync(ct)));

        site.MapPost("/import", async (CancellationToken ct) => await Handle(async () =>
        {
            await session.Client.ImportAsync(ct);
            return new { started = true };
        }));

        site.MapGet("/import-status", async (CancellationToken ct) => await Handle(() => session.Client.ImportStatusAsync(ct)));
    }

    private static object SessionResult(UiSession session)
    {
        var settings = session.Settings;
        return new
        {
            connected = settings is not null,
            site = settings?.Site.ToString(),
            clientId = settings?.ClientId,
            insecure = settings?.Insecure ?? false,
            fromEnvironment = session.SettingsFromEnvironment,
            file = session.File?.Name
        };
    }

    private static object LocalAnalysis(UiLocalFile file)
    {
        var inventory = new SyncMigrationInventoryBuilder(findMigrator: null)
            .Build(file.Name, file.Files.Files.Select(x => x.Node));

        return new
        {
            name = file.Name,
            root = file.Files.Root,
            version = file.Files.Version,
            unreadable = file.Files.Unreadable,
            inventory
        };
    }

    /// <summary>
    ///  turn the errors we expect into a message the UI can show.
    /// </summary>
    private static async Task<IResult> Handle<T>(Func<Task<T>> action)
    {
        try
        {
            return Results.Ok(await action());
        }
        catch (Exception ex) when (ex is CliException or SiteException or InvalidDataException or FileNotFoundException)
        {
            return Results.BadRequest(new { message = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            return Results.BadRequest(new { message = $"Couldn't reach the site: {ex.Message}" });
        }
    }

    private static Task<IResult> Handle<T>(Func<T> action) => Handle(() => Task.FromResult(action()));

    private static bool HasToken(HttpContext context, string token)
    {
        var supplied = context.Request.Headers[TokenHeader].ToString();
        return supplied.Length > 0
            && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(supplied), Encoding.UTF8.GetBytes(token));
    }

    private static bool IsLocalHost(HostString host)
        => host.Host is "127.0.0.1" or "localhost";

    public static string NewToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private sealed record ConnectRequest(string? Site, string? ClientId, string? ClientSecret, bool Insecure);

    private sealed record PushRequest(bool Replace);
}
