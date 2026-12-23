namespace Sherlog.Fixes.Actions;

/// <summary>The sites and settings pages a recipe may open. Adding one needs the owner's approval.</summary>
public static class AllowedLinks
{
    public const string SettingsScheme = "ms-settings:";

    private static readonly HashSet<string> Hosts = new(StringComparer.Ordinal)
    {
        "docs.sophos.com",
        "help.steampowered.com",
        "knowledge.broadcom.com",
        "learn.microsoft.com",
        "obsproject.com",
        "reshade.me",
        "support.avast.com",
        "support.discord.com",
        "support.microsoft.com",
        "support.overwolf.com",
        "www.amd.com",
        "www.battleye.com",
        "www.bitdefender.com",
        "www.easy.ac",
        "www.guru3d.com",
        "www.intel.com",
        "www.microsoft.com",
        "www.nvidia.com",
    };

    private static readonly HashSet<string> SettingsPages = new(StringComparer.Ordinal)
    {
        "appsfeatures",
        "windowsupdate",
        "windowsupdate-optionalupdates",
    };

    /// <summary>True for a plain https link to an approved site: exact host, normal port, no user name.</summary>
    public static bool IsAllowed(Uri url) =>
        url.IsAbsoluteUri
        && url.Scheme == Uri.UriSchemeHttps
        && url.IsDefaultPort
        && url.UserInfo.Length == 0
        && Hosts.Contains(url.IdnHost);

    public static bool IsAllowedSettingsPage(string page) => SettingsPages.Contains(page);
}
