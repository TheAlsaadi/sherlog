namespace Sherlog.Fixes.Actions;

/// <summary>When each action may be offered (ADR 0020 and ADR 0021).</summary>
public static class ActionPolicy
{
    /// <summary>
    /// False for actions that change the PC on a guess: they need a diagnosis that is at least Likely. Windows' own file
    /// check is allowed because it only looks, and its repair waits until the check finds damage.
    /// </summary>
    public static bool AllowedWhenUnclear(FixAction action) => action switch
    {
        ShowGuidance or OpenSettingsPage or OpenUrl or VerifyGameFiles or RunSystemCheck => true,
        _ => false,
    };

    /// <summary>
    /// True for actions that may run in the admin helper. Such an action is the only one in its fix, so one approval
    /// always means one change.
    /// </summary>
    public static bool MayNeedAdmin(FixAction action) => action switch
    {
        ShowGuidance or OpenSettingsPage or OpenUrl or VerifyGameFiles => false,
        _ => true,
    };

    /// <summary>The lowest risk level a fix with this action may claim.</summary>
    public static string MinimumRisk(FixAction action) => MayNeedAdmin(action) ? "moderate" : "safe";
}
