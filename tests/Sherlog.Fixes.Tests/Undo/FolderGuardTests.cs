using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;
using Sherlog.Fixes.Undo;

namespace Sherlog.Fixes.Tests.Undo;

/// <summary>Threat T12: a planted undo folder is refused, never repaired. Everything here happens in a temp folder.</summary>
public sealed class FolderGuardTests : IDisposable
{
    private const string Good = "O:BAD:P(A;OICI;0x1200a9;;;OW)(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)";

    private readonly TempFolder temp = new();

    public void Dispose() => temp.Dispose();

    [Fact]
    public void Expected_access_list_matches()
    {
        var sddl = ProtectedFolder.ExpectedSecurity().GetSecurityDescriptorSddlForm(AccessControlSections.Owner | AccessControlSections.Access);

        Assert.Equal(Good, sddl);
        Assert.Null(ProtectedFolder.FindProblem(new RawSecurityDescriptor(sddl)));
    }

    [Theory]
    [InlineData("O:SYD:P(A;OICI;RC;;;OW)(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)")]
    [InlineData("O:BAD:(A;OICI;RC;;;OW)(A;OICIID;FA;;;SY)(D;OICI;FA;;;BU)(A;OICI;GRGX;;;WD)")]
    public void Other_safe_access_lists_are_accepted(string sddl) =>
        Assert.Null(ProtectedFolder.FindProblem(new RawSecurityDescriptor(sddl)));

    [Theory]
    [InlineData("O:S-1-5-21-1-2-3-1001D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)")]
    [InlineData("O:BUD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)")]
    [InlineData("D:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)")]
    public void Refuses_folder_owned_by_a_normal_user(string sddl) =>
        Assert.Contains("owner", ProtectedFolder.FindProblem(new RawSecurityDescriptor(sddl)));

    [Theory]
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;OICI;FA;;;WD)")]
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;0x2;;;BU)")] // create files
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;0x4;;;BU)")] // create folders
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;0x40;;;BU)")] // delete what's inside
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;SD;;;BU)")] // delete the folder
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;WD;;;BU)")] // change the access list
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;WO;;;BU)")] // take ownership
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;GW;;;AU)")]
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;;GA;;;S-1-5-21-1-2-3-1001)")]
    [InlineData("O:BAD:P(A;OICI;FA;;;BA)(A;OICIIO;FA;;;CO)")] // only for new files inside
    [InlineData("O:BA")] // no access list at all means everyone may do anything
    public void Refuses_write_access_for_anyone_else(string sddl) =>
        Assert.Contains("change", ProtectedFolder.FindProblem(new RawSecurityDescriptor(sddl)));

    // Windows lets a file's owner change its access list unless a rule for "owner rights" says otherwise. Depending on a
    // Windows policy, the owner of what the helper writes can be the person, and so any program they run.
    [Theory]
    [InlineData("O:BAD:P(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)(A;OICI;0x1200a9;;;BU)")]
    [InlineData("O:BAD:P(A;;RC;;;OW)(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)")] // doesn't reach the files inside
    [InlineData("O:BAD:P(A;CI;RC;;;OW)(A;OICI;FA;;;SY)(A;OICI;FA;;;BA)")]
    public void Refuses_a_folder_whose_files_their_owner_could_unlock(string sddl) =>
        Assert.Contains("made", ProtectedFolder.FindProblem(new RawSecurityDescriptor(sddl)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Trailing_separator_does_not_skip_the_outer_folder(bool personal)
    {
        IFolderGuard guard = personal ? new PersonalFolder() : new ProtectedFolder();
        var elsewhere = Directory.CreateDirectory(Path.Combine(temp.Root, "elsewhere", "undo")).Parent!.FullName;
        Junction(Path.Combine(temp.Root, "Sherlog"), elsewhere);

        Assert.Contains("link", Assert.Throws<UnsafeFolderException>(() => guard.EnsureSafe(temp.Undo + "\\")).Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Sherlog\\undo")]
    [InlineData("\\Sherlog\\undo")]
    [InlineData("C:\\")]
    public void Path_that_is_not_complete_is_refused(string path) =>
        // Only the path is checked here. A guard given one of these could create folders outside the temp folder.
        Assert.Throws<UnsafeFolderException>(() => FolderHandle.OuterThenInner(path));

    [Fact]
    public void Refuses_an_ordinary_folder_and_leaves_it_alone()
    {
        Directory.CreateDirectory(temp.Undo);
        var before = Sddl(temp.Undo);

        Assert.Throws<UnsafeFolderException>(() => new ProtectedFolder().EnsureSafe(temp.Undo));

        Assert.Equal(before, Sddl(temp.Undo));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Refuses_a_junction(bool personal)
    {
        IFolderGuard guard = personal ? new PersonalFolder() : new ProtectedFolder();
        var elsewhere = Directory.CreateDirectory(Path.Combine(temp.Root, "elsewhere", "undo")).Parent!.FullName;
        Junction(Path.Combine(temp.Root, "Sherlog"), elsewhere);

        Assert.Contains("link", Assert.Throws<UnsafeFolderException>(() => guard.EnsureSafe(temp.Undo)).Message);
    }

    [Fact]
    public void Personal_folder_refuses_a_junction_one_level_down()
    {
        var elsewhere = Directory.CreateDirectory(Path.Combine(temp.Root, "elsewhere")).FullName;
        Directory.CreateDirectory(Path.Combine(temp.Root, "Sherlog"));
        Junction(temp.Undo, elsewhere);

        Assert.Contains("link", Assert.Throws<UnsafeFolderException>(() => new PersonalFolder().EnsureSafe(temp.Undo)).Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Refuses_a_file_in_place_of_the_folder(bool personal)
    {
        IFolderGuard guard = personal ? new PersonalFolder() : new ProtectedFolder();
        File.WriteAllText(Path.Combine(temp.Root, "Sherlog"), "planted");

        Assert.Throws<UnsafeFolderException>(() => guard.EnsureSafe(temp.Undo));
    }

    // Without admin rights nothing may be left behind: a folder with the wrong owner would block every later fix.
    // GitHub's runners have admin rights, so the same test proves the real folder there, still inside the temp folder.
    [Fact]
    public void New_folder_is_protected_or_not_created_at_all()
    {
        using var me = WindowsIdentity.GetCurrent();
        var guard = new ProtectedFolder();
        if (!new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator))
        {
            Assert.Throws<UnsafeFolderException>(() => guard.EnsureSafe(temp.Undo));
            Assert.Empty(Directory.GetFileSystemEntries(temp.Root));
            return;
        }

        guard.EnsureSafe(temp.Undo);
        guard.EnsureSafe(temp.Undo);

        Assert.Equal(Good, Sddl(temp.Undo));
        Assert.Equal(Good, Sddl(Path.GetDirectoryName(temp.Undo)!));
    }

    [Fact]
    public void Personal_folder_is_created_and_accepted_again()
    {
        var guard = new PersonalFolder();

        guard.EnsureSafe(temp.Undo);
        guard.EnsureSafe(temp.Undo);

        Assert.True(Directory.Exists(temp.Undo));
    }

    private static string Sddl(string folder) => new DirectoryInfo(folder)
        .GetAccessControl(AccessControlSections.Owner | AccessControlSections.Access)
        .GetSecurityDescriptorSddlForm(AccessControlSections.Owner | AccessControlSections.Access);

    // A junction, unlike a symbolic link, can be made without admin rights. That's why malware would use one.
    private static void Junction(string link, string target)
    {
        using var mklink = Process.Start(new ProcessStartInfo("cmd.exe", ["/c", "mklink", "/J", link, target]) { CreateNoWindow = true, RedirectStandardOutput = true })!;
        mklink.StandardOutput.ReadToEnd();
        mklink.WaitForExit();
        Assert.Equal(0, mklink.ExitCode);
    }
}
