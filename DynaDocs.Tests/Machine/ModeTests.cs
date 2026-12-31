namespace DynaDocs.Tests.Machine;

using DynaDocs.Commands;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ModeTests : IDisposable
{
    private readonly MachineIsolation _machine = new("dydo-mode-");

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

    public ModeTests() => _machine.Setup(() =>
    {
        Directory.CreateDirectory(StoreRoot);
        Environment.CurrentDirectory = _machine.Folder("project");
    });

    public void Dispose() => _machine.Dispose();

    [Fact]
    [Feature("dydo.mode"), EndToEndTest, Contract("dydo-commands-linear.md dydo mode, show lists every flag with its value; overnight is the one flag and defaults to off")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo mode, show lists every flag with its value; overnight is the one flag and defaults to off")]
    public void Show_OnAFreshMachine_ListsEveryFlagAtItsDefault()
    {
        var (code, stdout, stderr) = Mode("show");

        Assert.Equal(0, code);
        Assert.Equal("overnight: off" + Environment.NewLine, stdout);
        Assert.Equal("", stderr);
    }

    [Theory]
    [Feature("dydo.mode"), EndToEndTest, Contract("dydo-commands-linear.md dydo mode, set stores the flag in the one per-user file every project reads, and prints every flag as show does")]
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

    [Fact]
    [Feature("dydo.mode"), EndToEndTest, Trap("on a machine with no local application data folder yet, set wrote dydo/mode.json into the working directory, where no other project reads it")]
    [Trait("Job", "trap: DYD-3360 on a machine with no local application data folder yet, set wrote dydo/mode.json into the working directory, where no other project reads it")]
    public void Set_BeforeTheMachineHasItsDataFolder_StillReachesEveryProject()
    {
        if (!OperatingSystem.IsLinux())
            return;
        Directory.Delete(Path.Combine(_machine.Home, ".local"), recursive: true);
        var projectA = Environment.CurrentDirectory = _machine.Folder("project-a");

        var set = Mode("set", "overnight", "on");
        Environment.CurrentDirectory = _machine.Folder("project-b");
        var show = Mode("show");

        Assert.Equal((0, "overnight: on" + Environment.NewLine, ""), set);
        Assert.Equal(set, show);
        Assert.True(File.Exists(Store), $"no store at {Store}");
        Assert.Empty(Directory.GetFileSystemEntries(projectA));
    }

    [Theory]
    [Feature("dydo.mode"), EndToEndTest, Trap("a corrupt store read back as a successful overnight: off; show says unknown and exits 2 without touching the store, and the next set repairs it")]
    [InlineData("")]
    [InlineData("{ \"overnight\": \"o")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{\"overnight\":\"maybe\"}")]
    [InlineData("{\"overnight\":null}")]
    [InlineData("{\"overnight\":\"off\",\"x\":\"\u00ff\"}")]
    [InlineData("{\"\u00ffvernight\":\"on\",\"overnight\":\"off\"}")]
    [Trait("Job", "trap: DYD-889 a corrupt store read back as a successful overnight: off; show says unknown and exits 2 without touching the store, and the next set repairs it")]
    public void Show_OverACorruptStore_SaysUnknown_AndTheNextSetRepairsIt(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Store)!);
        var bytes = System.Text.Encoding.Latin1.GetBytes(content);
        File.WriteAllBytes(Store, bytes);

        AssertUnknown(Mode("show"));
        Assert.Equal(bytes, File.ReadAllBytes(Store));

        Assert.Equal((0, "overnight: on" + Environment.NewLine, ""), Mode("set", "overnight", "on"));
        Assert.Equal((0, "overnight: on" + Environment.NewLine, ""), Mode("show"));
    }

    [Theory]
    [Feature("dydo.mode"), EndToEndTest, Trap("twin, refusing damaged bytes must not refuse a store an editor saved with a byte order mark or as UTF-16, nor text that holds the replacement character itself")]
    [InlineData("utf-8", false)]
    [InlineData("utf-8", true)]
    [InlineData("utf-16", true)]
    [Trait("Job", "trap: DYD-2723 twin, refusing damaged bytes must not refuse a store an editor saved with a byte order mark or as UTF-16, nor text that holds the replacement character itself")]
    public void Show_OverAStoreAnEditorSaved_ReadsItsValue(string encoding, bool byteOrderMark)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Store)!);
        var saved = System.Text.Encoding.GetEncoding(encoding);
        File.WriteAllBytes(Store, [.. byteOrderMark ? saved.GetPreamble() : [], .. saved.GetBytes("{\"overnight\":\"on\",\"note\":\"\ufffd\"}")]);

        Assert.Equal((0, "overnight: on" + Environment.NewLine, ""), Mode("show"));
    }

    [SkippableTheory]
    [Feature("dydo.mode"), EndToEndTest, Trap("a store that is there but cannot be read showed a successful overnight: off; overnight-mode records it as unknown")]
    [InlineData("folder is a file")]
    [InlineData("store is a folder")]
    [InlineData("store links to a missing file")]
    [InlineData("store may not be read")]
    [Trait("Job", "trap: DYD-889 a store that is there but cannot be read showed a successful overnight: off; overnight-mode records it as unknown")]
    public void Show_OverAStoreItCannotRead_SaysUnknown(string fixture)
    {
        var folder = Path.GetDirectoryName(Store)!;
        if (fixture == "folder is a file")
            File.WriteAllText(folder, "not a folder");
        else
            Directory.CreateDirectory(folder);
        if (fixture == "store is a folder")
            Directory.CreateDirectory(Store);
        if (fixture == "store links to a missing file")
            File.CreateSymbolicLink(Store, Path.Combine(folder, "elsewhere.json"));
        if (fixture == "store may not be read")
        {
            Skip.If(OperatingSystem.IsWindows(), "Windows file permissions are not Unix modes");
            Assert.Equal(0, Mode("set", "overnight", "on").Code);
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(Store, UnixFileMode.None);
            Skip.If(Record.Exception(() => File.ReadAllBytes(Store)) == null, "this user reads any file (root)");
        }

        AssertUnknown(Mode("show"));
    }

    [Theory]
    [Feature("dydo.mode"), EndToEndTest, Contract("dydo-commands-linear.md dydo mode, set refuses an unknown flag or value with exit 2 and changes nothing")]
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

    [SkippableTheory]
    [Feature("dydo.mode"), EndToEndTest, Trap("a mode set the store refuses failed noisily or half-wrote; on either transition it must fail with exit 2 and one error naming the store and its cause, and leave the store's bytes as they were")]
    [InlineData("folder is a file", "on")]
    [InlineData("folder is a file", "off")]
    [InlineData("store is a folder", "on")]
    [InlineData("store is a folder", "off")]
    [InlineData("store links to itself", "on")]
    [InlineData("store links to itself", "off")]
    [InlineData("populated read-only store", "on")]
    [InlineData("populated read-only store", "off")]
    [Trait("Job", "trap: DYD-644 a mode set the store refuses failed noisily or half-wrote; on either transition it must fail with exit 2 and one error naming the store and its cause, and leave the store's bytes as they were")]
    public void Set_TheStoreRefuses_IsOneErrorNamingTheStoreAndItsCause(string fixture, string target)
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
            case "store links to itself":
                Directory.CreateDirectory(folder);
                File.CreateSymbolicLink(Store, Store);
                break;
            default:
                Assert.Equal(0, Mode("set", "overnight", target == "on" ? "off" : "on").Code);
                File.SetAttributes(Store, FileAttributes.ReadOnly);
                break;
        }
        var refusal = Refusal(folder);
        Skip.If(refusal == null, "this user can write a read-only file (root), so the fixture cannot refuse the set");
        var before = Snapshot(Path.GetDirectoryName(folder)!);

        var (code, stdout, stderr) = Mode("set", "overnight", target);

        Assert.Equal(2, code);
        Assert.Equal("", stdout);
        var line = Assert.Single(stderr.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains(Store, line);
        Assert.Contains(refusal, line);
        Assert.Equal(before, Snapshot(Path.GetDirectoryName(folder)!));
        if (fixture == "populated read-only store")
            Assert.Equal($"overnight: {(target == "on" ? "off" : "on")}" + Environment.NewLine, Mode("show").Stdout);
    }

    [Theory]
    [Feature("dydo.mode"), EndToEndTest, Contract("dydo-commands-linear.md dydo mode, an agent's mode set meets the reminder, its retry passes, and neither changes the mode; only the setter's own run does, read back by show")]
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
        var afterDenial = File.ReadAllBytes(Store);
        var retry = await Guard(payload);
        var afterGuard = File.ReadAllBytes(Store);
        var set = Mode("set", "overnight", target);

        Assert.Equal(0, first.Code);
        Assert.Contains("\"permissionDecision\":\"deny\"", first.Stdout);
        Assert.Contains("chief of staff", first.Stdout);
        Assert.Equal(before, afterDenial);
        Assert.Equal((0, ""), (retry.Code, retry.Stdout));
        Assert.Equal(before, afterGuard);
        Assert.Equal(0, set.Code);
        Assert.Equal($"overnight: {target}" + Environment.NewLine, Mode("show").Stdout);
    }

    private void AssertUnknown((int Code, string Stdout, string Stderr) shown)
    {
        Assert.Equal((2, "overnight: unknown" + Environment.NewLine), (shown.Code, shown.Stdout));
        Assert.StartsWith($"Cannot read the mode store {Store}: ",
            Assert.Single(shown.Stderr.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)));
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

    private string? Refusal(string folder) => Record.Exception(() =>
    {
        Directory.CreateDirectory(folder);
        using var stream = new FileStream(Store, FileMode.Open, FileAccess.Write);
    })?.Message;

    private static SortedDictionary<string, string> Snapshot(string root) => new(
        new DirectoryInfo(root).EnumerateFileSystemInfos("*", SearchOption.TopDirectoryOnly)
            .Concat(Directory.Exists(Path.Combine(root, "dydo"))
                ? new DirectoryInfo(Path.Combine(root, "dydo")).EnumerateFileSystemInfos()
                : [])
            .ToDictionary(info => info.FullName, info => info.LinkTarget
                ?? (info is FileInfo file ? Convert.ToBase64String(File.ReadAllBytes(file.FullName)) : "<folder>")),
        StringComparer.Ordinal);
}
