using Sherlog.Fixes.Actions;

namespace Sherlog.Fixes.Tests.Actions;

public class ActionParserTests
{
    private static FixAction Parse(string action, params (string Key, string Value)[] parameters) =>
        ActionParser.Parse(action, parameters.ToDictionary(p => p.Key, p => p.Value));

    [Fact]
    public void Parses_each_approved_action()
    {
        Assert.Equal(new ShowGuidance("update-bios"), Parse("show_guidance", ("guide", "update-bios")));
        Assert.Equal(new OpenSettingsPage("windowsupdate"), Parse("open_settings_page", ("uri", "ms-settings:windowsupdate")));
        Assert.Equal(new OpenUrl(new Uri("https://learn.microsoft.com/en-us/x")), Parse("open_url", ("url", "https://learn.microsoft.com/en-us/x")));
        Assert.Equal(new VerifyGameFiles(), Parse("verify_game_files"));
        Assert.Equal(new DisableStartupEntry("Example App.exe"), Parse("disable_startup_entry", ("program", "Example App.exe")));
        Assert.Equal(new RunSystemCheck(SystemCheck.Sfc), Parse("run_system_check", ("check", "sfc")));
        Assert.Equal(new RunSystemCheck(SystemCheck.Dism), Parse("run_system_check", ("check", "dism")));
    }

    [Theory]
    [InlineData("run_command")]
    [InlineData("run_script")]
    [InlineData("rollback_driver")]
    [InlineData("end_process")]
    [InlineData("set_allowlisted_setting")]
    [InlineData("Show_Guidance")]
    [InlineData("")]
    public void Refuses_actions_that_are_not_approved(string action)
    {
        Assert.Throws<FormatException>(() => Parse(action, ("guide", "update-bios")));
    }

    [Theory]
    [InlineData("show_guidance")]
    [InlineData("open_settings_page")]
    [InlineData("open_url")]
    [InlineData("disable_startup_entry")]
    [InlineData("run_system_check")]
    public void Refuses_a_missing_parameter(string action)
    {
        Assert.Throws<FormatException>(() => Parse(action));
    }

    [Fact]
    public void Refuses_an_extra_parameter()
    {
        Assert.Throws<FormatException>(() => Parse("run_system_check", ("check", "sfc"), ("arguments", "/offbootdir=D:\\")));
        Assert.Throws<FormatException>(() => Parse("verify_game_files", ("appid", "730")));
    }

    [Theory]
    [InlineData("http://learn.microsoft.com/")]
    [InlineData("https://learn.microsoft.com.evil.example/")]
    [InlineData("https://evil.example/learn.microsoft.com")]
    [InlineData("https://user@learn.microsoft.com/")]
    [InlineData("https://learn.microsoft.com:8443/")]
    [InlineData("https://learn.microsoft.com\\@evil.example/")]
    [InlineData("https://learn.microsoft.com/a b")]
    [InlineData(" https://learn.microsoft.com/")]
    [InlineData("https://learn.microsoft.com/\n")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData("ms-settings:windowsupdate")]
    [InlineData("learn.microsoft.com")]
    public void Refuses_links_that_are_not_allowed(string url)
    {
        Assert.Throws<FormatException>(() => Parse("open_url", ("url", url)));
    }

    [Theory]
    [InlineData("ms-settings:privacy")]
    [InlineData("ms-settings:")]
    [InlineData("ms-settings:windowsupdate?x=1")]
    [InlineData("MS-SETTINGS:windowsupdate")]
    [InlineData("windowsupdate")]
    [InlineData("https://learn.microsoft.com/")]
    public void Refuses_settings_pages_that_are_not_allowed(string uri)
    {
        Assert.Throws<FormatException>(() => Parse("open_settings_page", ("uri", uri)));
    }

    [Theory]
    [InlineData("C:\\x\\a.exe")]
    [InlineData("..\\a.exe")]
    [InlineData("x/a.exe")]
    [InlineData("*.exe")]
    [InlineData("a?.exe")]
    [InlineData(".exe")]
    [InlineData("a.exe ")]
    [InlineData("a.exe\n")]
    [InlineData("a.exe:stream.exe")]
    [InlineData("a.cmd")]
    [InlineData("a")]
    public void Refuses_startup_programs_that_are_not_a_plain_file_name(string program)
    {
        Assert.Throws<FormatException>(() => Parse("disable_startup_entry", ("program", program)));
    }

    // These don't show on screen, so the name a person approves could look different from the real one.
    [Theory]
    [InlineData("Example\u202Egnp.exe")] // right-to-left override
    [InlineData("Exam\u200Bple.exe")] // zero-width space
    [InlineData("Example\u0085.exe")] // a control character above ASCII
    public void Refuses_hidden_characters_in_a_program_name(string program)
    {
        Assert.Throws<FormatException>(() => Parse("disable_startup_entry", ("program", program)));
    }

    [Fact]
    public void Accepts_program_names_in_other_scripts()
    {
        Assert.Equal(new DisableStartupEntry("تجربة.exe"), Parse("disable_startup_entry", ("program", "تجربة.exe")));
    }

    [Fact]
    public void Refuses_a_very_long_program_name()
    {
        Assert.Throws<FormatException>(() => Parse("disable_startup_entry", ("program", new string('a', 300) + ".exe")));
    }

    [Theory]
    [InlineData("chkdsk")]
    [InlineData("SFC")]
    [InlineData("0")]
    [InlineData("sfc /scannow")]
    public void Refuses_unknown_system_checks(string check)
    {
        Assert.Throws<FormatException>(() => Parse("run_system_check", ("check", check)));
    }

    [Theory]
    [InlineData("../secret")]
    [InlineData("Update-Bios")]
    [InlineData("update-bios\n")]
    [InlineData("")]
    public void Refuses_guide_names_that_are_not_plain_ids(string guide)
    {
        Assert.Throws<FormatException>(() => Parse("show_guidance", ("guide", guide)));
    }
}
