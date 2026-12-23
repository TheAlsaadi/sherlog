using Sherlog.Fixes.Undo;

namespace Sherlog.Fixes.Tests.Undo;

/// <summary>Creates the folder, and can be told to call it unsafe.</summary>
internal sealed class FakeGuard : IFolderGuard
{
    public bool Unsafe { get; set; }

    public void EnsureSafe(string folder)
    {
        if (Unsafe)
        {
            throw new UnsafeFolderException("Unsafe for this test.");
        }

        Directory.CreateDirectory(folder);
    }
}
