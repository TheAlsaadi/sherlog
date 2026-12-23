using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Sherlog.Fixes.Engine;

namespace Sherlog.Fixes.Undo;

/// <summary>One fix: what it changed and how far it got. It is both the way back and the history (ADR 0019).</summary>
public sealed record UndoRecord(int Format, Guid Id, DateTimeOffset Time, string RecipeId, string FixId, RecordState State, Change Change)
{
    public const int CurrentFormat = 1;
}

public enum RecordState
{
    /// <summary>Saved before the change. If it stays here, the fix was cut off and may or may not have changed anything.</summary>
    Started,

    Applied,

    Verified,

    /// <summary>The fix went wrong and the earlier state could not be put back.</summary>
    Failed,

    /// <summary>The earlier state is back, either because the person asked or because the fix failed.</summary>
    Undone,
}

/// <summary>A record is missing, damaged, or holds something Sherlog would not have written.</summary>
public sealed class InvalidRecordException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Turns records into text and back. An admin program acts on them, so anything unexpected is refused.</summary>
internal static partial class UndoRecordJson
{
    private const int MaxIdLength = 100;
    private const int MaxResultLength = 100;
    private const int MaxNameLength = 16_383; // the longest name the registry allows

    public static byte[] Write(UndoRecord record)
    {
        Check(record);
        return JsonSerializer.SerializeToUtf8Bytes(record, UndoJsonContext.Default.UndoRecord);
    }

    public static UndoRecord Parse(ReadOnlySpan<byte> json)
    {
        UndoRecord? record;
        try
        {
            record = JsonSerializer.Deserialize(json, UndoJsonContext.Default.UndoRecord);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            throw new InvalidRecordException("The record can't be read.", ex);
        }

        Check(record ?? throw new InvalidRecordException("The record is empty."));
        return record;
    }

    private static void Check(UndoRecord record)
    {
        Require(record.Format == UndoRecord.CurrentFormat, "it has an unknown format");
        Require(IdPattern().IsMatch(record.RecipeId) && record.RecipeId.Length <= MaxIdLength, "its recipe id is not valid");
        Require(IdPattern().IsMatch(record.FixId) && record.FixId.Length <= MaxIdLength, "its fix id is not valid");
        Require(Enum.IsDefined(record.State), "its state is unknown");
        switch (record.Change)
        {
            case StartupChange c:
                Require(Enum.IsDefined(c.List), "its startup list is unknown");
                Require(IsPlainText(c.EntryName) && c.EntryName.Length <= MaxNameLength, "its entry name is not valid");
                Require(c.OldValue is null or { Length: StartupChange.SwitchLength }, "its old value has the wrong length");
                Require(c.NewValue.AsSpan().SequenceEqual(StartupChange.Off), "its new value is not one Sherlog writes");
                break;
            case RepairChange c:
                Require(Enum.IsDefined(c.Check), "its check is unknown");
                Require(Enum.IsDefined(c.RestorePoint), "its restore point result is unknown");
                Require(IsPlainText(c.Before) && c.Before.Length <= MaxResultLength, "its first result is not valid");
                Require(c.After is null || (IsPlainText(c.After) && c.After.Length <= MaxResultLength), "its second result is not valid");
                break;
            default:
                throw new InvalidRecordException("The record was refused: its kind of change is unknown.");
        }
    }

    private static void Require(bool ok, string problem)
    {
        if (!ok)
        {
            throw new InvalidRecordException($"The record was refused: {problem}.");
        }
    }

    // Registry names may hold half a character pair. JSON would replace it without a word, and undo would then look for
    // the wrong entry.
    private static bool IsPlainText(string text)
    {
        if (text.Length == 0 || text.Any(char.IsControl))
        {
            return false;
        }

        foreach (var rune in text.EnumerateRunes())
        {
            if (rune == Rune.ReplacementChar)
            {
                return false;
            }
        }

        return true;
    }

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex IdPattern();
}

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Strict,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(UndoRecord))]
internal sealed partial class UndoJsonContext : JsonSerializerContext;
