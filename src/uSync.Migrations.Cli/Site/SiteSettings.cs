using System.CommandLine;

namespace uSync.Migrations.Cli.Site;

/// <summary>
///  where the site is and how to sign in to it.
/// </summary>
/// <remarks>
///  the secret only ever comes from the environment, never the command line,
///  so it doesn't end up in shell history or process lists.
/// </remarks>
internal sealed record SiteSettings(Uri Site, string ClientId, string ClientSecret, bool Insecure)
{
    /// <summary>
    ///  never write the secret out (records print all their properties by default).
    /// </summary>
    public override string ToString() => $"{Site} ({ClientId})";

    /// <exception cref="CliException">the url isn't valid</exception>
    public static Uri ParseSite(string site)
    {
        if (Uri.TryCreate(site.Trim().TrimEnd('/') + "/", UriKind.Absolute, out var uri) is false
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            throw new CliException($"'{site}' isn't a valid site URL.");
        return uri;
    }

    public const string SiteVariable = "USYNC_MIGRATE_SITE";
    public const string ClientIdVariable = "USYNC_MIGRATE_CLIENT_ID";
    public const string ClientSecretVariable = "USYNC_MIGRATE_CLIENT_SECRET";

    public static readonly Option<string?> SiteOption = new("--site", "-s")
    {
        Description = $"URL of the Umbraco 17 site (or set {SiteVariable}). Sign in with an API user: set {ClientIdVariable} and {ClientSecretVariable}.",
        Recursive = true
    };

    public static readonly Option<bool> InsecureOption = new("--insecure")
    {
        Description = "Accept the site's certificate even if it isn't trusted (for local dev sites).",
        Recursive = true
    };

    /// <summary>
    ///  is a site set (on the command line or in the environment)?
    /// </summary>
    public static bool HasSite(ParseResult result)
        => string.IsNullOrWhiteSpace(result.GetValue(SiteOption) ?? Environment.GetEnvironmentVariable(SiteVariable)) is false;

    /// <summary>
    ///  the site settings, if everything is set (no exception if it isn't).
    /// </summary>
    public static SiteSettings? TryFrom(ParseResult result)
    {
        try
        {
            return HasSite(result) ? From(result) : null;
        }
        catch (CliException)
        {
            return null;
        }
    }

    /// <exception cref="CliException">something is missing</exception>
    public static SiteSettings From(ParseResult result)
    {
        var site = result.GetValue(SiteOption) ?? Environment.GetEnvironmentVariable(SiteVariable);
        if (string.IsNullOrWhiteSpace(site))
            throw new CliException($"No site. Use --site <url> or set {SiteVariable}.");

        var uri = ParseSite(site);

        var clientId = Environment.GetEnvironmentVariable(ClientIdVariable);
        var clientSecret = Environment.GetEnvironmentVariable(ClientSecretVariable);
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            throw new CliException(
                $"Set {ClientIdVariable} and {ClientSecretVariable} to the client credentials of an API user " +
                "(Users > API users in the backoffice, in the Administrators group).");
        }

        return new SiteSettings(uri, clientId, clientSecret, result.GetValue(InsecureOption));
    }
}
