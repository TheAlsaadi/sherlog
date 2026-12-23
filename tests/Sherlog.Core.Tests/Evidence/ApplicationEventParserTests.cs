using Sherlog.Core.Evidence;

namespace Sherlog.Core.Tests.Evidence;

public class ApplicationEventParserTests
{
    [Fact]
    public void AppError_named_data_maps_all_fields()
    {
        var crash = ApplicationEventParser.Parse(Fixture.Event("Application", "app-error-1000-named.xml"));

        Assert.NotNull(crash);
        Assert.Equal("app-4242", crash.Id);
        Assert.Equal(EvidenceSources.ApplicationError, crash.Source);
        Assert.Equal("Application Error", crash.Provider);
        Assert.Equal(1000, crash.EventId);
        Assert.Equal(new DateTimeOffset(2026, 11, 20, 14, 30, 0, TimeSpan.Zero), crash.Time.AddTicks(-1234567));
        Assert.Equal(TimeSpan.Zero, crash.Time.Offset);
        Assert.Equal("SherlogTestGame.exe", crash.AppName);
        Assert.Equal("1.2.3.4", crash.AppVersion);
        Assert.Equal("FakeOverlay64.dll", crash.FaultingModule);
        Assert.Equal("5.6.7.8", crash.ModuleVersion);
        Assert.Equal("0xc0000005", crash.ExceptionCode);
        Assert.Null(crash.BugCheckCode);
    }

    [Fact]
    public void AppError_positional_data_maps_same_fields()
    {
        var crash = ApplicationEventParser.Parse(Fixture.Event("Application", "app-error-1000-positional.xml"));

        Assert.NotNull(crash);
        Assert.Equal("app-4243", crash.Id);
        Assert.Equal("SherlogTestGame.exe", crash.AppName);
        Assert.Equal("1.2.3.4", crash.AppVersion);
        Assert.Equal("FakeOverlay64.dll", crash.FaultingModule);
        Assert.Equal("5.6.7.8", crash.ModuleVersion);
        Assert.Equal("0xc0000005", crash.ExceptionCode);
    }

    [Theory]
    [InlineData(@"C:\Games\Fake\Game.exe", @"C:\Games\Fake\engine.dll", true)]
    [InlineData(@"C:\Games\Fake\Game.exe", @"c:\games\fake\Game.exe", true)]
    [InlineData(@"C:\Games\Fake\Game.exe", @"C:\Games\Fake\bin\engine.dll", true)]
    [InlineData(@"C:\Windows\System32\drivers\Maker\Service.exe", @"C:\Windows\System32\drivers\Maker\agent.dll", true)]
    [InlineData(@"C:\Games\Fake\Game.exe", @"C:\Games\Fake Two\engine.dll", false)]
    [InlineData(@"C:\Games\Fake\Game.exe", @"C:\Windows\System32\ntdll.dll", false)]
    [InlineData(@"C:\Games\Fake\Game.exe", "engine.dll", false)]
    [InlineData(@"C:\Games\Fake\Game.exe", "", false)]
    // Folders many programs share: the same folder says nothing about whose file it is.
    [InlineData(@"C:\WINDOWS\system32\svchost.exe", @"C:\WINDOWS\System32\bcrypt.dll", false)]
    [InlineData(@"C:\Windows\explorer.exe", @"C:\Windows\System32\shell32.dll", false)]
    [InlineData(@"C:\Windows\SysWOW64\tool.exe", @"C:\Windows\SysWOW64\ntdll.dll", false)]
    [InlineData(@"C:\Users\USER\Downloads\tool.exe", @"C:\Users\USER\Downloads\other.dll", false)]
    [InlineData(@"D:\tool.exe", @"D:\Other\other.dll", false)]
    // A program's own file is its own wherever it sits.
    [InlineData(@"C:\Windows\System32\tool.exe", @"C:\Windows\System32\tool.exe", true)]
    public void AppError_knows_when_the_failing_file_is_in_the_apps_own_folder(string app, string module, bool expected)
    {
        var record = Fixture.Event("Application", "app-error-1000-named.xml");
        record = record with
        {
            Xml = record.Xml
                .Replace(@"C:\Games\SherlogTestGame\SherlogTestGame.exe", app)
                .Replace(@"C:\Games\SherlogTestGame\FakeOverlay64.dll", module),
        };

        Assert.Equal(expected, ApplicationEventParser.Parse(record)!.InOwnFolder);
    }

    [Fact]
    public void AppHang_maps_app_name_and_version()
    {
        var crash = ApplicationEventParser.Parse(Fixture.Event("Application", "app-hang-1002.xml"));

        Assert.NotNull(crash);
        Assert.Equal("app-5001", crash.Id);
        Assert.Equal(EvidenceSources.ApplicationHang, crash.Source);
        Assert.Equal(1002, crash.EventId);
        Assert.Equal("SherlogTestGame.exe", crash.AppName);
        Assert.Equal("1.2.3.4", crash.AppVersion);
        Assert.Null(crash.FaultingModule);
        Assert.Null(crash.ExceptionCode);
    }

    [Fact]
    public void Wer_appcrash_is_ignored_because_event_1000_already_has_it()
    {
        Assert.Null(ApplicationEventParser.Parse(Fixture.Event("Application", "wer-1001-appcrash.xml")));
    }

    [Fact]
    public void Wer_livekernelevent_maps_event_name_and_code()
    {
        var crash = ApplicationEventParser.Parse(Fixture.Event("Application", "wer-1001-livekernelevent-141.xml"));

        Assert.NotNull(crash);
        Assert.Equal("app-4245", crash.Id);
        Assert.Equal(EvidenceSources.ErrorReport, crash.Source);
        Assert.Equal("LiveKernelEvent", crash.EventName);
        Assert.Equal("0x00000141", crash.BugCheckCode);
    }

    [Theory]
    [InlineData("WindowsUpdateFailure3")]
    [InlineData("AppHangB1")]
    [InlineData("BEX64")]
    [InlineData("BlueScreen")] // duplicates the System log's BugCheck event
    public void Wer_reports_other_than_live_kernel_events_are_ignored(string eventName)
    {
        var xml = Fixture.Text("events", "wer-1001-livekernelevent-141.xml").Replace("LiveKernelEvent", eventName);

        Assert.Null(ApplicationEventParser.Parse(new RawEventRecord("Application", xml, null)));
    }

    [Fact]
    public void Wer_report_id_is_read()
    {
        var crash = ApplicationEventParser.Parse(Fixture.Event("Application", "wer-1001-livekernelevent-141.xml"));

        Assert.Equal("11111111-2222-3333-4444-555555555555", crash?.ReportId);
    }

    [Fact]
    public void Wer_positional_data_reads_event_name_and_p1()
    {
        var xml = System.Text.RegularExpressions.Regex.Replace(
            Fixture.Text("events", "wer-1001-livekernelevent-141.xml"), " Name=\"[A-Za-z0-9]+\"", string.Empty);
        Assert.DoesNotContain("Name=\"P1\"", xml);

        var crash = ApplicationEventParser.Parse(new RawEventRecord("Application", xml, null));

        Assert.Equal("LiveKernelEvent", crash?.EventName);
        Assert.Equal("0x00000141", crash?.BugCheckCode);
    }

    [Fact]
    public void Unrelated_event_returns_null()
    {
        Assert.Null(ApplicationEventParser.Parse(Fixture.Event("Application", "unrelated-app-event.xml")));
    }

    [Fact]
    public void Message_is_carried_through()
    {
        var crash = ApplicationEventParser.Parse(
            Fixture.Event("Application", "app-error-1000-named.xml", message: "Faulting application name: x"));

        Assert.Equal("Faulting application name: x", crash?.Message);
    }

    [Theory]
    [InlineData(@"C:\Games\Thing\game.exe", "game.exe")]
    [InlineData("game.exe", "game.exe")]
    [InlineData("  ", null)]
    public void FileNameOnly_strips_paths(string input, string? expected)
    {
        Assert.Equal(expected, CrashEvent.FileNameOnly(input));
    }
}
