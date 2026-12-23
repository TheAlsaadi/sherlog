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

    private readonly SafeFileHandle handle;

    private FolderHandle(SafeFileHandle handle) => this.handle = handle;

    public static FolderHandle Open(string folder)
    {
        var handle = CreateFile(folder, ReadControl | ReadAttributes, ShareAll, 0, OpenExisting, OpenFolders | DoNotFollowLinks, 0);
        if (handle.IsInvalid)
        {
            var error = new Win32Exception(Marshal.GetLastPInvokeError());
            handle.Dispose();
            throw new UnsafeFolderException($"Sherlog can't check the folder {folder}: {error.Message}", error);
        }

        return new FolderHandle(handle);
    }

    public FileAttributes Attributes => File.GetAttributes(handle);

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
