using System.ComponentModel;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Sherlog.Fixes.Undo;

/// <summary>
/// The PC-wide undo folder: only SYSTEM and administrators can write, everyone can read. Any user can create folders in
/// <c>C:\ProgramData</c>, so one that is already there may be planted (threat T12). It is checked, never repaired.
/// </summary>
public sealed class ProtectedFolder : IFolderGuard
{
    private const int ReadOnly = unchecked((int)(0x8000_0000 | 0x2000_0000)) | (int)(FileSystemRights.ReadAndExecute | FileSystemRights.Synchronize);

    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier Users = new(WellKnownSidType.BuiltinUsersSid, null);

    /// <summary>Checks <paramref name="folder"/> and the <c>Sherlog</c> folder it is in, creating either if missing.</summary>
    public void EnsureSafe(string folder)
    {
        // The outer folder first: once it is safe, nobody else can swap what's inside it.
        foreach (var path in new[] { Path.GetDirectoryName(folder)!, folder })
        {
            if (!Path.Exists(path))
            {
                Create(path);
            }

            Check(path);
        }
    }

    internal static DirectorySecurity ExpectedSecurity()
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.SetOwner(Administrators);
        foreach (var (who, rights) in new[]
        {
            (LocalSystem, FileSystemRights.FullControl),
            (Administrators, FileSystemRights.FullControl),
            (Users, FileSystemRights.ReadAndExecute),
        })
        {
            security.AddAccessRule(new FileSystemAccessRule(
                who, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }

        return security;
    }

    /// <summary>What makes this folder unsafe, or null. Anything not recognised counts as unsafe.</summary>
    internal static string? FindProblem(RawSecurityDescriptor security)
    {
        if (!IsTrusted(security.Owner))
        {
            return "its owner is not Windows or an administrator";
        }

        const string Writable = "someone other than an administrator can change it";
        if (security.DiscretionaryAcl is not { } list)
        {
            return Writable;
        }

        foreach (var entry in list)
        {
            var harmless = entry is QualifiedAce ace
                && (ace.AceQualifier == AceQualifier.AccessDenied || IsTrusted(ace.SecurityIdentifier) || (ace.AccessMask & ~ReadOnly) == 0);
            if (!harmless)
            {
                return Writable;
            }
        }

        return null;
    }

    private static bool IsTrusted(SecurityIdentifier? who) => who is not null && (who == LocalSystem || who == Administrators);

    // The access list is part of the call that creates the folder, so there is no moment when it is open to others. Without
    // admin rights Windows refuses to make Administrators the owner, and nothing is created.
    private static void Create(string path)
    {
        try
        {
            new DirectoryInfo(path).Create(ExpectedSecurity());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            throw new UnsafeFolderException($"Sherlog can't create its protected folder {path}. This needs admin rights.", ex);
        }
    }

    private static void Check(string path)
    {
        using var folder = FolderHandle.Open(path);
        PersonalFolder.RequireRealFolder(path, folder);
        try
        {
            if (FindProblem(folder.Security()) is { } problem)
            {
                throw new UnsafeFolderException($"Sherlog won't use the folder {path}, because {problem}.");
            }
        }
        catch (Win32Exception ex)
        {
            throw new UnsafeFolderException($"Sherlog can't check who may change the folder {path}.", ex);
        }
    }
}
