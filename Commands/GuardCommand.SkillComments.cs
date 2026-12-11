namespace DynaDocs.Commands;

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Services.Hooks;
using DynaDocs.Utils;

/// <summary>
/// The skill-comment nudge (DYD-1885, widened to every comment at DYD-1909). After a Claude Write, Edit
/// or MultiEdit, or a Codex apply_patch, has landed, the PostToolUse hook reads each written file that
/// lies under the project's <c>skills/</c> from disk and finds its comments with
/// <see cref="SkillComments"/>, the matcher the repository test uses, so nothing about the write is
/// predicted. A comment not shown before for that file goes back to the agent once, as
/// additionalContext: a credit with the word to move it to <c>third-party-notices/</c>, any other
/// comment with the word that comments don't belong in skill files and where its note goes.
///
/// This lane never blocks, by construction rather than case by case: dydo init's PostToolUse hook
/// carries <c>--post-write</c>, so the lane is chosen before the payload is read; and the whole
/// check, payload included, runs under <see cref="PostWriteDeadline"/>. Every outcome exits 0, and a
/// fault or a timeout is only a stderr warning.
/// </summary>
public static partial class GuardCommand
{
    // DYD-1882: a larger file is not read; the repository test still scans every skill file.
    internal const long SkillCommentMaxFileBytes = 8 * 1024 * 1024;

    // A check that outlives this is abandoned: a FIFO, a slow disk or a slow scan never holds the
    // agent. Its worker is a pool thread, which does not keep the process alive.
    internal static readonly TimeSpan PostWriteDeadline = TimeSpan.FromSeconds(5);

    private const string CreditNotice =
        "NOTICE: A skill file carries a credit comment. Move each credit to its upstream's file under "
        + "third-party-notices/ and delete it from the skill; a repository test fails CI on any comment left "
        + "in a skill file:";

    private const string CommentNotice =
        "NOTICE: A skill file carries a comment. Comments don't belong in skill files: they clutter the skill "
        + "for the agent reading it. Move a provenance or maintenance note to a doc, a Decision Record or the "
        + "check that relies on it, write what an agent needs as plain skill prose, and delete the rest; a "
        + "repository test fails CI on any comment left in a skill file:";

    private static bool IsPostToolUseHook(GuardContext ctx) =>
        !ctx.HasCliArgs && ctx.HookEventName == "PostToolUse";

    // The post-write lane waits this long for its payload, within its deadline; a PreToolUse call
    // keeps the guard's shorter stdin wait.
    private static readonly TimeSpan PostWriteStdinWait = TimeSpan.FromSeconds(4);

    /// <summary>
    /// <c>dydo guard &lt;argv&gt;</c> as Program.Main dispatches it: the post-write hook on its own
    /// fast path, everything else through the full command tree. The guard daemon runs calls here too.
    /// </summary>
    public static Task<int> RunAsMainAsync(string[] argv)
    {
        string[] args = ["guard", .. argv];
        return IsPostWriteInvocation(args)
            ? RunPostWriteAsync(args)
            : CliParsing.Parse(DydoRootCommand.Create(), args).InvokeAsync();
    }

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
            Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-comment check: {error.Message}");
            return ExitCodes.Success;
        }
    }

    private static Task? _abandonedCheck;

    /// <summary>
    /// Whether a skill-comment check this process abandoned at its deadline, or hook work it stopped
    /// waiting for, still runs. A fresh process ends it by exiting; the guard daemon retires instead of
    /// serving another call beside it.
    /// </summary>
    public static bool LeftWorkRunning =>
        Volatile.Read(ref _abandonedCheck) is { IsCompleted: false } || AbandonedHookWork.Running;

    private static int AfterWrite(Func<GuardContext> parse, IReadOnlyList<IHook> hooks)
    {
        // Every file operation runs on the worker, under the deadline: reading the payload, finding
        // comments, claiming their markers. The worker hands over each comment the moment it claims
        // its marker, and this thread only prints what it was handed, so a check abandoned at the
        // deadline still shows every comment whose marker it spent. The hooks run after it, each under
        // its own budget, on the payload once it has been read.
        var shown = new ConcurrentQueue<SkillComment>();
        var parsing = Task.Run(parse);
        try
        {
            var check = Task.Run(() => ShowSkillComments(parsing.GetAwaiter().GetResult(), shown));
            if (!check.Wait(PostWriteDeadline))
            {
                Volatile.Write(ref _abandonedCheck, check);
                Console.Error.WriteLine("WARNING: dydo guard abandoned the skill-comment check: it ran past its deadline.");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-comment check: {ex.GetBaseException().Message}");
        }

        var comments = shown.ToArray();
        var notices = new[]
            {
                Notice(CreditNotice, comments.Where(c => c.IsCredit)),
                Notice(CommentNotice, comments.Where(c => !c.IsCredit)),
                parsing.IsCompletedSuccessfully ? PostToolUseHookNotice(parsing.Result, hooks) : null,
            }
            .OfType<string>()
            .ToList();
        if (notices.Count > 0)
            AddHookContext("PostToolUse", string.Join("\n\n", notices));
        return ExitCodes.Success;
    }

    // A notice's heading and its comments' lines; null when it has none.
    private static string? Notice(string heading, IEnumerable<SkillComment> comments)
    {
        var lines = comments.Select(c => c.Line).ToList();
        return lines.Count == 0 ? null : heading + "\n" + string.Join("\n", lines);
    }

    // A comment found in a landed skill file: the marker that records it shown, its notice line, and
    // whether it is a credit.
    private readonly record struct SkillComment(string Marker, string Line, bool IsCredit);

    // Hands over to shown each comment this call's writes landed in skill files whose marker it claims.
    private static void ShowSkillComments(GuardContext ctx, ConcurrentQueue<SkillComment> shown)
    {
        var baseDir = ctx.Cwd ?? Environment.CurrentDirectory;
        var landed = new HashSet<string>(StringComparer.Ordinal);
        // Each file, and each comment's marker, is judged on its own: one fault costs no other its notice.
        foreach (var target in ctx.WriteTargets.Where(t => t.Kind != WriteTargetKind.Delete).Select(t => t.Path))
        {
            try
            {
                var path = LandedPath(Path.GetFullPath(target, baseDir));
                if (!landed.Add(path))
                    continue;
                foreach (var comment in UnshownSkillComments(path))
                {
                    try
                    {
                        if (ClaimMarker(comment.Marker))
                            shown.Enqueue(comment);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"WARNING: dydo guard could not mark a skill comment shown: {ex.Message}");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-comment check of {target}: {ex.Message}");
            }
        }
    }

    // The comments in a file under its project's skills/, each with the marker that records it shown
    // for that file; the caller shows only those whose marker it claims.
    private static List<SkillComment> UnshownSkillComments(string path)
    {
        var file = new FileInfo(path);
        // A FIFO, socket or device reports no length, and reading one can block: only a file with
        // content is read. An empty file holds no comment.
        if (!file.Exists || file.Length is 0 or > SkillCommentMaxFileBytes)
            return [];
        var config = new ConfigService();
        var root = config.GetProjectRoot(file.DirectoryName);
        if (root == null)
            return [];
        var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
        if (!relative.StartsWith("skills/", StringComparison.Ordinal))
            return [];
        var text = SkillComments.Decode(File.ReadAllBytes(path));
        if (text == null)
            return [];

        var markerDir = Path.Combine(config.GetDydoRoot(root), "_system", ".local");
        return SkillComments.Find(text, relative)
            .Select(c => new SkillComment(
                Path.Combine(markerDir, "skill-comment-" + Hash(relative + "\n" + c.Text)),
                $"{relative}:{c.Line}: {SkillComments.Shown(c.Text)}",
                c.IsCredit))
            .ToList();
    }

    // Creates the marker; false when it already exists. Creating it is the check, so two hooks
    // racing on one comment show it once.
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
    /// Writes one <paramref name="hookEventName"/> object carrying <paramref name="context"/> to stdout,
    /// ASCII-escaped as the deny decision is, so a shell that re-encodes stdout cannot break it.
    /// </summary>
    private static void AddHookContext(string hookEventName, string context)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("hookSpecificOutput");
            json.WriteString("hookEventName", hookEventName);
            json.WriteString("additionalContext", context);
            json.WriteEndObject();
            json.WriteEndObject();
        }
        Console.Out.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
    }
}
