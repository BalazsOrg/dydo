namespace DynaDocs.Commands;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// The skill-credit nudge (DYD-1885). After a Claude Write, Edit or MultiEdit, or a Codex apply_patch,
/// has landed, the PostToolUse hook reads each written file that lies under the project's
/// <c>skills/</c> from disk and finds its credit comments with <see cref="SkillCreditComments"/>, the
/// matcher the repository test uses, so nothing about the write is predicted. A credit not shown
/// before for that file goes back to the agent once, as additionalContext.
///
/// This lane never blocks, by construction rather than case by case: dydo init's PostToolUse hook
/// carries <c>--post-write</c>, so the lane is chosen before the payload is read; and the whole
/// check, payload included, runs under <see cref="PostWriteDeadline"/>. Every outcome exits 0, and a
/// fault or a timeout is only a stderr warning.
/// </summary>
public static partial class GuardCommand
{
    // DYD-1882: a larger file is not read; the repository test still scans every skill file.
    internal const long SkillCreditMaxFileBytes = 8 * 1024 * 1024;

    // A check that outlives this is abandoned: a FIFO, a slow disk or a slow scan never holds the
    // agent. Its worker is a pool thread, which does not keep the process alive.
    internal static readonly TimeSpan PostWriteDeadline = TimeSpan.FromSeconds(5);

    private static bool IsPostToolUseHook(GuardContext ctx) =>
        !ctx.HasCliArgs && ctx.HookEventName == "PostToolUse";

    // The post-write lane waits this long for its payload, within its deadline; a PreToolUse call
    // keeps the guard's shorter stdin wait.
    private static readonly TimeSpan PostWriteStdinWait = TimeSpan.FromSeconds(4);

    /// <summary>Whether the process was started as the post-write hook dydo init writes.</summary>
    public static bool IsPostWriteInvocation(string[] args) =>
        args.Length > 0 && args[0] == "guard" && args.Contains("--post-write");

    /// <summary>
    /// The post-write hook, built on the guard command alone, outside the full command tree: it
    /// reports on a landed write and exits 0 whatever happens, startup faults included.
    /// </summary>
    public static async Task<int> RunPostWriteAsync(string[] args)
    {
        try
        {
            return await CliParsing.Parse(Create(), args[1..]).InvokeAsync();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-credit check: {error.Message}");
            return ExitCodes.Success;
        }
    }

    private static int AfterWrite(Func<GuardContext> parse)
    {
        // Every file operation runs on the worker, under the deadline: reading the payload, finding
        // credits, claiming their markers. The worker hands over each credit the moment it claims its
        // marker, and this thread only prints what it was handed, so a check abandoned at the deadline
        // still shows every credit whose marker it spent.
        var shown = new System.Collections.Concurrent.ConcurrentQueue<string>();
        try
        {
            var check = Task.Run(() => ShowSkillCredits(parse(), shown));
            if (!check.Wait(PostWriteDeadline))
                Console.Error.WriteLine("WARNING: dydo guard abandoned the skill-credit check: it ran past its deadline.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-credit check: {ex.GetBaseException().Message}");
        }

        var lines = shown.ToArray();
        if (lines.Length > 0)
            AddPostToolUseContext(
                "NOTICE: A skill file carries a credit comment. Move each credit to its upstream's file under "
                + "third-party-notices/ and delete it from the skill; a repository test fails CI on any credit left "
                + "in a skill file:\n" + string.Join("\n", lines));
        return ExitCodes.Success;
    }

    // A credit found in a landed skill file: its notice line, and the marker that records it shown.
    private readonly record struct SkillCredit(string Marker, string Line);

    // Hands over to shown each credit this call's writes landed in skill files whose marker it claims.
    private static void ShowSkillCredits(GuardContext ctx, System.Collections.Concurrent.ConcurrentQueue<string> shown)
    {
        var baseDir = ctx.Cwd ?? Environment.CurrentDirectory;
        var landed = new HashSet<string>(StringComparer.Ordinal);
        // Each file, and each credit's marker, is judged on its own: one fault costs no other its notice.
        foreach (var target in ctx.WriteTargets.Where(t => t.Kind != WriteTargetKind.Delete).Select(t => t.Path))
        {
            try
            {
                var path = LandedPath(Path.GetFullPath(target, baseDir));
                if (!landed.Add(path))
                    continue;
                foreach (var credit in UnshownSkillCredits(path))
                {
                    try
                    {
                        if (ClaimMarker(credit.Marker))
                            shown.Enqueue(credit.Line);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"WARNING: dydo guard could not mark a skill credit shown: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-credit check of {target}: {ex.Message}");
            }
        }
    }

    // The credits in a file under its project's skills/, each with the marker that records it shown
    // for that file; the caller shows only those whose marker it claims.
    private static List<SkillCredit> UnshownSkillCredits(string path)
    {
        var file = new FileInfo(path);
        // A FIFO, socket or device reports no length, and reading one can block: only a file with
        // content is read. An empty file holds no credit.
        if (!file.Exists || file.Length is 0 or > SkillCreditMaxFileBytes)
            return [];
        var config = new ConfigService();
        var root = config.GetProjectRoot(file.DirectoryName);
        if (root == null)
            return [];
        var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
        if (!relative.StartsWith("skills/", StringComparison.Ordinal))
            return [];
        var text = SkillCreditComments.Decode(File.ReadAllBytes(path));
        if (text == null)
            return [];

        var markerDir = Path.Combine(config.GetDydoRoot(root), "_system", ".local");
        return SkillCreditComments.Find(text)
            .Select(c => new SkillCredit(
                Path.Combine(markerDir, "skill-credit-" + Hash(relative + "\n" + c.Credit)),
                $"{relative}:{c.Line}: {SkillCreditComments.Shown(c.Credit)}"))
            .ToList();
    }

    // Creates the marker; false when it already exists. Creating it is the check, so two hooks
    // racing on one credit show it once.
    private static bool ClaimMarker(string marker)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        try
        {
            using var stream = new FileStream(marker, FileMode.CreateNew, FileAccess.Write);
            return true;
        }
        catch (IOException) when (File.Exists(marker))
        {
            return false;
        }
    }

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();

    // The path with every link on it followed, so a write through a host's skill projection
    // (.claude/skills/<name>, a relative link into skills/) is judged where it landed. PrReady's
    // RealPath refuses a '..' target, which every projection link is.
    private static string LandedPath(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath)!;
        var current = root;
        foreach (var part in fullPath[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.ResolveLinkTarget(returnFinalTarget: true) is { } target)
                current = target.FullName;
        }
        return current;
    }

    /// <summary>
    /// Writes one PostToolUse object carrying <paramref name="context"/> to stdout, ASCII-escaped as the
    /// deny decision is, so a shell that re-encodes stdout cannot break it.
    /// </summary>
    private static void AddPostToolUseContext(string context)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("hookSpecificOutput");
            json.WriteString("hookEventName", "PostToolUse");
            json.WriteString("additionalContext", context);
            json.WriteEndObject();
            json.WriteEndObject();
        }
        Console.Out.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
    }
}
