using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using Microsoft.Win32.SafeHandles;

namespace Sherlog.Fixes.Undo;

/// <summary>
/// An open folder, or the link itself if the path is one. Every question goes to the same open object, so nobody can swap
/// the folder between two checks.
/// </summary>
internal sealed partial class FolderHandle : IDisposable
{
    private const uint ReadControl = 0x0002_0000;
    private const uint ReadAttributes = 0x80;
    private const uint ShareAll = 0x7;
    private const uint OpenExisting = 3;
    private const uint OpenFolders = 0x0200_0000; // FILE_FLAG_BACKUP_SEMANTICS
    private const uint DoNotFollowLinks = 0x0020_0000; // FILE_FLAG_OPEN_REPARSE_POINT
    private const uint OwnerAndAccessList = 0x1 | 0x4;
    private const int ErrorInsufficientBuffer = 122;

    private readonly string path;
    private readonly SafeFileHandle handle;

    private FolderHandle(string path, SafeFileHandle handle) => (this.path, this.handle) = (path, handle);

    /// <summary>The <c>Sherlog</c> folder, then the <c>undo</c> folder in it: the order they have to be checked in.</summary>
    public static IReadOnlyList<string> OuterThenInner(string folder)
    {
        var inner = Path.TrimEndingDirectorySeparator(folder);
        return Path.IsPathFullyQualified(inner) && Path.GetDirectoryName(inner) is { } outer
            ? [outer, inner]
            : throw new UnsafeFolderException($"Sherlog needs the complete path of its undo folder, not '{folder}'.");
    }

    public static FolderHandle Open(string folder)
    {
        var handle = CreateFile(folder, ReadControl | ReadAttributes, ShareAll, 0, OpenExisting, OpenFolders | DoNotFollowLinks, 0);
        if (handle.IsInvalid)
        {
            var error = new Win32Exception(Marshal.GetLastPInvokeError());
            handle.Dispose();
            throw new UnsafeFolderException($"Sherlog can't check the folder {folder}: {error.Message}", error);
        }

        return new FolderHandle(folder, handle);
    }

    /// <exception cref="UnsafeFolderException">It's a link or a file.</exception>
    public void RequireRealFolder()
    {
        var attributes = File.GetAttributes(handle);
        if (attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new UnsafeFolderException($"Sherlog won't use the folder {path}, because it is a link to somewhere else.");
        }

        if (!attributes.HasFlag(FileAttributes.Directory))
        {
            throw new UnsafeFolderException($"Sherlog won't use {path}, because it is not a folder.");
        }
    }

    public RawSecurityDescriptor Security()
    {
        if (GetKernelObjectSecurity(handle, OwnerAndAccessList, null, 0, out var size)
            || Marshal.GetLastPInvokeError() != ErrorInsufficientBuffer)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        var bytes = new byte[size];
        return GetKernelObjectSecurity(handle, OwnerAndAccessList, bytes, size, out _)
            ? new RawSecurityDescriptor(bytes, 0)
            : throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    public void Dispose() => handle.Dispose();

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial SafeFileHandle CreateFile(
        string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetKernelObjectSecurity(
        SafeFileHandle handle, uint information, [Out] byte[]? descriptor, uint length, out uint needed);
}
