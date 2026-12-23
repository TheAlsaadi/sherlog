using System.Text.Json;
using System.Text.Json.Nodes;
using Sherlog.Fixes.Actions;
using Sherlog.Fixes.Engine;
using Sherlog.Fixes.Undo;

namespace Sherlog.Fixes.Tests.Undo;

/// <summary>Records are the only way back, and an admin program acts on them: threats T11, T13, T17 and T18.</summary>
public sealed class UndoStoreTests : IDisposable
{
    private static readonly byte[] Off = [3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] On = [2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);

    private readonly TempFolder temp = new();
    private readonly FakeGuard guard = new();
    private readonly UndoStore store;

    public UndoStoreTests() => store = new UndoStore(temp.Undo, guard);

    public void Dispose() => temp.Dispose();

    [Theory]
    [InlineData("لعبة \"تجربة\"")]
    [InlineData("Ünïcode & Co")]
    [InlineData("🎮 <game> 'x' \\ /")]
    public void Record_round_trips_unicode_and_quoted_names(string name)
    {
        var record = Record() with { Change = new StartupChange(StartupList.MachineRun, name, On, Off) };

        store.Save(record);

        Assert.Equal(record, store.Read(record.Id));
    }

    [Fact]
    public void A_switch_that_did_not_exist_stays_absent()
    {
        var record = Record() with { Change = new StartupChange(StartupList.UserRun, "Example", null, Off) };

        store.Save(record);

        Assert.Null(Assert.IsType<StartupChange>(store.Read(record.Id).Change).OldValue);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("Healthy", null)]
    [InlineData("Healthy", RestorePointResult.EarlierToday)]
    public void Repair_round_trips(string? after, RestorePointResult? restorePoint)
    {
        var record = Record() with { Change = new RepairChange(SystemCheck.Sfc, "Damaged", after, restorePoint ?? RestorePointResult.None) };

        store.Save(record);

        Assert.Equal(record, store.Read(record.Id));
    }

    [Fact]
    public void Unknown_field_is_rejected()
    {
        Rejected(json => json["command"] = "calc.exe");
        Rejected(json => json["change"]!["path"] = "C:\\");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Unknown_format_is_rejected(int format) => Rejected(json => json["format"] = format);

    [Theory]
    [InlineData("format")]
    [InlineData("id")]
    [InlineData("time")]
    [InlineData("recipeId")]
    [InlineData("fixId")]
    [InlineData("state")]
    [InlineData("change")]
    public void Missing_field_is_rejected(string field) => Rejected(json => json.AsObject().Remove(field));

    [Theory]
    [InlineData("$type")]
    [InlineData("list")]
    [InlineData("entryName")]
    [InlineData("oldValue")]
    [InlineData("newValue")]
    public void Missing_change_field_is_rejected(string field) => Rejected(json => json["change"]!.AsObject().Remove(field));

    [Fact]
    public void Values_out_of_range_are_rejected()
    {
        Rejected(json => json["state"] = 99);
        Rejected(json => json["state"] = "Applied, Undone");
        Rejected(json => json["recipeId"] = "../../evil");
        Rejected(json => json["recipeId"] = null);
        Rejected(json => json["fixId"] = new string('a', 101));
        Rejected(json => json["change"] = null);
        Rejected(json => json["change"]!["$type"] = "command");
        Rejected(json => json["change"]!["list"] = 99);
        Rejected(json => json["change"]!["entryName"] = "");
        Rejected(json => json["change"]!["entryName"] = "a\0b");
        Rejected(json => json["change"]!["entryName"] = null);
        Rejected(json => json["change"]!["oldValue"] = Convert.ToBase64String([1, 2, 3]));
        Rejected(json => json["change"]!["newValue"] = Convert.ToBase64String(On));
        Rejected(json => json["change"]!["newValue"] = null);
    }

    [Fact]
    public void Field_given_twice_is_rejected()
    {
        var record = Record();
        store.Save(record);
        File.WriteAllText(FileOf(record.Id), File.ReadAllText(FileOf(record.Id)).Replace("{\"format\":1,", "{\"format\":1,\"format\":1,"));

        Assert.Throws<InvalidRecordException>(() => store.Read(record.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{")]
    public void Text_that_is_not_a_record_is_rejected(string text)
    {
        var id = Guid.NewGuid();
        Directory.CreateDirectory(temp.Undo);
        File.WriteAllText(FileOf(id), text);

        Assert.Throws<InvalidRecordException>(() => store.Read(id));
    }

    [Fact]
    public void File_name_must_match_record_id()
    {
        var record = Record();
        store.Save(record);
        var other = Guid.NewGuid();
        File.Copy(FileOf(record.Id), FileOf(other));

        Assert.Throws<InvalidRecordException>(() => store.Read(other));
    }

    [Fact]
    public void Record_over_64_KB_is_rejected()
    {
        var record = Record();
        store.Save(record);
        File.AppendAllText(FileOf(record.Id), new string(' ', 64 * 1024));

        Assert.Throws<InvalidRecordException>(() => store.Read(record.Id));
    }

    [Fact]
    public void Missing_record_is_rejected() => Assert.Throws<InvalidRecordException>(() => store.Read(Guid.NewGuid()));

    // A record that can't be read back is worse than none: the change would go ahead with no way to undo it.
    [Fact]
    public void Save_refuses_what_read_would_reject()
    {
        Assert.Throws<InvalidRecordException>(() => store.Save(Record() with { RecipeId = "Not An Id" }));
        Assert.Throws<InvalidRecordException>(() => store.Save(Record() with { Format = 2 }));
        Assert.Throws<InvalidRecordException>(() => store.Save(WithName(new string('x', 20_000))));

        // Windows allows half a character pair in a registry name, but JSON would silently replace it.
        Assert.Throws<InvalidRecordException>(() => store.Save(WithName("bad\ud800name")));

        Assert.Empty(store.List());
    }

    [Fact]
    public void Save_leaves_old_record_when_interrupted_before_rename()
    {
        var record = Record();
        store.Save(record);

        // Holding the file open stops the rename, after the new text is already in the temporary file.
        using (File.Open(FileOf(record.Id), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<Exception>(() => store.Save(record with { State = RecordState.Applied }));
        }

        Assert.Equal(RecordState.Started, store.Read(record.Id).State);
        Assert.Equal(RecordState.Started, Assert.Single(store.List()).State);
    }

    // Antivirus programs open new files for a moment. That must not make a good fix look like a failed one.
    [Fact]
    public async Task Save_waits_for_a_file_that_is_briefly_in_use()
    {
        var record = Record();
        store.Save(record);
        var scanner = File.Open(FileOf(record.Id), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var release = Task.Run(async () =>
        {
            await Task.Delay(200);
            await scanner.DisposeAsync();
        });

        store.Save(record with { State = RecordState.Applied });
        await release;

        Assert.Equal(RecordState.Applied, store.Read(record.Id).State);
    }

    [Fact]
    public void Leftover_temporary_file_is_ignored()
    {
        var record = Record();
        store.Save(record);
        File.WriteAllText(FileOf(record.Id) + ".tmp", "half a rec");

        Assert.Single(store.List());
        Assert.Equal(0, store.UnreadableCount);
        store.Save(record with { State = RecordState.Applied });
        Assert.Equal(RecordState.Applied, store.Read(record.Id).State);
    }

    [Fact]
    public void One_bad_file_does_not_hide_the_others()
    {
        var older = Record() with { Time = Now.AddDays(-1) };
        var newer = Record();
        store.Save(older);
        store.Save(newer);
        File.WriteAllText(FileOf(Guid.NewGuid()), "not json");
        File.WriteAllText(Path.Combine(temp.Undo, "notes.json"), "{}");

        Assert.Equal([newer.Id, older.Id], store.List().Select(r => r.Id));
        Assert.Equal(2, store.UnreadableCount);
        store.List();
        Assert.Equal(2, store.UnreadableCount);
    }

    // The app reads the PC-wide store with normal rights. If reading created the folder, it would belong to the wrong owner.
    [Fact]
    public void Reading_never_creates_the_folder()
    {
        Assert.Empty(store.List());
        Assert.Throws<InvalidRecordException>(() => store.Read(Guid.NewGuid()));

        Assert.False(Directory.Exists(temp.Undo));
    }

    [Fact]
    public void Unsafe_folder_is_never_used()
    {
        var record = Record();
        store.Save(record);
        guard.Unsafe = true;

        Assert.Throws<UnsafeFolderException>(() => store.Save(Record()));
        Assert.Throws<UnsafeFolderException>(() => store.Read(record.Id));
        Assert.Throws<UnsafeFolderException>(() => store.List());
        Assert.Single(Directory.GetFiles(temp.Undo));
    }

    // Threat T18: every user of the PC can read these files, and a command line can hold a user name.
    [Fact]
    public void Record_holds_no_command_line()
    {
        var record = Record();
        store.Save(record);

        var json = JsonNode.Parse(File.ReadAllText(FileOf(record.Id)))!.AsObject();

        Assert.Equal(["format", "id", "time", "recipeId", "fixId", "state", "change"], json.Select(p => p.Key));
        Assert.Equal(["$type", "list", "entryName", "oldValue", "newValue"], json["change"]!.AsObject().Select(p => p.Key));
    }

    private static UndoRecord Record() => new(
        1, Guid.NewGuid(), Now, "test-recipe", "test-fix", RecordState.Started, new StartupChange(StartupList.MachineRun, "Example", On, Off));

    private static UndoRecord WithName(string name) =>
        Record() with { Change = new StartupChange(StartupList.MachineRun, name, On, Off) };

    private string FileOf(Guid id) => Path.Combine(temp.Undo, $"{id:D}.json");

    private void Rejected(Action<JsonNode> edit)
    {
        var record = Record();
        store.Save(record);
        var json = JsonNode.Parse(File.ReadAllText(FileOf(record.Id)))!;
        edit(json);
        File.WriteAllText(FileOf(record.Id), json.ToJsonString(new JsonSerializerOptions()));

        Assert.Throws<InvalidRecordException>(() => store.Read(record.Id));
    }
}
