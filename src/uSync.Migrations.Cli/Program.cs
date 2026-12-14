using System.CommandLine;

using uSync.Migrations.Cli;
using uSync.Migrations.Cli.Commands;
using uSync.Migrations.Cli.Site;
using uSync.Migrations.Cli.Ui;

var root = new RootCommand(
    "Migrate legacy uSync files (Umbraco 8 - 16) into an Umbraco 17 site.\n\n" +
    "Typical run:\n" +
    "  usync-migrate analyse ./usync-export.zip      look at the files (offline)\n" +
    "  usync-migrate push ./usync-export.zip -s URL   upload them to the new site\n" +
    "  usync-migrate analyse -s URL                   check them against the site\n" +
    "  usync-migrate upgrade -s URL                   convert them\n" +
    "  usync-migrate import -s URL --wait             import them\n\n" +
    "Or do it all in the browser: usync-migrate ui\n\n" +
    "Exit codes: 0 ok, 1 needs attention, 2 error.")
{
    Options = { Json.JsonOption, SiteSettings.SiteOption, SiteSettings.InsecureOption },
    Subcommands =
    {
        AnalyseCommand.Create(),
        SiteCommands.Status(),
        SiteCommands.Push(),
        SiteCommands.Upgrade(),
        SiteCommands.Import(),
        UiCommand.Create(),
    }
};

try
{
    // we handle the errors we expect below, without a stack trace.
    return await root.Parse(args).InvokeAsync(new InvocationConfiguration { EnableDefaultExceptionHandler = false });
}
catch (Exception ex) when (ex is CliException or SiteException or FileNotFoundException or InvalidDataException)
{
    Output.Error(ex.Message);
    return ExitCodes.Error;
}
catch (HttpRequestException ex)
{
    Output.Error($"Couldn't reach the site: {ex.Message}");
    return ExitCodes.Error;
}
