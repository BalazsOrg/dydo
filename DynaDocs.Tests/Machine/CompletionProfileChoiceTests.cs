namespace DynaDocs.Tests.Machine;

using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class CompletionProfileChoiceTests : IDisposable
{
    private const string Usable = "<usable folder>";

    private readonly MachineIsolation _machine = new("dydo-profile-choice-");

    public CompletionProfileChoiceTests() => _machine.Setup(() =>
    {
        Environment.CurrentDirectory = _machine.Folder("project");
        _machine.Set("SHELL", "/bin/bash");
    });

    public void Dispose() => _machine.Dispose();

    [Fact]
    [Feature("dydo.completions"), EndToEndTest, Trap("a home that is not a full path sent the completion line into the working directory; init skips it")]
    [Trait("Job", "trap: DYD-3049 a home that is not a full path sent the completion line into the working directory; init skips it")]
    public void Init_WithARelativeHome_WritesNoProfileInTheProject()
    {
        if (OperatingSystem.IsWindows())
            return;
        _machine.Set("HOME", "relative-home");
        Directory.CreateDirectory("relative-home");

        var (code, stdout, stderr) = DydoCli.Run("init", "none");

        Assert.True(code == 0, $"init exited {code}, expected 0\n{stdout}{stderr}");
        Assert.Empty(Directory.GetFileSystemEntries("relative-home"));
    }

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Edge("on Windows an unset SHELL means PowerShell's profile under Documents and Git Bash its own under the home folder; a folder Windows cannot find is an empty path, and init then picks no profile and looks at no file")]
    [InlineData(null, Usable, "powershell", "PowerShell/Microsoft.PowerShell_profile.ps1")]
    [InlineData(null, "", null, null)]
    [InlineData(@"C:\Program Files\Git\usr\bin\bash", Usable, "bash", ".bashrc")]
    [InlineData(@"C:\Program Files\Git\usr\bin\bash", "", null, null)]
    [Trait("Job", "edge: DYD-2852 on Windows an unset SHELL means PowerShell's profile under Documents and Git Bash its own under the home folder; a folder Windows cannot find is an empty path, and init then picks no profile and looks at no file")]
    public void OnWindows_TheProfileIsPickedOnlyUnderAUsableFolder(string? shell, string folder, string? name, string? file)
    {
        var root = folder == Usable ? _machine.Scratch : folder;

        var picked = ShellCompletionInstaller.SelectProfile(shell, windows: true, _ => root, path =>
        {
            Assert.StartsWith(_machine.Scratch, path);
            return false;
        });

        Assert.Equal((name, file == null ? null : Path.GetFullPath(Path.Combine(root, file))), picked);
    }
}
