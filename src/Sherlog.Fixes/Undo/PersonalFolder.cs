namespace Sherlog.Fixes.Undo;

/// <summary>
/// The person's own undo folder, for their own settings. It is as private as their profile, so only links are refused.
/// The admin helper never uses it.
/// </summary>
public sealed class PersonalFolder : IFolderGuard
{
    public void EnsureSafe(string folder)
    {
        foreach (var path in FolderHandle.OuterThenInner(folder))
        {
            try
            {
                if (!Path.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                throw new UnsafeFolderException($"Sherlog can't create its folder {path}.", ex);
            }

            using var opened = FolderHandle.Open(path);
            opened.RequireRealFolder();
        }
    }
}
