using Sherlog.Fixes.Actions;
using Sherlog.Fixes.Engine;

namespace Sherlog.Fixes.Tests.Engine;

/// <summary>Stands in for the PC: one startup switch in memory. Nothing real is ever changed.</summary>
internal sealed class FakePc
{
    public static readonly byte[] On = [2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    public byte[]? Switch { get; set; } = On;

    public bool IsOff => Switch.AsSpan().SequenceEqual(StartupChange.Off);
}

/// <summary>Logs every call, and can fail or "lose power" at any of them.</summary>
internal sealed class FakeHandler(FakePc pc, List<string> log) : IActionHandler
{
    /// <summary>Runs before each call, with the call's name. Throw here to make it fail.</summary>
    public Action<string> Before { get; set; } = _ => { };

    /// <summary>Runs after each call that finished.</summary>
    public Action<string> After { get; set; } = _ => { };

    public bool VerifyResult { get; set; } = true;

    public bool Undoable { get; set; } = true;

    public string? NothingToDo { get; set; }

    /// <summary>Plan a Windows file repair, which has no undo, instead of a startup change.</summary>
    public bool Repair { get; set; }

    /// <summary>What Apply really writes. Null means it does its job.</summary>
    public byte[]? WritesInstead { get; set; }

    public bool Handles(FixAction action) => action is DisableStartupEntry;

    public bool Handles(Change change) => change is StartupChange or RepairChange;

    public Description Describe(FixAction action) => Step("Describe", () =>
        new Description(NothingToDo, NothingToDo is null ? Planned() : null, "Turn off Example.", Undoable, "a moment"));

    public Description DescribeUndo(Change applied) => Step("DescribeUndo", () =>
        new Description(null, applied, "Turn Example back on.", false, "a moment"));

    public Change Apply(Change planned) => Step("Apply", () =>
    {
        if (planned is RepairChange repair)
        {
            return repair with { After = "Healthy" };
        }

        pc.Switch = WritesInstead ?? StartupChange.Off.ToArray();
        return planned;
    });

    public bool Verify(Change applied) => Step("Verify", () => VerifyResult);

    public bool CanUndo(Change applied) => Undoable && applied is StartupChange;

    public bool IsAsLeft(Change applied) => Step("IsAsLeft", () => pc.IsOff);

    public bool IsAsBefore(Change applied) => Step("IsAsBefore", () => Same(pc.Switch, ((StartupChange)applied).OldValue));

    public void Undo(Change applied) => Step("Undo", () => pc.Switch = ((StartupChange)applied).OldValue);

    private Change Planned() => Repair
        ? new RepairChange(SystemCheck.Dism, "Damaged", null, RestorePointResult.None)
        : new StartupChange(StartupList.MachineRun, "Example", pc.Switch, StartupChange.Off.ToArray());

    private static bool Same(byte[]? a, byte[]? b) => (a is null) == (b is null) && a.AsSpan().SequenceEqual(b);

    private T Step<T>(string name, Func<T> body)
    {
        Before(name);
        log.Add(name);
        var result = body();
        After(name);
        return result;
    }
}
