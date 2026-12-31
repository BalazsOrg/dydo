namespace DynaDocs.Tests.Integration.Archive;

using System.Text;
using DynaDocs.Services;
using Dytest.TestTags;

public sealed class ArchiveSystemLabelTests
{
    [Theory]
    [Feature("dydo.archive"), EndToEndTest, Edge("archive worktree took SELinux's own label for the user's metadata and refused every worktree on Fedora; any other name still refuses")]
    [InlineData("security.selinux\0", true)]
    [InlineData("security.selinux\0user.note\0", false)]
    [InlineData("user.note\0security.selinux\0", false)]
    [InlineData("security.capability\0", false)]
    [InlineData("user.security.selinux\0", false)]
    [Trait("Job", "edge: DYD-3949, archive worktree took SELinux's own label for the user's metadata and refused every worktree on Fedora; any other name still refuses")]
    public void OnlySelinuxsOwnLabel_IsTheSystems(string names, bool expected) =>
        Assert.Equal(expected, SafeDeleteFiles.OnlySystemLabels(Encoding.UTF8.GetBytes(names)));
}
