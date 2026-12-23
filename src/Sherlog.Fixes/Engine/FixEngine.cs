using System.Diagnostics.CodeAnalysis;
using Sherlog.Fixes.Actions;
using Sherlog.Fixes.Undo;

namespace Sherlog.Fixes.Engine;

/// <summary>
/// The only way a fix changes the PC. Every change is described, approved, described again, saved, made and checked, in
/// that order, and one that goes wrong is put back.
/// </summary>
/// <param name="handlers">The kinds of change this program may make.</param>
/// <param name="store">Where records are kept.</param>
/// <param name="confirm">Shows the exact change and returns true only if the person says yes. Used for undo too.</param>
/// <param name="fixLock">Keeps a second fix out.</param>
/// <param name="clock">The time written in records.</param>
[SuppressMessage("Design", "CA1031:Do not catch general exception types",
    Justification = "Whatever a handler throws, the engine must still put the change back and report what happened.")]
public sealed class FixEngine(
    IReadOnlyList<IActionHandler> handlers, UndoStore store, Func<Description, bool> confirm, FixLock fixLock, TimeProvider clock)
{
    /// <summary>Why the last run was refused or failed, or what it couldn't record. Null if nothing went wrong.</summary>
    public string? Problem { get; private set; }

    public FixOutcome Apply(string recipeId, string fixId, FixAction action) => Locked(() =>
    {
        var handler = handlers.FirstOrDefault(h => h.Handles(action));
        if (handler is null)
        {
            return Refuse("Sherlog can't make this kind of change.");
        }

        UndoRecord record;
        try
        {
            var shown = handler.Describe(action);
            if (shown.NothingToDo is not null)
            {
                return FixOutcome.NothingToDo;
            }

            // Undo looks for a handler by the change, so a change nobody handles could never be undone.
            if (shown.Planned is not { } planned || !handler.Handles(planned))
            {
                return Refuse("Sherlog couldn't work out what this fix would change.");
            }

            if (!confirm(shown))
            {
                return FixOutcome.Declined;
            }

            // The person approved exactly this. If the PC changed while they were deciding, it is no longer that (T7).
            if (handler.Describe(action) != shown)
            {
                return Refuse("Something on the PC changed while Sherlog was asking, so the fix no longer matches what you approved.");
            }

            record = new UndoRecord(
                UndoRecord.CurrentFormat, Guid.NewGuid(), clock.GetUtcNow(), recipeId, fixId, RecordState.Started, planned);
            store.Save(record);
        }
        catch (Exception ex)
        {
            return Refuse(ex.Message); // nothing has been changed yet
        }

        try
        {
            record = record with { Change = handler.Apply(record.Change) };
            record = record with { State = RecordState.Applied };
            if (handler.CanUndo(record.Change))
            {
                store.Save(record);
            }
            else
            {
                TrySave(record); // a repair can't be put back, so only the check below says whether it worked
            }

            if (!handler.Verify(record.Change))
            {
                return PutBack(handler, record, "Sherlog checked afterwards, and the fix hadn't worked.");
            }
        }
        catch (Exception ex)
        {
            return PutBack(handler, record, ex.Message);
        }

        // The change is made, checked and already on record as applied, so failing to add "verified" doesn't matter.
        TrySave(record with { State = RecordState.Verified });
        return FixOutcome.Done;
    });

    public FixOutcome Undo(Guid id) => Locked(() =>
    {
        UndoRecord record;
        IActionHandler? handler;
        try
        {
            record = store.Read(id);
            handler = handlers.FirstOrDefault(h => h.Handles(record.Change));
            if (record.State == RecordState.Undone)
            {
                return Refuse("This fix was already undone.");
            }

            if (handler is null || !handler.CanUndo(record.Change))
            {
                return Refuse("This kind of change can't be undone.");
            }

            // The fix was cut off before it changed anything, or someone already put it back. Close the record.
            if (handler.IsAsBefore(record.Change))
            {
                store.Save(record with { State = RecordState.Undone });
                return FixOutcome.NothingToDo;
            }

            // Asked twice: a newer change must not be overwritten, even one made while the person was deciding (T14).
            const string ChangedLater = "This setting was changed after Sherlog's fix, so Sherlog left it alone.";
            if (!handler.IsAsLeft(record.Change))
            {
                return Refuse(ChangedLater);
            }

            if (!confirm(handler.DescribeUndo(record.Change)))
            {
                return FixOutcome.Declined;
            }

            if (!handler.IsAsLeft(record.Change))
            {
                return Refuse(ChangedLater);
            }
        }
        catch (Exception ex)
        {
            return Refuse(ex.Message); // nothing has been changed yet
        }

        if (!TryUndo(handler, record.Change))
        {
            return FixOutcome.FailedNeedsUndo;
        }

        // If this can't be saved, the next undo sees that the earlier state is back and closes the record then.
        TrySave(record with { State = RecordState.Undone });
        return FixOutcome.Done;
    });

    private FixOutcome Locked(Func<FixOutcome> body)
    {
        Problem = null;
        IDisposable? taken;
        try
        {
            taken = fixLock.TryTake();
        }
        catch (Exception ex)
        {
            return Refuse(ex.Message);
        }

        if (taken is null)
        {
            return FixOutcome.Busy;
        }

        using (taken)
        {
            return body();
        }
    }

    private FixOutcome Refuse(string why)
    {
        AddProblem(why);
        return FixOutcome.Refused;
    }

    // One failure can lead to another, and the first is often the real cause.
    private void AddProblem(string what) => Problem = Problem is null ? what : $"{Problem} {what}";

    // Only for a change made a moment ago, under the lock. It doesn't ask whether the PC is as Sherlog left it, because a
    // failed change usually isn't.
    private FixOutcome PutBack(IActionHandler handler, UndoRecord record, string why)
    {
        AddProblem(why);
        var undone = TryUndo(handler, record.Change);
        TrySave(record with { State = undone ? RecordState.Undone : RecordState.Failed });
        return undone ? FixOutcome.FailedAndUndone : FixOutcome.FailedNeedsUndo;
    }

    // True only if the earlier state was seen to be back, not because Undo returned without an error.
    private bool TryUndo(IActionHandler handler, Change change)
    {
        try
        {
            if (!handler.CanUndo(change))
            {
                AddProblem("This kind of change can't be undone.");
                return false;
            }

            if (!handler.IsAsBefore(change))
            {
                handler.Undo(change);
            }

            if (handler.IsAsBefore(change))
            {
                return true;
            }

            AddProblem("The earlier state did not come back.");
            return false;
        }
        catch (Exception ex)
        {
            AddProblem($"The earlier state could not be put back: {ex.Message}");
            return false;
        }
    }

    private void TrySave(UndoRecord record)
    {
        try
        {
            store.Save(record);
        }
        catch (Exception ex)
        {
            // The record from before the change is still on disk, so undo keeps working.
            AddProblem($"Sherlog couldn't update its record of this fix: {ex.Message}");
        }
    }
}
