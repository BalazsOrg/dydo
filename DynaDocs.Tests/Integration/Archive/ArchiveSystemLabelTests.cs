namespace DynaDocs.Tests.Integration.Archive;

using System.Text;
using DynaDocs.Services;

/// <summary>
/// The extended attributes <c>dydo archive worktree</c> refuses a file for (dydo-commands-worktrees.md, dydo archive). Only root,
/// or a system with SELinux, can put a security.* name on a file, so the names come in here as <c>llistxattr</c> gives them; that
/// a file with a user.* name is refused is a row of <see cref="ArchiveRefusalTests"/>.
/// </summary>
public sealed class ArchiveSystemLabelTests
{
    [Theory]
    [InlineData("security.selinux\0", true)]
    [InlineData("security.selinux\0user.note\0", false)]
    [InlineData("user.note\0security.selinux\0", false)]
    [InlineData("security.capability\0", false)]
    [InlineData("user.security.selinux\0", false)]
    [Trait("Job", "edge: DYD-3949, archive worktree took SELinux's own label for the user's metadata and refused every worktree on Fedora; any other name still refuses")]
    public void OnlySelinuxsOwnLabel_IsTheSystems(string names, bool expected) =>
        Assert.Equal(expected, SafeDeleteFiles.OnlySystemLabels(Encoding.UTF8.GetBytes(names)));
}
