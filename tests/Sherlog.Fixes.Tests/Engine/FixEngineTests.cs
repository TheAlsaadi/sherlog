using Sherlog.Fixes.Actions;
using Sherlog.Fixes.Engine;
using Sherlog.Fixes.Tests.Undo;
using Sherlog.Fixes.Undo;

namespace Sherlog.Fixes.Tests.Engine;

/// <summary>What the engine promises about every change: threats T1, T7, T13, T14, T16 and T17.</summary>
public sealed class FixEngineTests : IDisposable
{
    private static readonly DisableStartupEntry Action = new("Example.exe");

    private readonly TempFolder temp = new();
    private readonly List<string> log = [];
    private readonly FakePc pc = new();
    private readonly FakeGuard guard;
    private readonly FakeHandler handler;
    private readonly UndoStore store;
    private readonly FixEngine engine;
    private Func<Description, bool> confirm = _ => true;

    public FixEngineTests()
    {
        guard = new FakeGuard();
        handler = new FakeHandler(pc, log);
        store = new UndoStore(temp.Undo, guard);
        engine = Engine();
    }

    public void Dispose() => temp.Dispose();

    [Fact]
    public void Change_is_applied_checked_and_recorded_once()
    {
        Assert.Equal(FixOutcome.Done, Apply());

        Assert.True(pc.IsOff);
        Assert.Equal(["Describe", "Describe", "Apply", "Verify"], log);
        var record = Assert.Single(store.List());
        Assert.Equal((RecordState.Verified, "test-recipe", "test-fix", Clock.Now), (record.State, record.RecipeId, record.FixId, record.Time));
        Assert.Equal(new StartupChange(StartupList.MachineRun, "Example", FakePc.On, StartupChange.Off.ToArray()), record.Change);
    }

    [Fact]
    public void Record_is_saved_before_apply()
    {
        UndoRecord? found = null;
        handler.Before = OnStep("Apply", () => found = Assert.Single(store.List()));

        Apply();

        Assert.Equal(RecordState.Started, found?.State);
        Assert.Equal(FakePc.On, Assert.IsType<StartupChange>(found?.Change).OldValue);
    }

    [Fact]
    public void Record_says_applied_before_verify()
    {
        UndoRecord? found = null;
        handler.Before = OnStep("Verify", () => found = Assert.Single(store.List()));

        Apply();

        Assert.Equal(RecordState.Applied, found?.State);
    }

    [Fact]
    public void Declined_changes_nothing_and_saves_nothing()
    {
        confirm = _ => false;

        Assert.Equal(FixOutcome.Declined, Apply());

        Assert.False(pc.IsOff);
        Assert.Equal(["Describe"], log);
        Assert.Empty(store.List());
    }

    [Fact]
    public void Person_sees_the_change_that_is_made()
    {
        Description? shown = null;
        confirm = d => { shown = d; return true; };

        Apply();

        Assert.Equal(Assert.Single(store.List()).Change, shown?.Planned);
    }

    [Fact]
    public void Nothing_to_do_does_not_ask()
    {
        handler.NothingToDo = "Example is already off.";
        confirm = _ => throw new InvalidOperationException("Must not ask.");

        Assert.Equal(FixOutcome.NothingToDo, Apply());

        Assert.Empty(store.List());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void State_changed_after_confirm_stops(bool becomesNothingToDo)
    {
        confirm = _ =>
        {
            pc.Switch = null;
            handler.NothingToDo = becomesNothingToDo ? "Example is gone." : null;
            return true;
        };

        Assert.Equal(FixOutcome.Refused, Apply());

        Assert.Null(pc.Switch);
        Assert.DoesNotContain("Apply", log);
        Assert.Empty(store.List());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Verify_failure_is_undone_and_recorded(bool throws)
    {
        handler.VerifyResult = false;
        handler.Before = OnStep("Verify", () => { if (throws) { throw new IOException("Test."); } });

        Assert.Equal(FixOutcome.FailedAndUndone, Apply());

        Assert.Equal(FakePc.On, pc.Switch);
        Assert.Equal(RecordState.Undone, Assert.Single(store.List()).State);
    }

    [Fact]
    public void Wrong_value_after_apply_is_undone()
    {
        handler.WritesInstead = [9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9];
        handler.VerifyResult = false;

        Assert.Equal(FixOutcome.FailedAndUndone, Apply());

        Assert.Equal(FakePc.On, pc.Switch);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Apply_failure_is_undone_and_recorded(bool afterTheChange)
    {
        var fail = OnStep("Apply", () => throw new UnauthorizedAccessException("Test."));
        (handler.Before, handler.After) = afterTheChange ? (handler.Before, fail) : (fail, handler.After);

        Assert.Equal(FixOutcome.FailedAndUndone, Apply());

        Assert.Equal(FakePc.On, pc.Switch);
        Assert.Equal(afterTheChange, log.Contains("Undo"));
        Assert.Equal(RecordState.Undone, Assert.Single(store.List()).State);
    }

    [Fact]
    public void Failed_undo_is_reported_and_can_be_tried_again()
    {
        handler.VerifyResult = false;
        handler.Before = OnStep("Undo", () => throw new IOException("Test."));

        Assert.Equal(FixOutcome.FailedNeedsUndo, Apply());
        var record = Assert.Single(store.List());
        Assert.Equal(RecordState.Failed, record.State);

        handler.Before = _ => { };
        Assert.Equal(FixOutcome.Done, Undo(record.Id));
        Assert.Equal(FakePc.On, pc.Switch);
    }

    [Fact]
    public void Failure_without_an_undo_is_never_called_undone()
    {
        handler.Undoable = false;
        handler.VerifyResult = false;

        Assert.Equal(FixOutcome.FailedNeedsUndo, Apply());

        Assert.DoesNotContain("Undo", log);
        Assert.Equal(RecordState.Failed, Assert.Single(store.List()).State);
    }

    [Fact]
    public void Save_failure_means_apply_never_runs()
    {
        confirm = _ => { guard.Unsafe = true; return true; };

        Assert.Equal(FixOutcome.Refused, Apply());

        Assert.DoesNotContain("Apply", log);
        Assert.False(pc.IsOff);
    }

    // The change can't be recorded as applied, so it's put back. The first record is still there if that fails too.
    [Fact]
    public void Save_failure_after_apply_is_undone()
    {
        handler.After = OnStep("Apply", () => guard.Unsafe = true);

        Assert.Equal(FixOutcome.FailedAndUndone, Apply());

        Assert.Equal(FakePc.On, pc.Switch);
        guard.Unsafe = false;
        Assert.Equal(RecordState.Started, Assert.Single(store.List()).State);
    }

    // A repair can't be put back, so a record that can't be saved must not turn a good repair into a failed one.
    [Theory]
    [InlineData(true, FixOutcome.Done)]
    [InlineData(false, FixOutcome.FailedNeedsUndo)]
    public void Save_failure_after_a_repair_reports_what_the_check_found(bool repaired, FixOutcome expected)
    {
        handler.Repair = true;
        handler.VerifyResult = repaired;
        handler.After = OnStep("Apply", () => guard.Unsafe = true);

        Assert.Equal(expected, Apply());

        Assert.Contains("Verify", log);
        Assert.Contains("Unsafe for this test", engine.Problem);
    }

    [Fact]
    public void Unsafe_folder_is_refused_and_says_why()
    {
        guard.Unsafe = true;

        Assert.Equal(FixOutcome.Refused, Apply());

        Assert.Empty(log);
        Assert.Contains("Unsafe for this test", engine.Problem);
        Assert.Equal(FixOutcome.Refused, Undo(Guid.NewGuid()));
        Assert.Contains("Unsafe for this test", engine.Problem);
    }

    [Fact]
    public void Every_refusal_and_failure_says_why()
    {
        Assert.Equal(FixOutcome.Refused, engine.Apply("test-recipe", "test-fix", new RunSystemCheck(SystemCheck.Sfc)));
        Assert.NotNull(engine.Problem);

        Assert.Equal(FixOutcome.Done, Apply());
        Assert.Null(engine.Problem); // the last problem is gone

        var id = Assert.Single(store.List()).Id;
        pc.Switch = null;
        Assert.Equal(FixOutcome.Refused, Undo(id));
        Assert.Contains("changed", engine.Problem);

        pc.Switch = FakePc.On;
        handler.Before = OnStep("Apply", () => throw new IOException("Access was blocked."));
        Assert.Equal(FixOutcome.FailedAndUndone, Apply());
        Assert.Contains("Access was blocked.", engine.Problem);
    }

    // "Losing power": from the chosen moment, every later call fails, so nothing can be tidied up or recorded.
    [Theory]
    [InlineData("Describe", 2, false)]
    [InlineData("Apply", 1, false)]
    [InlineData("Apply", 1, true)]
    [InlineData("Verify", 1, false)]
    [InlineData("Verify", 1, true)]
    public void Crash_after_each_step_leaves_an_undoable_record(string step, int occurrence, bool afterIt)
    {
        var powerIsOff = false;
        var seen = 0;
        void Check()
        {
            if (powerIsOff)
            {
                throw new IOException("The power is off.");
            }
        }

        void Cut(string name)
        {
            if (name == step && ++seen == occurrence)
            {
                powerIsOff = guard.Unsafe = true;
                Check();
            }
        }

        handler.Before = name => { Check(); if (!afterIt) { Cut(name); } };
        handler.After = name => { if (afterIt) { Cut(name); } };
        Apply();

        powerIsOff = guard.Unsafe = false;
        handler.Before = handler.After = _ => { };
        foreach (var record in store.List())
        {
            Assert.Contains(Undo(record.Id), new[] { FixOutcome.Done, FixOutcome.NothingToDo });
            Assert.Equal(RecordState.Undone, store.Read(record.Id).State);
        }

        Assert.Equal(FakePc.On, pc.Switch);
        Assert.Equal(step == "Describe" ? 0 : 1, store.List().Count);
    }

    [Fact]
    public void Undo_puts_the_earlier_state_back()
    {
        pc.Switch = null;
        Apply();
        var id = Assert.Single(store.List()).Id;

        Assert.Equal(FixOutcome.Done, Undo(id));

        Assert.Null(pc.Switch);
        Assert.Equal(RecordState.Undone, store.Read(id).State);
    }

    // Threat T1: an undo changes the PC too, so it can't skip the question.
    [Fact]
    public void Undo_asks_first()
    {
        Apply();
        var id = Assert.Single(store.List()).Id;
        Description? shown = null;
        confirm = d => { shown = d; return false; };

        Assert.Equal(FixOutcome.Declined, Undo(id));

        Assert.Equal("Turn Example back on.", shown?.Text);
        Assert.True(pc.IsOff);
        Assert.Equal(RecordState.Verified, store.Read(id).State);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Undo_stops_when_state_is_not_as_left(bool changesWhileAsking)
    {
        Apply();
        var id = Assert.Single(store.List()).Id;
        byte[] newer = [6, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        if (changesWhileAsking)
        {
            confirm = _ => { pc.Switch = newer; return true; };
        }
        else
        {
            pc.Switch = newer;
        }

        Assert.Equal(FixOutcome.Refused, Undo(id));

        Assert.Equal(newer, pc.Switch);
        Assert.Equal(RecordState.Verified, store.Read(id).State);
    }

    [Fact]
    public void Undo_when_already_back_changes_nothing_and_closes_the_record()
    {
        Apply();
        var id = Assert.Single(store.List()).Id;
        pc.Switch = FakePc.On;
        log.Clear();

        Assert.Equal(FixOutcome.NothingToDo, Undo(id));

        Assert.DoesNotContain("Undo", log);
        Assert.Equal(RecordState.Undone, store.Read(id).State);
    }

    [Fact]
    public void Undo_that_fails_says_so_and_stays_undoable()
    {
        Apply();
        var id = Assert.Single(store.List()).Id;
        handler.Before = OnStep("Undo", () => throw new IOException("Test."));

        Assert.Equal(FixOutcome.FailedNeedsUndo, Undo(id));
        handler.Before = _ => { };

        Assert.Equal(FixOutcome.Done, Undo(id));
    }

    // Windows can accept a write that something else immediately reverses. "No error" is not proof.
    [Fact]
    public void Undo_that_had_no_effect_is_not_called_done()
    {
        Apply();
        var id = Assert.Single(store.List()).Id;
        handler.After = OnStep("Undo", () => pc.Switch = StartupChange.Off.ToArray());

        Assert.Equal(FixOutcome.FailedNeedsUndo, Undo(id));

        Assert.Equal(RecordState.Verified, store.Read(id).State);
    }

    [Fact]
    public void Undo_twice_is_refused()
    {
        Apply();
        var id = Assert.Single(store.List()).Id;
        Undo(id);
        pc.Switch = StartupChange.Off.ToArray(); // the person turned it off again

        Assert.Equal(FixOutcome.Refused, Undo(id));

        Assert.True(pc.IsOff);
    }

    [Fact]
    public void Undo_is_refused_for_a_repair()
    {
        var record = new UndoRecord(1, Guid.NewGuid(), Clock.Now, "test-recipe", "test-fix", RecordState.Verified,
            new RepairChange(SystemCheck.Sfc, "Damaged", "Healthy", RestorePointResult.New));
        store.Save(record);

        Assert.Equal(FixOutcome.Refused, Undo(record.Id));

        Assert.Empty(log);
    }

    [Fact]
    public void Undo_of_an_unknown_record_is_refused() => Assert.Equal(FixOutcome.Refused, Undo(Guid.NewGuid()));

    [Fact]
    public void Action_without_a_handler_is_refused()
    {
        Assert.Equal(FixOutcome.Refused, engine.Apply("test-recipe", "test-fix", new RunSystemCheck(SystemCheck.Sfc)));

        Assert.Empty(log);
    }

    [Fact]
    public void Second_run_reports_busy()
    {
        FixOutcome? second = null;
        FixOutcome? undo = null;
        confirm = _ =>
        {
            confirm = _ => true; // without the lock the second fix would get this far
            second = Engine().Apply("test-recipe", "test-fix", Action);
            undo = Engine().Undo(Guid.NewGuid());
            return true;
        };

        Assert.Equal(FixOutcome.Done, Apply());

        Assert.Equal(FixOutcome.Busy, second);
        Assert.Equal(FixOutcome.Busy, undo);
        Assert.Equal(FixOutcome.Done, Undo(Assert.Single(store.List()).Id)); // the lock is free again
    }

    private FixEngine Engine() => new([handler], store, d => confirm(d), new FixLock(temp.Undo, guard), new Clock());

    private FixOutcome Apply() => engine.Apply("test-recipe", "test-fix", Action);

    private FixOutcome Undo(Guid id) => engine.Undo(id);

    private static Action<string> OnStep(string step, Action body) => name =>
    {
        if (name == step)
        {
            body();
        }
    };

    private sealed class Clock : TimeProvider
    {
        public static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
