using Sherlog.Fixes.Undo;

namespace Sherlog.Fixes.Engine;

/// <summary>Lets one fix run at a time (threat T16). Windows releases it even if Sherlog is stopped halfway.</summary>
public sealed class FixLock(string folder, IFolderGuard guard)
{
    private const int SharingViolation = unchecked((int)0x8007_0020);

    /// <summary>The lock, to be disposed when done, or null if someone else has it.</summary>
    public IDisposable? TryTake()
    {
        guard.EnsureSafe(folder);
        try
        {
            return new FileStream(Path.Combine(folder, "lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException ex) when (ex.HResult == SharingViolation)
        {
            return null;
        }
    }
}
