namespace DynaDocs.Tests.Statechart;

using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// <c>dydo statechart</c> and <c>resume</c> in process, under a test-built lock whose four components the
/// sandbox's fake server serves on loopback. The components are stand-ins that speak the native
/// protocol: Node answers the ready/go gate, Java answers its version, SANY and TLC. Every real check
/// still runs: the download, its lock check, extraction, readiness through private relaunches of the
/// built dydo, receipts and re-stamps. Only the run is substituted, because on Linux the real one
/// replaces this process with the checking runtime. The release's own lock names HTTPS hosts the
/// sandbox cannot reach, so the built CLI cannot install from the fake (DYD-3326, part 2).
/// While a rig lives, this process's <c>PATH</c> is the sandbox <c>bin</c> and <c>JAVA</c> and
/// <c>TLA2TOOLS</c> are unset; <see cref="StatechartProcessCollection"/> keeps other rows out meanwhile.
/// </summary>
internal sealed class StatechartReadyRig : IDisposable
{
    public const string Clean = "Model checking completed. No error has been found.";
    // TMPDIR too: the resolver, readiness and the run hand this process's temp folder to the owner for scratch and
    // sockets, so a rig that left it ambient would write outside its row.
    private static readonly string[] Overrides = ["PATH", "JAVA", "TLA2TOOLS", "TMPDIR"];
    private readonly Dictionary<string, string?> _saved = Overrides.ToDictionary(name => name, Environment.GetEnvironmentVariable);
    private readonly string _dydo;

    /// <param name="render">The stand-in Node's exit for every gated call, such as the renderer's readiness.</param>
    /// <param name="sany">The stand-in SANY's exit.</param>
    /// <param name="tlc">What the stand-in TLC prints.</param>
    /// <param name="ready">The stand-in Node's startup frame; the exact one carries the nonce dydo passed as its third argument.</param>
    /// <param name="during">A shell line the stand-in Node runs after it is released, as a change made meanwhile;
    /// <c>{spec}</c> stands for the sandbox model's path, quoted as one shell word.</param>
    public StatechartReadyRig(EndToEndFixture fixture, int render = 0, int sany = 0, string tlc = Clean, string ready = "ready:1:$3",
        string during = ":")
    {
        // The apphost beside the dll: a private relaunch through the dotnet muxer would name the test host's assembly.
        _dydo = Path.Combine(Path.GetDirectoryName(fixture.DllPath)!, "dydo");
        Sandbox = new StatechartSandbox(fixture.DllPath);
        Model(Sandbox);
        var output = Path.Combine(Sandbox.Root, "tlc.out");
        File.WriteAllText(output, tlc + "\n");
        Served = new Dictionary<string, byte[]>
        {
            ["/node/node.tar.gz"] = StatechartStandIns.TarGz(("node-v22.18.0-linux/bin/node", Node(render, ready, during))),
            ["/java/java.tar.gz"] = StatechartStandIns.TarGz(("jdk-21.0.8+9-jre/bin/java", Java(sany, output))),
            ["/tlc/tla2tools.jar"] = StatechartStandIns.Jar(),
            ["/pele/pele.tgz"] = StatechartStandIns.TarGz(("package/dist/pele.js", "export const render = () => '';\n"))
        };
        foreach (var (path, bytes) in Served) Sandbox.Server.Serve(path, bytes);
        Assets = StatechartStandIns.Assets(StatechartStandIns.Lock(Sandbox.Server.Address, Served,
            StatechartStandIns.Sha256(Served["/tlc/tla2tools.jar"])));
        Home = StatechartRows.Home(Sandbox);
        Flow = new StatechartFlow(Home, Assets, Rid, RunAsync);
        Environment.SetEnvironmentVariable("PATH", Sandbox.Bin);
        Environment.SetEnvironmentVariable("JAVA", null);
        Environment.SetEnvironmentVariable("TLA2TOOLS", null);
        Environment.SetEnvironmentVariable("TMPDIR", Sandbox.Temp);
    }

    /// <summary>The built dydo's apphost, which every private relaunch in this rig goes through.</summary>
    public string Dydo => _dydo;

    public StatechartSandbox Sandbox { get; }
    public Dictionary<string, byte[]> Served { get; }
    public StatechartAssets Assets { get; }
    public StatechartHome Home { get; }
    public StatechartFlow Flow { get; }

    /// <summary>What the substituted run returns, as a checker's verdict would be.</summary>
    public int Status { get; set; } = 1;

    /// <summary>Each run the flow started: what it checks, with what, and the request it continues.</summary>
    public List<(StatechartRequest Request, StatechartDependencies Dependencies, string? Continues)> Runs { get; } = [];

    public string NodeLog => Path.Combine(Sandbox.Root, "node.calls");
    public string JavaLog => Path.Combine(Sandbox.Root, "java.calls");

    /// <summary>Each Java call's arguments, version probes included; each Node call's past its version probe.</summary>
    public string[] JavaCalls => File.Exists(JavaLog) ? File.ReadAllLines(JavaLog) : [];
    public string[] NodeCalls => File.Exists(NodeLog) ? File.ReadAllLines(NodeLog) : [];

    /// <summary>The store's folder for the test lock, and the managed store's own view of it.</summary>
    public StatechartManaged Managed => new(Home, Assets, Rid);

    public string[] Receipts => Directory.GetFiles(Managed.Root, ".ready.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();

    /// <summary><c>dydo statechart SPEC [OPTIONS]</c> in the sandbox project; the plan or nothing in <paramref name="output"/>.</summary>
    public async Task<int> StartAsync(TextWriter output, params string[] options)
    {
        StatechartExecutable.RelaunchThrough(_dydo);
        return await Flow.StartAsync([Spec, .. options], Sandbox.Project, output, CancellationToken.None);
    }

    public async Task<int> ResumeAsync(string request)
    {
        StatechartExecutable.RelaunchThrough(_dydo);
        return await Flow.ResumeAsync(request, TextWriter.Null, CancellationToken.None);
    }

    /// <summary>Plans the model; the saved request's absolute path.</summary>
    public async Task<string> PlanAsync(params string[] options)
    {
        using var plan = new StringWriter();
        var status = await StartAsync(plan, options);
        Assert.True(status == 3, $"exit {status}: {plan}");
        return JsonNode.Parse(plan.ToString())!["request"]!.GetValue<string>();
    }

    /// <summary>Plans and resumes, so all four components are installed; the request's path.</summary>
    public async Task<string> InstallAsync()
    {
        var request = await PlanAsync();
        Assert.Equal(Status, await ResumeAsync(request));
        return request;
    }

    /// <summary>Rewrites each receipt as an earlier release would have left it: the same lock and content.</summary>
    public void AgeReceipts()
    {
        foreach (var receipt in Receipts)
        {
            var identity = JsonNode.Parse(File.ReadAllText(receipt))!.AsObject();
            identity["release"] = "0.0.1";
            identity["payload"] = "earlier-payload";
            File.WriteAllText(receipt, identity.ToJsonString());
        }
    }

    public void Dispose()
    {
        foreach (var (name, value) in _saved) Environment.SetEnvironmentVariable(name, value);
        StatechartExecutable.RelaunchThrough(null);
        Sandbox.Dispose();
    }

    private Task<int> RunAsync(StatechartRequest request, StatechartDependencies dependencies, string payload, StatechartHome home,
        TextWriter output, CancellationToken token, StatechartContinuation? continuation)
    {
        Runs.Add((request, dependencies, continuation?.Path));
        // The chart a checking runtime publishes for a complete verdict only; a completion receipt records it.
        if (Status is 0 or 1)
        {
            Directory.CreateDirectory(request.Output);
            File.WriteAllText(Path.Combine(request.Output, "report.md"), "Bound breaks");
        }
        return Task.FromResult(Status);
    }

    /// <summary>Each go the stand-in Node received: one line per release.</summary>
    public string[] Releases => File.Exists(NodeLog + ".go") ? File.ReadAllLines(NodeLog + ".go") : [];

    /// <summary>The scratch temp folder each gated Node call was handed.</summary>
    public string[] NodeTemps => File.Exists(NodeLog + ".tmp") ? File.ReadAllLines(NodeLog + ".tmp") : [];

    // Answers its version probe, then the native gate: its ready frame, wait for go, log the release, run the
    // row's change, exit. Every path is one quoted shell word, whatever the row's temp folder is called.
    private string Node(int render, string ready, string during) =>
        "#!/bin/sh\nif [ \"$1\" = --version ]; then echo v22.18.0; exit 0; fi\n" +
        $"echo \"$*\" >> {Quote(NodeLog)}\necho \"$TMPDIR\" >> {Quote(NodeLog + ".tmp")}\necho \"{ready}\"\nread -r go\n" +
        $"[ \"$go\" = \"go:1:$3\" ] || exit 9\necho \"$go\" >> {Quote(NodeLog + ".go")}\n" +
        $"{during.Replace("{spec}", Quote(Path.Combine(Sandbox.Project, Spec)))}\nexit {render}\n";

    // Logs every call; answers the version probe, SANY, and TLC run through the loopback bootstrap or raw.
    private string Java(int sany, string tlc) =>
        $"#!/bin/sh\necho \"$*\" >> {Quote(JavaLog)}\ncase \"$*\" in\n" +
        "  -version) echo 'openjdk version \"21.0.8\" 2025-07-15 LTS' >&2 ;;\n" +
        $"  *tla2sany.SANY*) echo 'SANY finished.'; exit {sany} ;;\n" +
        $"  *dydo.statechart.LoopbackTlc*|*tlc2.TLC*) while read -r line; do echo \"$line\"; done < {Quote(tlc)} ;;\n" +
        "  *) exit 64 ;;\nesac\n";

    // A single-quoted shell word: every ' closes the quote, adds an escaped quote and reopens it.
    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";
}
