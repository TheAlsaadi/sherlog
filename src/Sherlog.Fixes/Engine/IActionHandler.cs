using Sherlog.Fixes.Actions;

namespace Sherlog.Fixes.Engine;

/// <summary>Knows how to do one kind of change. The engine decides when; a handler never saves records or asks.</summary>
public interface IActionHandler
{
    bool Handles(FixAction action);

    bool Handles(Change change);

    /// <summary>Works out what the action would change. Reads only, and gives the same answer while the PC stays the same.</summary>
    Description Describe(FixAction action);

    /// <summary>Says what undoing would change, for the person to approve. Reads only.</summary>
    Description DescribeUndo(Change applied);

    /// <summary>Makes the planned change and returns it with any results filled in.</summary>
    Change Apply(Change planned);

    bool Verify(Change applied);

    /// <summary>False for a kind of change that has no exact way back.</summary>
    bool CanUndo(Change applied);

    /// <summary>Is the PC still as Sherlog left it? If not, someone changed it later and undo must leave it alone.</summary>
    bool IsAsLeft(Change applied);

    /// <summary>
    /// Is the PC as it was before the change? True after a fix that was cut off before it changed anything, and after an
    /// undo that worked.
    /// </summary>
    bool IsAsBefore(Change applied);

    void Undo(Change applied);
}

/// <summary>What the person is asked to approve.</summary>
/// <param name="NothingToDo">Why there is nothing to change, or null.</param>
/// <param name="Planned">The exact change, or null if there is nothing to do.</param>
/// <param name="Text">The change in plain words.</param>
/// <param name="CanBeUndone">False if there is no exact way back, which the person must be told first.</param>
/// <param name="Duration">About how long it takes, in plain words.</param>
public sealed record Description(string? NothingToDo, Change? Planned, string Text, bool CanBeUndone, string Duration);

public enum FixOutcome
{
    Done,

    NothingToDo,

    /// <summary>The person said no. Nothing changed.</summary>
    Declined,

    /// <summary>Sherlog stopped before changing anything.</summary>
    Refused,

    /// <summary>The fix went wrong and the earlier state is back.</summary>
    FailedAndUndone,

    /// <summary>It went wrong and the earlier state is not back. The record says what was changed; a repair has no undo.</summary>
    FailedNeedsUndo,

    /// <summary>Another fix is running, or another program is holding the lock file. Nothing changed.</summary>
    Busy,
}
