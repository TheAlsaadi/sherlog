using System.Text.RegularExpressions;

namespace Sherlog.Core.Evidence;

/// <summary>Decides from the recorded paths whether the failing file belongs to the app's own folder.</summary>
internal static partial class AppFolder
{
    /// <summary>
    /// True when the failing file is the app's program file, or sits in the app's folder or below it. Folders that many
    /// programs share (System32, Downloads, a drive's root) don't count: being there says nothing about whose file it is.
    /// </summary>
    public static bool Contains(string? appPath, string? modulePath)
    {
        if (appPath is null || modulePath is null)
        {
            return false;
        }

        var cut = appPath.LastIndexOf('\\');
        if (cut < 0)
        {
            return false;
        }

        if (string.Equals(appPath, modulePath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return !SharedFolder().IsMatch(appPath[..cut])
            && modulePath.StartsWith(appPath[..(cut + 1)], StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"^(\\\\\?\\)?[a-z]:(\\windows(\\(system32|syswow64|sysarm32))?|(\\.*)?\\(downloads|desktop|temp))?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SharedFolder();
}
