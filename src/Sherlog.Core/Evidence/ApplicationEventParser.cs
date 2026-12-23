using System.Globalization;
using System.Text.RegularExpressions;

namespace Sherlog.Core.Evidence;

/// <summary>Parses crash records from the Application log: events 1000, 1002 and 1001.</summary>
public static partial class ApplicationEventParser
{
    // Windows Error Reporting events worth keeping. App crashes and hangs (APPCRASH, AppHang*, BEX*) are already
    // recorded by events 1000 and 1002, blue screens (BlueScreen) by the System log's BugCheck event, and most
    // other report types are not crashes. LiveKernelEvent (for example a graphics hang, 0x141) has no other record.
    private static readonly HashSet<string> KeptReportNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "LiveKernelEvent",
    };

    /// <summary>Returns the crash this record describes, or null when it is not an application crash record.</summary>
    public static CrashEvent? Parse(RawEventRecord record)
    {
        var xml = EventXml.TryParse(record.Xml);
        if (xml is null)
        {
            return null;
        }

        return (xml.Provider, xml.EventId) switch
        {
            ("Application Error", 1000) => Crash(xml, record, EvidenceSources.ApplicationError) with
            {
                AppName = CrashEvent.FileNameOnly(xml.Data("AppName", 0)),
                AppVersion = xml.Data("AppVersion", 1),
                FaultingModule = CrashEvent.FileNameOnly(xml.Data("ModuleName", 3)),
                ModuleVersion = xml.Data("ModuleVersion", 4),
                ExceptionCode = CrashEvent.NormalizeCode(xml.Data("ExceptionCode", 6)),
                InOwnFolder = AppFolder.Contains(xml.Data("AppPath", 10), xml.Data("ModulePath", 11)),
            },
            ("Application Hang", 1002) => Crash(xml, record, EvidenceSources.ApplicationHang) with
            {
                AppName = CrashEvent.FileNameOnly(xml.Data("AppName", 0)),
                AppVersion = xml.Data("AppVersion", 1),
            },
            ("Windows Error Reporting", 1001) => ParseErrorReport(xml, record),
            _ => null,
        };
    }

    private static CrashEvent? ParseErrorReport(EventXml xml, RawEventRecord record)
    {
        var eventName = xml.Data("EventName", 2);
        if (eventName is null || !KeptReportNames.Contains(eventName))
        {
            return null;
        }

        var code = string.Equals(eventName, "LiveKernelEvent", StringComparison.OrdinalIgnoreCase)
            ? CrashEvent.NormalizeCode(xml.Data("P1", 5))
            : null;

        return Crash(xml, record, EvidenceSources.ErrorReport) with
        {
            EventName = eventName,
            BugCheckCode = code,
            ReportId = xml.Data("ReportId", 19),
            Time = DumpTime(xml.Data("AttachedFiles", 15)) is { } made && made < xml.TimeUtc ? made : xml.TimeUtc,
        };
    }

    // Windows logs a queued report again on every retry, for months, and the Application log only keeps the newest
    // events. So the oldest event left can be far younger than the problem. The dump's file name keeps the real time,
    // in the PC's local time zone (WATCHDOG-20261018-0954.dmp).
    private static DateTimeOffset? DumpTime(string? attachedFiles)
    {
        var stamp = DumpStamp().Match(attachedFiles ?? string.Empty);
        return stamp.Success && DateTime.TryParseExact(
            stamp.Groups[1].Value, "yyyyMMdd-HHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)
            ? new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local)).ToUniversalTime()
            : null;
    }

    [GeneratedRegex(@"\\LiveKernelReports\\[^\s]*-(\d{8}-\d{4})[^\\\s]*\.dmp", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DumpStamp();

    private static CrashEvent Crash(EventXml xml, RawEventRecord record, string source) =>
        new(
            Id: "app-" + xml.RecordId.ToString(CultureInfo.InvariantCulture),
            Time: xml.TimeUtc,
            Source: source,
            Provider: xml.Provider,
            EventId: xml.EventId,
            AppName: null,
            AppVersion: null,
            FaultingModule: null,
            ModuleVersion: null,
            ExceptionCode: null,
            BugCheckCode: null,
            EventName: null,
            Message: record.Message);
}
