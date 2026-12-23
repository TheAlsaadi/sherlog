using System.Globalization;

namespace Sherlog.Core.Evidence;

/// <summary>
/// One recorded crash, parsed from a raw Windows record.
/// Codes are normalized to lowercase "0x" + 8 hex digits; names are file names without paths; times are UTC.
/// </summary>
/// <param name="InOwnFolder">Windows recorded that the failing file sits in the app's own folder.</param>
public sealed record CrashEvent(
    string Id,
    DateTimeOffset Time,
    string Source,
    string? Provider,
    int? EventId,
    string? AppName,
    string? AppVersion,
    string? FaultingModule,
    string? ModuleVersion,
    string? ExceptionCode,
    string? BugCheckCode,
    string? EventName,
    string? Message,
    string? ReportId = null,
    bool InOwnFolder = false)
{
    /// <summary>
    /// Normalizes an exception or bug-check code to "0x" + 8 lowercase hex digits.
    /// Returns null when the value is missing or not a number.
    /// </summary>
    public static string? NormalizeCode(string? raw, bool fromDecimal = false)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var text = raw.Trim();
        uint value;
        if (fromDecimal)
        {
            if (!uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value))
            {
                return null;
            }
        }
        else
        {
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                text = text[2..];
            }

            if (!uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
            {
                return null;
            }
        }

        return "0x" + value.ToString("x8", CultureInfo.InvariantCulture);
    }

    /// <summary>Returns the file name part of a path, or null when empty.</summary>
    public static string? FileNameOnly(string? pathOrName)
    {
        if (string.IsNullOrWhiteSpace(pathOrName))
        {
            return null;
        }

        var trimmed = pathOrName.Trim();
        var cut = trimmed.LastIndexOfAny(['\\', '/']);
        return cut >= 0 ? trimmed[(cut + 1)..] : trimmed;
    }
}
