namespace DynaDocs.Tests.Statechart;

using System.Security.Cryptography;
using DynaDocs.Tests.EndToEnd;
using Dytest.TestTags;
using static StatechartRows;

[Collection("EndToEnd")]
public sealed class StatechartPlanTests : IDisposable
{
    private readonly StatechartSandbox _sandbox;
    private readonly string _dll;

    public StatechartPlanTests(EndToEndFixture fixture)
    {
        _dll = fixture.DllPath;
        _sandbox = new StatechartSandbox(fixture.DllPath);
        Model(_sandbox);
    }

    public void Dispose() => _sandbox.Dispose();

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md statechart + DR 062 §2 missing prerequisites exit 3 with a locked plan naming resume, the saved request and the captured inputs, and install nothing")]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart + DR 062 §2 missing prerequisites exit 3 with a locked plan naming resume, the saved request and the captured inputs, and install nothing")]
    public void MissingPrerequisites_Exit3_WithALockedPlanAndASavedRequest_AndInstallNothing()
    {
        File.WriteAllText(Path.Combine(_sandbox.Project, "view.json"), "{}");
        File.WriteAllText(Path.Combine(_sandbox.Project, "other.cfg"), "INIT Init\nNEXT Next\n");

        var plan = Plan(_sandbox.Run([Spec, "--config", "other.cfg", "--view", "view.json", "--out", "chart out"]));

        var request = plan["request"]!.GetValue<string>();
        Assert.True(Path.IsPathFullyQualified(request), request);
        Assert.StartsWith(_sandbox.ManagedRoot("state") + "/requests/", request);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(request))), plan["requestDigest"]!.GetValue<string>());
        Assert.Equal("approval-required", plan["state"]!.GetValue<string>());
        Assert.Equal(["statechart", "resume", "--request", request], plan["installAndContinue"]!.AsArray().TakeLast(4).Select(item => item!.GetValue<string>()));
        Assert.Equal(_sandbox.Project, plan["caller"]!.GetValue<string>());
        Assert.Equal(Path.Combine(_sandbox.Project, Spec), plan["spec"]!.GetValue<string>());
        Assert.Equal(Path.Combine(_sandbox.Project, "other.cfg"), plan["config"]!.GetValue<string>());
        Assert.Equal(Path.Combine(_sandbox.Project, "view.json"), plan["view"]!.GetValue<string>());
        Assert.Equal(Path.Combine(_sandbox.Project, "chart out"), plan["output"]!.GetValue<string>());
        Assert.Equal(Assets.LockDigest, plan["lockDigest"]!.GetValue<string>());
        Assert.Equal(Assets.Digest, plan["payloadDigest"]!.GetValue<string>());
        Assert.Equal(["node", "java", "tlc", "pele"], Missing(plan));
        var locked = Locked();
        foreach (var item in plan["missing"]!.AsArray())
        {
            var name = item!["name"]!.GetValue<string>();
            Assert.Equal(Path.Combine(Store(_sandbox), name), item["destination"]!.GetValue<string>());
            Assert.Equal(locked[name].Url, item["url"]!.GetValue<string>());
            Assert.Equal(locked[name].Integrity, item["integrity"]!.GetValue<string>());
        }
        Assert.Empty(plan["repair"]!.AsArray());

        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
        Assert.False(Directory.Exists(Path.Combine(_sandbox.Project, "chart out")));
        Assert.Empty(_sandbox.Server.Requests);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a framework-dependent dydo's continuation must start its own dotnet host and assembly (DR 062 §2)")]
    [Trait("Job", "trap: a framework-dependent dydo's continuation must start its own dotnet host and assembly (DR 062 §2)")]
    public void AFrameworkDependentDydo_ContinuesThroughItsOwnHostAndAssembly()
    {
        var plan = Plan(_sandbox.Run([Spec]));

        var continuation = plan["installAndContinue"]!.AsArray().Select(item => item!.GetValue<string>()).ToArray();
        Assert.Equal("dotnet", Path.GetFileNameWithoutExtension(continuation[0]));
        Assert.Equal([_dll, "statechart", "resume", "--request", plan["request"]!.GetValue<string>()], continuation[1..]);
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §1-§2 the plan lists exactly the prerequisites the machine lacks, and planning runs no runtime past its version probe")]
    [InlineData(StatechartStandInRuntimes.CompatibleNode, StatechartStandInRuntimes.CompatibleJava, "tlc,pele")]
    [InlineData("22.17.0", "1.8.0_402", "node,java,tlc,pele")]
    [Trait("Job", "contract: DR 062 §1-§2 the plan lists exactly the prerequisites the machine lacks, and planning runs no runtime past its version probe")]
    public void ThePlan_ListsOnlyWhatTheMachineLacks_AndRunsNoRuntime(string node, string java, string missing)
    {
        StatechartStandInRuntimes.WriteNode(_sandbox.Bin, node);
        StatechartStandInRuntimes.WriteJava(_sandbox.Bin, java);

        var plan = Plan(_sandbox.Run([Spec]));

        Assert.Equal(missing.Split(','), Missing(plan));
        Assert.Empty(StatechartStandInRuntimes.Calls(_sandbox.Bin, "node"));
        Assert.Empty(StatechartStandInRuntimes.Calls(_sandbox.Bin, "java"));
        Assert.Empty(_sandbox.Server.Requests);
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a PATH entry that leads back to the caller's folder, or a file this user cannot run, hid the machine's own Node and Java")]
    [InlineData("relative")]
    [InlineData("not executable")]
    [Trait("Job", "trap: DYD-4236 a PATH entry that leads back to the caller's folder, or a file this user cannot run, hid the machine's own Node and Java")]
    public void AProgramAheadOnPathThatDydoMustNotRun_IsPassedOver(string ahead)
    {
        StatechartStandInRuntimes.WriteNode(_sandbox.Bin);
        StatechartStandInRuntimes.WriteJava(_sandbox.Bin);
        var folder = Path.Combine(_sandbox.Project, "tools");
        foreach (var file in new[] { StatechartStandInRuntimes.WriteNode(folder, "22.17.0"), StatechartStandInRuntimes.WriteJava(folder, "1.8.0_402") })
            if (ahead == "not executable" && !OperatingSystem.IsWindows()) File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var path = (ahead == "relative" ? "tools" : folder) + Path.PathSeparator + _sandbox.Bin;

        var plan = Plan(_sandbox.Run([Spec], extra: new Dictionary<string, string> { ["PATH"] = path }));

        Assert.Equal(["tlc", "pele"], Missing(plan));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a JetBrains runtime under the caller's folder was taken for Java outside Windows, where the IDE folder lookup has no Program Files")]
    [Trait("Job", "trap: a JetBrains runtime under the caller's folder was taken for Java outside Windows, where the IDE folder lookup has no Program Files")]
    public void AJetBrainsRuntimeInTheCallersFolder_IsNoJavaOutsideWindows()
    {
        StatechartStandInRuntimes.WriteJava(Path.Combine(_sandbox.Project, "JetBrains", "ide", "jbr", "bin"));
        File.Move(Path.Combine(_sandbox.Project, "JetBrains", "ide", "jbr", "bin", "java"),
            Path.Combine(_sandbox.Project, "JetBrains", "ide", "jbr", "bin", "java.exe"));

        var plan = Plan(_sandbox.Run([Spec]));

        Assert.Contains("java", Missing(plan));
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §1 a compatible explicit JAVA is used: a path is the caller's own, and a bare name is looked up on PATH, not in the caller's folder")]
    [InlineData("./java")]
    [InlineData("java")]
    [Trait("Job", "contract: DR 062 §1 a compatible explicit JAVA is used: a path is the caller's own, and a bare name is looked up on PATH, not in the caller's folder")]
    public void ACompatibleExplicitJava_IsUsed(string java)
    {
        var callers = java == "./java";
        StatechartStandInRuntimes.WriteNode(_sandbox.Bin);
        StatechartStandInRuntimes.WriteJava(callers ? _sandbox.Project : _sandbox.Bin);
        StatechartStandInRuntimes.WriteJava(callers ? _sandbox.Bin : _sandbox.Project, "1.8.0_402");

        var plan = Plan(_sandbox.Run([Spec], extra: new Dictionary<string, string> { ["JAVA"] = java }));

        Assert.Equal(["tlc", "pele"], Missing(plan));
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §1 an explicit invalid JAVA or TLA2TOOLS is an error, with no plan, no saved request and no fallback")]
    [InlineData("JAVA", "missing")]
    [InlineData("JAVA", "older than 11")]
    [InlineData("TLA2TOOLS", "not the locked checker")]
    [Trait("Job", "contract: DR 062 §1 an explicit invalid JAVA or TLA2TOOLS is an error, with no plan, no saved request and no fallback")]
    public void AnInvalidExplicitOverride_IsAnError_WithoutAPlan(string variable, string problem)
    {
        StatechartStandInRuntimes.WriteNode(_sandbox.Bin);
        StatechartStandInRuntimes.WriteJava(_sandbox.Bin);
        var value = problem switch
        {
            "missing" => Path.Combine(_sandbox.Root, "no-java"),
            "older than 11" => StatechartStandInRuntimes.WriteJava(Path.Combine(_sandbox.Root, "old"), "1.8.0_402"),
            _ => Jar(),
        };

        var result = _sandbox.Run([Spec], extra: new Dictionary<string, string> { [variable] = value });

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Equal("", result.Stdout);
        Assert.Empty(SavedRequests(_sandbox));
        Assert.False(Directory.Exists(_sandbox.ManagedRoot("deps")));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 Consequences managed content failing verification yields an approval-required repair plan; it stays in place and a local receipt is no approval")]
    [Trait("Job", "contract: DR 062 Consequences managed content failing verification yields an approval-required repair plan; it stays in place and a local receipt is no approval")]
    public void ADamagedManagedComponent_IsPlannedForRepair_AndLeftInPlace()
    {
        var tlc = Path.Combine(Store(_sandbox), "tlc");
        Directory.CreateDirectory(tlc);
        File.WriteAllText(Path.Combine(Store(_sandbox), ".statechart-store"), Assets.LockDigest);
        File.WriteAllText(Path.Combine(tlc, "tla2tools.jar"), "damaged managed bytes");
        File.WriteAllText(Path.Combine(tlc, ".ready.json"), "{\"schema\":1,\"protocol\":1,\"ready\":true}");
        var before = _sandbox.Snapshot(_sandbox.ManagedRoot("deps"));

        var plan = Plan(_sandbox.Run([Spec]));

        Assert.Equal(["tlc"], plan["repair"]!.AsArray().Select(item => item!.GetValue<string>()));
        Assert.Contains("tlc", Missing(plan));
        Assert.Contains("failed verification", plan["message"]!.GetValue<string>());
        Assert.Equal(before, _sandbox.Snapshot(_sandbox.ManagedRoot("deps")));
        Assert.Empty(_sandbox.Server.Requests);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 Consequences a dependency folder holding entries dydo did not install is refused and left untouched")]
    [Trait("Job", "contract: DR 062 Consequences a dependency folder holding entries dydo did not install is refused and left untouched")]
    public void AStoreWithForeignEntries_IsRefused_AndLeftUntouched()
    {
        Directory.CreateDirectory(Store(_sandbox));
        File.WriteAllText(Path.Combine(Store(_sandbox), ".statechart-store"), Assets.LockDigest);
        File.WriteAllText(Path.Combine(Store(_sandbox), "notes.txt"), "mine");
        var before = _sandbox.Snapshot(_sandbox.ManagedRoot("deps"));

        var result = _sandbox.Run([Spec]);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Contains("notes.txt", result.Stderr);
        Assert.Equal(before, _sandbox.Snapshot(_sandbox.ManagedRoot("deps")));
        Assert.Empty(SavedRequests(_sandbox));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md resume + DR 062 Consequences extracted assets live per release and payload; a changed extracted file is extracted again offline")]
    [Trait("Job", "contract: dydo-commands-utilities.md resume + DR 062 Consequences extracted assets live per release and payload; a changed extracted file is extracted again offline")]
    public void ExtractedAssets_AreKeptPerReleaseAndPayload_AndAChangedFileIsExtractedAgainOffline()
    {
        Plan(_sandbox.Run([Spec]));
        var extracted = _sandbox.Inside(_sandbox.ManagedRoot("assets"), Assets.Release, Assets.Digest);
        var file = Directory.EnumerateFiles(extracted, "*", SearchOption.AllDirectories).First(path => !path.EndsWith(".statechart-receipt", StringComparison.Ordinal));
        var original = File.ReadAllBytes(file);
        File.WriteAllText(file, "changed after extraction");

        Plan(_sandbox.Run([Spec]));

        Assert.Equal(original, File.ReadAllBytes(file));
        Assert.Equal([Assets.Digest], Directory.GetDirectories(_sandbox.Inside(_sandbox.ManagedRoot("assets"), Assets.Release)).Select(Path.GetFileName));
        Assert.Empty(_sandbox.Server.Requests);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 Consequences an asset folder without this payload's receipt is not dydo's: refused, retained and named")]
    [Trait("Job", "contract: DR 062 Consequences an asset folder without this payload's receipt is not dydo's: refused, retained and named")]
    public void AnAssetFolderWithoutItsReceipt_IsRefused_AndRetained()
    {
        Plan(_sandbox.Run([Spec]));
        var extracted = _sandbox.Inside(_sandbox.ManagedRoot("assets"), Assets.Release, Assets.Digest);
        File.Delete(Path.Combine(extracted, ".statechart-receipt"));
        var before = _sandbox.Snapshot(extracted);

        var result = _sandbox.Run([Spec]);

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Contains(extracted, result.Stderr);
        Assert.Equal(before, _sandbox.Snapshot(extracted));
    }

    private string Jar()
    {
        var jar = Path.Combine(_sandbox.Root, "tla2tools.jar");
        File.WriteAllText(jar, "not the locked checker");
        return jar;
    }
}
