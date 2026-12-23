namespace Sherlog.Fixes.Actions;

/// <summary>One step of a fix. Only the approved actions exist as types (ADR 0020), so nothing else can be asked for.</summary>
public abstract record FixAction
{
    /// <summary>The action's name in recipes, for example <c>show_guidance</c>.</summary>
    public abstract string Name { get; }
}

/// <summary>Show steps the person follows themselves.</summary>
public sealed record ShowGuidance(string Guide) : FixAction
{
    public override string Name => ActionNames.ShowGuidance;
}

/// <summary>Open a page in Windows Settings. <paramref name="Page"/> is the part after <c>ms-settings:</c>.</summary>
public sealed record OpenSettingsPage(string Page) : FixAction
{
    public override string Name => ActionNames.OpenSettingsPage;
}

/// <summary>Open a link on an approved site.</summary>
public sealed record OpenUrl(Uri Url) : FixAction
{
    public override string Name => ActionNames.OpenUrl;
}

/// <summary>Ask the game's launcher to check its files. Sherlog finds the game itself; a recipe can't name one.</summary>
public sealed record VerifyGameFiles : FixAction
{
    public override string Name => ActionNames.VerifyGameFiles;
}

/// <summary>Turn off an app that starts with Windows. <paramref name="Program"/> is a file name such as <c>Example.exe</c>.</summary>
public sealed record DisableStartupEntry(string Program) : FixAction
{
    public override string Name => ActionNames.DisableStartupEntry;
}

/// <summary>Run one of Windows' own file checks, and offer its repair if it finds damage.</summary>
public sealed record RunSystemCheck(SystemCheck Check) : FixAction
{
    public override string Name => ActionNames.RunSystemCheck;
}

public enum SystemCheck
{
    /// <summary>Windows' store of spare system files.</summary>
    Dism,

    /// <summary>The system files in use.</summary>
    Sfc,
}

internal static class ActionNames
{
    public const string ShowGuidance = "show_guidance";
    public const string OpenSettingsPage = "open_settings_page";
    public const string OpenUrl = "open_url";
    public const string VerifyGameFiles = "verify_game_files";
    public const string DisableStartupEntry = "disable_startup_entry";
    public const string RunSystemCheck = "run_system_check";
}
