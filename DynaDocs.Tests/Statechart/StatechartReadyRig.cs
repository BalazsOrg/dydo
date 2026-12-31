namespace DynaDocs.Tests.Statechart;

using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

internal sealed class StatechartReadyRig : IDisposable
{
    public const string Clean = "Model checking completed. No error has been found.";
    private readonly StatechartProcessEnvironment _environment;
    private readonly string _dydo;

    public StatechartReadyRig(EndToEndFixture fixture, int render = 0, int sany = 0, string tlc = Clean, string ready = "ready:1:$3",
        string during = ":")
    {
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
        _environment = new StatechartProcessEnvironment(Sandbox);
    }

    public string Dydo => _dydo;

    public StatechartSandbox Sandbox { get; }
    public Dictionary<string, byte[]> Served { get; }
    public StatechartAssets Assets { get; }
    public StatechartHome Home { get; }
    public StatechartFlow Flow { get; }

    public int Status { get; set; } = 1;

    public List<(StatechartRequest Request, StatechartDependencies Dependencies, string? Continues)> Runs { get; } = [];

    public string NodeLog => Path.Combine(Sandbox.Root, "node.calls");
    public string JavaLog => Path.Combine(Sandbox.Root, "java.calls");

    public string[] JavaCalls => File.Exists(JavaLog) ? File.ReadAllLines(JavaLog) : [];
    public string[] NodeCalls => File.Exists(NodeLog) ? File.ReadAllLines(NodeLog) : [];

    public StatechartManaged Managed
    {
        get
        {
            var managed = new StatechartManaged(Home, Assets, Rid);
            Sandbox.Inside(managed.Root);
            return managed;
        }
    }

    public string[] Receipts => Directory.GetFiles(Managed.Root, ".ready.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray();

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

    public async Task<string> PlanAsync(params string[] options)
    {
        using var plan = new StringWriter();
        var status = await StartAsync(plan, options);
        Assert.True(status == 3, $"exit {status}: {plan}");
        return Sandbox.Inside(JsonNode.Parse(plan.ToString())!["request"]!.GetValue<string>());
    }

    public async Task<string> InstallAsync()
    {
        var request = await PlanAsync();
        Assert.Equal(Status, await ResumeAsync(request));
        return request;
    }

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
        _environment.Dispose();
        StatechartExecutable.RelaunchThrough(null);
        Sandbox.Dispose();
    }

    private Task<int> RunAsync(StatechartRequest request, StatechartDependencies dependencies, string payload, StatechartHome home,
        TextWriter output, CancellationToken token, StatechartContinuation? continuation)
    {
        Runs.Add((request, dependencies, continuation?.Path));
        if (Status is 0 or 1)
        {
            Directory.CreateDirectory(Sandbox.Inside(request.Output));
            File.WriteAllText(Sandbox.Inside(request.Output, "report.md"), "Bound breaks");
        }
        return Task.FromResult(Status);
    }

    public string[] Releases => File.Exists(NodeLog + ".go") ? File.ReadAllLines(NodeLog + ".go") : [];

    public string[] NodeTemps => File.Exists(NodeLog + ".tmp") ? File.ReadAllLines(NodeLog + ".tmp") : [];

    private string Node(int render, string ready, string during) =>
        "#!/bin/sh\nif [ \"$1\" = --version ]; then echo v22.18.0; exit 0; fi\n" +
        $"echo \"$*\" >> {Quote(NodeLog)}\necho \"$TMPDIR\" >> {Quote(NodeLog + ".tmp")}\necho \"{ready}\"\nread -r go\n" +
        $"[ \"$go\" = \"go:1:$3\" ] || exit 9\necho \"$go\" >> {Quote(NodeLog + ".go")}\n" +
        $"{during.Replace("{spec}", Quote(Path.Combine(Sandbox.Project, Spec)))}\nexit {render}\n";

    private string Java(int sany, string tlc) =>
        $"#!/bin/sh\necho \"$*\" >> {Quote(JavaLog)}\ncase \"$*\" in\n" +
        "  -version) echo 'openjdk version \"21.0.8\" 2025-07-15 LTS' >&2 ;;\n" +
        $"  *tla2sany.SANY*) echo 'SANY finished.'; exit {sany} ;;\n" +
        $"  *dydo.statechart.LoopbackTlc*|*tlc2.TLC*) while read -r line; do echo \"$line\"; done < {Quote(tlc)} ;;\n" +
        "  *) exit 64 ;;\nesac\n";

    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";
}
