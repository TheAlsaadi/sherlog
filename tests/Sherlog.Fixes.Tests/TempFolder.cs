namespace Sherlog.Fixes.Tests;

/// <summary>A folder under the temp folder that is deleted afterwards. No test writes anywhere else.</summary>
internal sealed class TempFolder : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("sherlog-fixes-");

    public string Root => root.FullName;

    /// <summary>Same shape as the real one: a <c>Sherlog</c> folder with <c>undo</c> in it. Not created yet.</summary>
    public string Undo => Path.Combine(Root, "Sherlog", "undo");

    public void Dispose()
    {
        // Links go first and on their own, so deleting the folder never reaches what they point to.
        foreach (var link in new[] { Undo, Path.GetDirectoryName(Undo)! }.Where(IsLink))
        {
            Directory.Delete(link);
        }

        root.Delete(recursive: true);
    }

    private static bool IsLink(string path) => Directory.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
}
