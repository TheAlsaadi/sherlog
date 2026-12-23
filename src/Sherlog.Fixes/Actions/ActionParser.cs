using System.Text.RegularExpressions;

namespace Sherlog.Fixes.Actions;

/// <summary>
/// Turns an action's name and parameters into a typed action. Anything not exactly allowed is refused, including extra
/// parameters (threats T5 and T8 in docs/threat-model.md).
/// </summary>
public static partial class ActionParser
{
    private const int MaxNameLength = 100;

    /// <exception cref="FormatException">The action isn't approved, or a parameter is missing, extra or not allowed.</exception>
    public static FixAction Parse(string action, IReadOnlyDictionary<string, string> parameters)
    {
        switch (action)
        {
            case ActionNames.ShowGuidance:
                return new ShowGuidance(Guide(Only(action, parameters, "guide")));
            case ActionNames.OpenSettingsPage:
                return new OpenSettingsPage(SettingsPage(Only(action, parameters, "uri")));
            case ActionNames.OpenUrl:
                return new OpenUrl(Url(Only(action, parameters, "url")));
            case ActionNames.VerifyGameFiles:
                return parameters.Count == 0
                    ? new VerifyGameFiles()
                    : throw new FormatException($"{action} takes no parameters.");
            case ActionNames.DisableStartupEntry:
                return new DisableStartupEntry(Program(Only(action, parameters, "program")));
            case ActionNames.RunSystemCheck:
                return new RunSystemCheck(Check(Only(action, parameters, "check")));
            default:
                throw new FormatException($"'{action}' is not an approved action.");
        }
    }

    private static string Only(string action, IReadOnlyDictionary<string, string> parameters, string name) =>
        parameters.Count == 1 && parameters.TryGetValue(name, out var value)
            ? value
            : throw new FormatException($"{action} needs exactly one parameter: {name}.");

    private static string Guide(string id) =>
        id.Length <= MaxNameLength && GuideId().IsMatch(id)
            ? id
            : throw new FormatException("A guide name is lowercase words joined by '-'.");

    private static string SettingsPage(string uri) =>
        uri.StartsWith(AllowedLinks.SettingsScheme, StringComparison.Ordinal)
        && AllowedLinks.IsAllowedSettingsPage(uri[AllowedLinks.SettingsScheme.Length..])
            ? uri[AllowedLinks.SettingsScheme.Length..]
            : throw new FormatException($"'{uri}' is not an approved settings page.");

    // Uri quietly fixes some odd input (it trims spaces and turns '\' into '/'), so odd input is refused before parsing.
    private static Uri Url(string text) =>
        !text.Any(c => c == '\\' || char.IsWhiteSpace(c) || char.IsControl(c))
        && Uri.TryCreate(text, UriKind.Absolute, out var url)
        && AllowedLinks.IsAllowed(url)
            ? url
            : throw new FormatException($"'{text}' is not an https link to an approved site.");

    private static string Program(string name) =>
        name.Length <= MaxNameLength && ProgramFile().IsMatch(name)
            ? name
            : throw new FormatException("A startup program is a file name ending in .exe, without a folder or wildcards.");

    private static SystemCheck Check(string check) => check switch
    {
        "dism" => SystemCheck.Dism,
        "sfc" => SystemCheck.Sfc,
        _ => throw new FormatException($"'{check}' is not a known system check. Use dism or sfc."),
    };

    // \z, not $: $ would also accept a trailing newline.
    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex GuideId();

    [GeneratedRegex(@"\A[^\\/:*?""<>|\x00-\x1f]+\.exe\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ProgramFile();
}
