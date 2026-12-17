namespace DynaDocs.Tests.Machine;

using DynaDocs.Commands;
using DynaDocs.Services;

/// <summary>
/// <c>dydo mode show</c> and <c>dydo mode set</c> through the registered command line, on a scratch
/// machine whose local application data is under a scratch <c>HOME</c>. On Windows local application
/// data is a known folder no variable moves, so there the case hands the command an explicit store
/// folder in scratch instead, and the real store is never reached.
/// </summary>
[Collection("Integration")]
public sealed class ModeTests : IDisposable
{
    private readonly MachineIsolation _machine = new("dydo-mode-");

    // The store as the spec places it: one file per user and machine, dydo/mode.json under local
    // application data, ~/.local/share on Linux.
    private string Store => Path.Combine(StoreRoot, "dydo", "mode.json");

    private string StoreRoot
    {
        get
        {
            if (OperatingSystem.IsWindows())
                return Path.Combine(_machine.Scratch, "local-app-data");
            if (OperatingSystem.IsLinux())
                return Path.Combine(_machine.Home, ".local", "share");
            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        }
    }

    // A machine has its local application data folder. Without it the store lands in the working
    // directory (DYD-3360), which is why every case also works in a scratch project.
    public ModeTests()
    {
        Directory.CreateDirectory(StoreRoot);
        Environment.CurrentDirectory = _machine.Folder("project");
    }

    public void Dispose() => _machine.Dispose();

    [Fact]
    [Trait("Job", "contract: dydo-commands-linear.md dydo mode, show lists every flag with its value; overnight is the one flag and defaults to off")]
    public void Show_OnAFreshMachine_ListsEveryFlagAtItsDefault()
    {
        var (code, stdout, stderr) = Mode("show");

        Assert.Equal(0, code);
        Assert.Equal("overnight: off" + Environment.NewLine, stdout);
        Assert.Equal("", stderr);
    }

    [Theory]
    [InlineData("off", "on")]
    [InlineData("on", "off")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo mode, set stores the flag in the one per-user file every project reads, and prints every flag as show does")]
    public void Set_IsReadBackByEveryProjectOnTheMachine(string initial, string target)
    {
        Environment.CurrentDirectory = _machine.Folder("project-a");
        Assert.Equal(0, Mode("set", "overnight", initial).Code);

        var set = Mode("set", "overnight", target);
        Environment.CurrentDirectory = _machine.Folder("project-b");
        var show = Mode("show");

        Assert.Equal((0, $"overnight: {target}" + Environment.NewLine, ""), set);
        Assert.Equal(set, show);
        Assert.Contains($"\"{target}\"", File.ReadAllText(Store));
    }

    [Theory]
    [InlineData("daylight", "on", null)]
    [InlineData("overnight", "maybe", null)]
    [InlineData("Overnight", "on", null)]
    [InlineData("overnight", "ON", null)]
    [InlineData("daylight", "on", "on")]
    [InlineData("overnight", "maybe", "on")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo mode, set refuses an unknown flag or value with exit 2 and changes nothing")]
    public void Set_AnUnknownFlagOrValue_IsExitTwoAndChangesNothing(string flag, string value, string? stored)
    {
        if (stored != null)
            Assert.Equal(0, Mode("set", "overnight", stored).Code);
        var before = File.Exists(Store) ? File.ReadAllBytes(Store) : null;

        var (code, stdout, stderr) = Mode("set", flag, value);

        Assert.Equal(2, code);
        Assert.Equal("", stdout);
        Assert.Contains($"'{(flag == "overnight" ? value : flag)}'", stderr);
        Assert.Equal(before, File.Exists(Store) ? File.ReadAllBytes(Store) : null);
        Assert.Equal($"overnight: {stored ?? "off"}" + Environment.NewLine, Mode("show").Stdout);
    }

    // Each fixture fails the write for any user, root included: a file where the store's folder
    // belongs, a folder where the store belongs, and a store that links to itself.
    [Theory]
    [InlineData("folder is a file")]
    [InlineData("store is a folder")]
    [InlineData("store links to itself")]
    [Trait("Job", "trap: DYD-644 a mode set the store refuses failed noisily or half-wrote; it must fail with exit 2 and one error naming the store and its cause, and leave the store as it was")]
    public void Set_TheStoreRefuses_IsOneErrorNamingTheStoreAndItsCause(string fixture)
    {
        var folder = Path.GetDirectoryName(Store)!;
        Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
        switch (fixture)
        {
            case "folder is a file":
                File.WriteAllText(folder, "not a folder");
                break;
            case "store is a folder":
                Directory.CreateDirectory(Store);
                break;
            default:
                Directory.CreateDirectory(folder);
                File.CreateSymbolicLink(Store, Store);
                break;
        }
        var cause = Refusal(folder);
        var before = Snapshot(Path.GetDirectoryName(folder)!);

        var (code, stdout, stderr) = Mode("set", "overnight", "on");

        Assert.Equal(2, code);
        Assert.Equal("", stdout);
        var line = Assert.Single(stderr.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains(Store, line);
        Assert.Contains(cause, line);
        Assert.Equal(before, Snapshot(Path.GetDirectoryName(folder)!));
    }

    // An agent's mode set reaches the guard first: a Codex shell call, as VerificationModeTests sent it.
    [Theory]
    [InlineData("off", "on")]
    [InlineData("on", "off")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo mode, an agent's mode set meets the reminder, its retry passes, and neither changes the mode; only the setter's own run does, read back by show (DYD-351)")]
    public async Task AGuardedModeSet_WarnsThenPasses_AndOnlyTheSetterChangesTheMode(string initial, string target)
    {
        Assert.Equal(0, Mode("set", "overnight", initial).Code);
        Assert.Equal(0, DydoCli.Run("init", "none").Code);
        var before = File.ReadAllBytes(Store);
        var payload = System.Text.Json.JsonSerializer.Serialize(new
        {
            session_id = "dyd-3324",
            hook_event_name = "PreToolUse",
            tool_name = "shell_command",
            permission_mode = "default",
            tool_input = new { command = $"dydo mode set overnight {target}" },
        });

        var first = await Guard(payload);
        var retry = await Guard(payload);
        var afterGuard = File.ReadAllBytes(Store);
        var set = Mode("set", "overnight", target);

        Assert.Equal(0, first.Code);
        Assert.Contains("\"permissionDecision\":\"deny\"", first.Stdout);
        Assert.Contains("chief of staff", first.Stdout);
        Assert.Equal((0, ""), (retry.Code, retry.Stdout));
        Assert.Equal(before, afterGuard);
        Assert.Equal(0, set.Code);
        Assert.Equal($"overnight: {target}" + Environment.NewLine, Mode("show").Stdout);
    }

    private static async Task<(int Code, string Stdout)> Guard(string payload)
    {
        var (code, stdout, _) = await ConsoleCapture.AllAsyncWithStdin(new StringReader(payload),
            async () => await CliParsing.Parse(DydoRootCommand.Create(), ["guard"]).InvokeAsync());
        return (code, stdout);
    }

    private (int Code, string Stdout, string Stderr) Mode(params string[] args) =>
        OperatingSystem.IsWindows()
            ? ConsoleCapture.All(() => CliParsing.Parse(
                ModeCommand.Create(new ModeState(Path.GetDirectoryName(Store))), args).Invoke())
            : DydoCli.Run(["mode", .. args]);

    // The message the filesystem gives for the write a set makes.
    private string Refusal(string folder)
    {
        var refusal = Record.Exception(() =>
        {
            Directory.CreateDirectory(folder);
            using var stream = new FileStream(Store, FileMode.Open, FileAccess.Write);
        });
        Assert.NotNull(refusal);
        return refusal.Message;
    }

    private static SortedDictionary<string, string> Snapshot(string root) => new(
        new DirectoryInfo(root).EnumerateFileSystemInfos("*", SearchOption.TopDirectoryOnly)
            .Concat(Directory.Exists(Path.Combine(root, "dydo"))
                ? new DirectoryInfo(Path.Combine(root, "dydo")).EnumerateFileSystemInfos()
                : [])
            .ToDictionary(info => info.FullName, info => info.LinkTarget
                ?? (info is FileInfo file ? Convert.ToBase64String(File.ReadAllBytes(file.FullName)) : "<folder>")),
        StringComparer.Ordinal);
}
