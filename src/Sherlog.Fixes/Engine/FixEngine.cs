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
    public FixOutcome Apply(string recipeId, string fixId, FixAction action) => Locked(() =>
    {
        var handler = handlers.FirstOrDefault(h => h.Handles(action));
        if (handler is null)
        {
            return FixOutcome.Refused;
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
                return FixOutcome.Refused;
            }

            if (!confirm(shown))
            {
                return FixOutcome.Declined;
            }

            // The person approved exactly this. If the PC changed while they were deciding, it is no longer that (T7).
            if (handler.Describe(action) != shown)
            {
                return FixOutcome.Refused;
            }

            record = new UndoRecord(
                UndoRecord.CurrentFormat, Guid.NewGuid(), clock.GetUtcNow(), recipeId, fixId, RecordState.Started, planned);
            store.Save(record);
        }
        catch (Exception)
        {
            return FixOutcome.Refused; // nothing has been changed yet
        }

        try
        {
            record = record with { Change = handler.Apply(record.Change) };
            record = record with { State = RecordState.Applied };
            store.Save(record);
            if (!handler.Verify(record.Change))
            {
                return PutBack(handler, record);
            }
        }
        catch (Exception)
        {
            return PutBack(handler, record);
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
            if (record.State == RecordState.Undone || handler is null || !handler.CanUndo(record.Change))
            {
                return FixOutcome.Refused;
            }

            // The fix was cut off before it changed anything, or someone already put it back. Close the record.
            if (handler.IsAsBefore(record.Change))
            {
                store.Save(record with { State = RecordState.Undone });
                return FixOutcome.NothingToDo;
            }

            // Asked twice: a newer change must not be overwritten, even one made while the person was deciding (T14).
            if (!handler.IsAsLeft(record.Change))
            {
                return FixOutcome.Refused;
            }

            if (!confirm(handler.DescribeUndo(record.Change)))
            {
                return FixOutcome.Declined;
            }

            if (!handler.IsAsLeft(record.Change))
            {
                return FixOutcome.Refused;
            }
        }
        catch (Exception)
        {
            return FixOutcome.Refused; // nothing has been changed yet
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
        IDisposable? taken;
        try
        {
            taken = fixLock.TryTake();
        }
        catch (Exception)
        {
            return FixOutcome.Refused;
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

    // Only for a change made a moment ago, under the lock. It doesn't ask whether the PC is as Sherlog left it, because a
    // failed change usually isn't.
    private FixOutcome PutBack(IActionHandler handler, UndoRecord record)
    {
        var undone = TryUndo(handler, record.Change);
        TrySave(record with { State = undone ? RecordState.Undone : RecordState.Failed });
        return undone ? FixOutcome.FailedAndUndone : FixOutcome.FailedNeedsUndo;
    }

    // True only if the earlier state was seen to be back, not because Undo returned without an error.
    private static bool TryUndo(IActionHandler handler, Change change)
    {
        try
        {
            if (!handler.CanUndo(change))
            {
                return false;
            }

            if (!handler.IsAsBefore(change))
            {
                handler.Undo(change);
            }

            return handler.IsAsBefore(change);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private void TrySave(UndoRecord record)
    {
        try
        {
            store.Save(record);
        }
        catch (Exception)
        {
            // The record from before the change is still on disk, so undo keeps working.
        }
    }
}
