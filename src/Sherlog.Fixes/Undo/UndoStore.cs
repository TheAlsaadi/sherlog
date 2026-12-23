namespace Sherlog.Fixes.Undo;

/// <summary>One JSON file per fix in one folder, checked before each use (ADR 0019).</summary>
public sealed class UndoStore(string folder, IFolderGuard guard)
{
    private const int MaxBytes = 64 * 1024;
    private const int Attempts = 20;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(50);

    /// <summary>How many files the last <see cref="List"/> had to skip.</summary>
    public int UnreadableCount { get; private set; }

    /// <summary>When this returns, the record is on the disk and not just in memory. The old one stays until then.</summary>
    /// <exception cref="InvalidRecordException">The record could not be read back, so it was not saved.</exception>
    public void Save(UndoRecord record)
    {
        var json = UndoRecordJson.Write(record);
        if (json.Length > MaxBytes)
        {
            throw new InvalidRecordException("The record is too large.");
        }

        guard.EnsureSafe(folder);
        var file = FileOf(record.Id);
        var temporary = file + ".tmp";
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(json);
            stream.Flush(flushToDisk: true);
        }

        WhenFree(() => File.Move(temporary, file, overwrite: true));

        // The rename has to reach the disk too, or a power cut could still lose the record.
        WhenFree(() =>
        {
            using var renamed = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
            renamed.Flush(flushToDisk: true);
        });
    }

    /// <exception cref="InvalidRecordException">There is no such record, or it can't be trusted.</exception>
    public UndoRecord Read(Guid id)
    {
        CheckFolder();
        return ReadFile(id);
    }

    /// <summary>Newest first. Files that can't be read are skipped and counted in <see cref="UnreadableCount"/>.</summary>
    public IReadOnlyList<UndoRecord> List()
    {
        UnreadableCount = 0;
        if (!CheckFolder())
        {
            return [];
        }

        var records = new List<UndoRecord>();
        foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
        {
            try
            {
                records.Add(Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "D", out var id)
                    ? ReadFile(id)
                    : throw new InvalidRecordException("The file name is not a record id."));
            }
            catch (InvalidRecordException)
            {
                UnreadableCount++;
            }
        }

        return records.OrderByDescending(r => r.Time).ThenBy(r => r.Id).ToList();
    }

    // Antivirus programs, and Sherlog's own history, open files for a moment, and Windows then refuses to replace them.
    private static void WhenFree(Action body)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                body();
                return;
            }
            catch (Exception ex) when (attempt < Attempts && (ex is IOException or UnauthorizedAccessException))
            {
                Thread.Sleep(Pause);
            }
        }
    }

    // Reading never creates the folder. The app looks at the PC-wide store with normal rights, and a folder it made would
    // belong to the wrong owner.
    private bool CheckFolder()
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }

        guard.EnsureSafe(folder);
        return true;
    }

    private UndoRecord ReadFile(Guid id)
    {
        var record = UndoRecordJson.Parse(ReadBytes(FileOf(id)));
        return record.Id == id ? record : throw new InvalidRecordException("The record belongs to a different file.");
    }

    private static byte[] ReadBytes(string file)
    {
        try
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (stream.Length > MaxBytes)
            {
                throw new InvalidRecordException("The record is too large.");
            }

            var bytes = new byte[stream.Length];
            stream.ReadExactly(bytes);
            return bytes;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidRecordException("The record can't be opened.", ex);
        }
    }

    private string FileOf(Guid id) => Path.Combine(folder, $"{id:D}.json");
}
