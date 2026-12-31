namespace DynaDocs.Tests.Machine;

using System.Text;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class CompletionProfileTests : IDisposable
{
    private const string Marker = "# dydo shell completions";
    private const string Legacy = "dydo completions powershell | Invoke-Expression";
    private const string PowerShellLine = "dydo completions powershell | Out-String | Invoke-Expression";

    private readonly MachineIsolation _machine = new("dydo-profile-");

    public CompletionProfileTests() => _machine.Setup(() => Environment.CurrentDirectory = _machine.Folder("project"));

    public void Dispose() => _machine.Dispose();

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Contract("dydo-commands-core.md dydo init, init and --join append a dydo completions line to the shell profile they detect, after the profile's own bytes, once")]
    [InlineData("init", "/bin/bash", ".bashrc", "# my bashrc\n", "eval \"$(dydo completions bash)\"")]
    [InlineData("--join", "/usr/local/bin/bash", ".bashrc", null, "eval \"$(dydo completions bash)\"")]
    [InlineData("--join", "/usr/bin/zsh", ".zshrc", "# my zshrc ű\n", "eval \"$(dydo completions zsh)\"")]
    [InlineData("init", "/bin/zsh", ".zshrc", null, "eval \"$(dydo completions zsh)\"")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init, init and --join append a dydo completions line to the shell profile they detect, after the profile's own bytes, once")]
    public void InitAndJoin_AppendTheCompletionLineToTheDetectedProfile_Once(string by, string shell, string profile, string? existing, string line)
    {
        // QUIRK(Windows): the profile lies in a known folder that no HOME moves, so here it is the user's own.
        if (OperatingSystem.IsWindows())
            return;

        var path = Path.Combine(_machine.Home, profile);
        var original = existing == null ? [] : Encoding.UTF8.GetBytes(existing);
        if (existing != null)
            File.WriteAllBytes(path, original);
        if (by == "--join")
            Expect("init", "none");
        _machine.Set("SHELL", shell);

        Expect(by == "--join" ? new[] { "init", "none", "--join" } : new[] { "init", "none" });
        var appended = File.ReadAllBytes(path);
        Expect("init", "none", "--join");

        Assert.Equal(original.Concat(Encoding.UTF8.GetBytes($"\n{Marker}\n{line}\n")), appended);
        Assert.Equal(appended, File.ReadAllBytes(path));
        Assert.Equal([profile], Directory.GetFileSystemEntries(_machine.Home).Select(Path.GetFileName));
    }

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Trap("with no .bashrc, init created a .bash_profile, and bash login shells then stopped reading the user's .profile or .bash_login")]
    [InlineData(".profile", ".bashrc")]
    [InlineData(".bash_login", ".bash_login")]
    [InlineData(".bash_profile", ".bash_profile")]
    [Trait("Job", "trap: DYD-4365: with no .bashrc, init created a .bash_profile, and bash login shells then stopped reading the user's .profile or .bash_login")]
    public void Init_WritesNoBashProfile_ThatHidesAnExistingLoginFile(string existing, string written)
    {
        // QUIRK(Windows): the profile lies in a known folder that no HOME moves, so here it is the user's own.
        if (OperatingSystem.IsWindows())
            return;
        const string Own = "export PATH=\"$HOME/bin:$PATH\"\n";
        File.WriteAllText(Path.Combine(_machine.Home, existing), Own);
        _machine.Set("SHELL", "/bin/bash");

        Expect("init", "none");

        Assert.Equal(new[] { existing, written }.Distinct().Order(StringComparer.Ordinal),
            Directory.GetFileSystemEntries(_machine.Home).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal));
        Assert.StartsWith(Own, File.ReadAllText(Path.Combine(_machine.Home, existing)));
        Assert.EndsWith($"\n{Marker}\neval \"$(dydo completions bash)\"\n", File.ReadAllText(Path.Combine(_machine.Home, written)));
    }

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Contract("dydo-commands-core.md dydo init, init writes a completion line only to a profile it detects")]
    [InlineData(MachineIsolation.NoShell)]
    [InlineData("/usr/bin/fish")]
    [InlineData(null)]
    [Trait("Job", "contract: dydo-commands-core.md dydo init, init writes a completion line only to a profile it detects")]
    public void Init_WithNoShellItDetects_WritesNoProfile(string? shell)
    {
        if (OperatingSystem.IsWindows() && shell == null)
            return;
        _machine.Set("SHELL", shell);

        Expect("init", "none");

        Assert.Empty(Directory.GetFileSystemEntries(_machine.Home));
    }

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Trap("a profile's bytes and encoding must survive the appended completion line, and the line must be found again in that encoding")]
    [InlineData("powershell", "utf8", PowerShellLine)]
    [InlineData("powershell", "utf8-bom", PowerShellLine)]
    [InlineData("powershell", "utf16-le", PowerShellLine)]
    [InlineData("powershell", "utf32-be", PowerShellLine)]
    [InlineData("bash", "utf16-le", "eval \"$(dydo completions bash)\"")]
    [Trait("Job", "trap: a profile's bytes and encoding must survive the appended completion line, and the line must be found again in that encoding")]
    public void Profile_GetsTheLineAfterItsBytes_InItsEncoding(string shell, string encodingName, string line)
    {
        var encoding = ProfileEncoding(encodingName);
        var profile = Path.Combine(_machine.Home, "Documents", "PowerShell", "Microsoft.PowerShell_profile.ps1");
        Directory.CreateDirectory(Path.GetDirectoryName(profile)!);
        var original = Encode(encoding, "# árvíztűrő 日本語\n");
        File.WriteAllBytes(profile, original);

        ShellCompletionInstaller.InstallToProfile(shell, profile);
        var first = File.ReadAllBytes(profile);
        ShellCompletionInstaller.InstallToProfile(shell, profile);

        Assert.Equal(original.Concat(encoding.GetBytes($"\n{Marker}\n{line}\n")), first);
        Assert.Equal(first, File.ReadAllBytes(profile));
    }

    [Fact]
    [Feature("dydo.completions"), EndToEndTest, Contract("dydo-commands-core.md dydo init, the PowerShell profile init detects gets the completion line even when neither it nor its folder exists yet")]
    [Trait("Job", "contract: dydo-commands-core.md dydo init, the PowerShell profile init detects gets the completion line even when neither it nor its folder exists yet")]
    public void PowerShellProfile_ThatDoesNotExistYet_IsCreatedWithTheLine()
    {
        var profile = Path.Combine(_machine.Home, "Documents", "PowerShell", "Microsoft.PowerShell_profile.ps1");

        ShellCompletionInstaller.InstallToProfile("powershell", profile);

        Assert.Equal(Encoding.UTF8.GetBytes($"\n{Marker}\n{PowerShellLine}\n"), File.ReadAllBytes(profile));
    }

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Trap("the old PowerShell line piped the script into Invoke-Expression without Out-String; it is repaired in place, every other byte kept")]
    [InlineData("utf8", "\n")]
    [InlineData("utf16-be", "\r\n")]
    [Trait("Job", "trap: the old PowerShell line piped the script into Invoke-Expression without Out-String; it is repaired in place, every other byte kept")]
    public void PowerShellProfile_TheOldLine_IsRepairedInPlace(string encodingName, string newline)
    {
        var encoding = ProfileEncoding(encodingName);
        var profile = Path.Combine(_machine.Home, "profile.ps1");
        const string rest = "\n# 日本語\n# dydo shell completions suffix\n" + Legacy + "\n";
        File.WriteAllBytes(profile, Encode(encoding, $"{Marker}{newline}{Legacy}{rest}"));

        ShellCompletionInstaller.InstallToProfile("powershell", profile);
        ShellCompletionInstaller.InstallToProfile("powershell", profile);

        Assert.Equal(Encode(encoding, $"{Marker}{newline}{PowerShellLine}{rest}"), File.ReadAllBytes(profile));
    }

    [Theory]
    [Feature("dydo.completions"), EndToEndTest, Trap("a completion block the user changed was rewritten; only the exact old line is repaired")]
    [InlineData(Marker + "\n " + Legacy + "\n")]
    [InlineData(Marker + "\n" + Legacy + " # custom\n")]
    [InlineData(Marker + "\nWrite-Output 'custom'\n" + Legacy + "\n")]
    [Trait("Job", "trap: a completion block the user changed was rewritten; only the exact old line is repaired")]
    public void PowerShellProfile_ABlockTheUserChanged_IsLeftAlone(string content)
    {
        var profile = Path.Combine(_machine.Home, "profile.ps1");
        var original = Encode(new UnicodeEncoding(false, true), content);
        File.WriteAllBytes(profile, original);

        ShellCompletionInstaller.InstallToProfile("powershell", profile);

        Assert.Equal(original, File.ReadAllBytes(profile));
    }

    private static void Expect(params string[] args)
    {
        var (code, stdout, stderr) = DydoCli.Run(args);
        Assert.True(code == 0, $"dydo {string.Join(' ', args)}: exit {code}\n{stdout}{stderr}");
    }

    private static Encoding ProfileEncoding(string name) => name switch
    {
        "utf8" => new UTF8Encoding(false),
        "utf8-bom" => new UTF8Encoding(true),
        "utf16-le" => new UnicodeEncoding(false, true),
        "utf16-be" => new UnicodeEncoding(true, true),
        "utf32-be" => new UTF32Encoding(true, true),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static byte[] Encode(Encoding encoding, string content) =>
        [.. encoding.GetPreamble(), .. encoding.GetBytes(content)];
}
