using System.CommandLine;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

using uSync.Migrations.Cli.Site;

namespace uSync.Migrations.Cli.Ui;

internal static class UiCommand
{
    public static Command Create()
    {
        var port = new Option<int>("--port", "-p")
        {
            Description = "Port for the local UI (default: a free port).",
            DefaultValueFactory = _ => 0
        };

        var noBrowser = new Option<bool>("--no-browser")
        {
            Description = "Don't open the browser, just print the address."
        };

        var command = new Command("ui", "Open the step-by-step migration screen in your browser (runs locally, on this machine only).")
        {
            port, noBrowser
        };

        command.SetAction(async (result, ct) =>
        {
            var webRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");
            if (File.Exists(Path.Combine(webRoot, "index.html")) is false)
            {
                throw new CliException("The UI files are missing. If you're running from source, build them first: " +
                    "npm ci && npm run build in src/uSync.Migrations.Cli/ui-client.");
            }

            // a site set on the command line or in the environment connects straight away.
            var settings = SiteSettings.TryFrom(result);
            using var session = new UiSession(settings, fromEnvironment: true);

            var token = UiServer.NewToken();
            var actualPort = result.GetValue(port) is > 0 and var p ? p : FreePort();

            await using var app = UiServer.Build(session, actualPort, token, webRoot);
            await app.StartAsync(ct);

            // the token goes in the fragment, so it's never sent in a request or logged.
            var url = $"http://127.0.0.1:{actualPort}/#token={token}";

            Console.WriteLine("uSync Migrations is running at:");
            Console.WriteLine($"  {url}");
            if (settings is not null) Console.WriteLine($"Connected to {settings.Site}");
            Console.WriteLine("Press Ctrl+C to stop.");

            if (result.GetValue(noBrowser) is false) OpenBrowser(url);

            try
            {
                await Task.Delay(Timeout.Infinite, ct);
            }
            catch (OperationCanceledException)
            {
                // Ctrl+C
            }

            await app.StopAsync(CancellationToken.None);
            return ExitCodes.Ok;
        });

        return command;
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void OpenBrowser(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // no browser (e.g. a server), the address is printed above.
        }
    }
}
