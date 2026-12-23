namespace Sherlog.Fixes.Undo;

/// <summary>
/// The person's own undo folder, for their own settings. It is as private as their profile, so only links are refused.
/// The admin helper never uses it.
/// </summary>
public sealed class PersonalFolder : IFolderGuard
{
    public void EnsureSafe(string folder)
    {
        foreach (var path in new[] { Path.GetDirectoryName(folder)!, folder })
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
            RequireRealFolder(path, opened);
        }
    }

    internal static void RequireRealFolder(string path, FolderHandle folder)
    {
        var attributes = folder.Attributes;
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new UnsafeFolderException($"Sherlog won't use the folder {path}, because it is a link to somewhere else.");
        }

        if (!attributes.HasFlag(FileAttributes.Directory))
        {
            throw new UnsafeFolderException($"Sherlog won't use {path}, because it is not a folder.");
        }
    }
}
