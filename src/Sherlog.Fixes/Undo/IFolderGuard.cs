namespace Sherlog.Fixes.Undo;

/// <summary>Creates the undo folder if it's missing and checks, every time, that it can be trusted.</summary>
public interface IFolderGuard
{
    /// <exception cref="UnsafeFolderException">The folder can't be trusted or created. Nothing was repaired.</exception>
    void EnsureSafe(string folder);
}

public sealed class UnsafeFolderException(string message, Exception? inner = null) : Exception(message, inner);
