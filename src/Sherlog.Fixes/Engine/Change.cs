using System.Text.Json.Serialization;
using Sherlog.Fixes.Actions;

namespace Sherlog.Fixes.Engine;

/// <summary>
/// What one fix changes, with everything needed to put it back. It is data about a known kind of change, never a path or
/// a command to follow (ADR 0019).
/// </summary>
[JsonDerivedType(typeof(StartupChange), "startup")]
[JsonDerivedType(typeof(RepairChange), "repair")]
public abstract record Change;

/// <summary>One startup entry's on/off switch. <paramref name="OldValue"/> is null if the entry had no switch yet.</summary>
public sealed record StartupChange(StartupList List, string EntryName, byte[]? OldValue, byte[] NewValue) : Change
{
    /// <summary>How long Windows' own switch values are.</summary>
    public const int SwitchLength = 12;

    /// <summary>The only value Sherlog writes when it turns an entry off.</summary>
    public static ReadOnlySpan<byte> Off => [3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];

    // Records compare arrays by reference. The engine compares changes to see whether the PC is still as described.
    public bool Equals(StartupChange? other) =>
        other is not null
        && List == other.List
        && string.Equals(EntryName, other.EntryName, StringComparison.Ordinal)
        && (OldValue is null) == (other.OldValue is null)
        && OldValue.AsSpan().SequenceEqual(other.OldValue)
        && NewValue.AsSpan().SequenceEqual(other.NewValue);

    public override int GetHashCode() => HashCode.Combine(List, EntryName);
}

/// <summary>
/// A repair by one of Windows' own checks. <paramref name="Before"/> and <paramref name="After"/> are short result names
/// such as <c>Damaged</c>. It has no undo.
/// </summary>
public sealed record RepairChange(SystemCheck Check, string Before, string? After, RestorePointResult RestorePoint) : Change;

/// <summary>The lists of apps that start with Windows: for this person, or for everyone who uses the PC.</summary>
public enum StartupList
{
    UserRun,
    UserFolder,
    MachineRun,
    MachineRun32,
    MachineFolder,
}

public enum RestorePointResult
{
    None,
    New,
    EarlierToday,
}
