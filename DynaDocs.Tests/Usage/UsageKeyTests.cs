namespace DynaDocs.Tests.Usage;

using System.Net;
using System.Text.Json;
using DynaDocs.Commands;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class UsageKeyTests : IDisposable
{
    private readonly UsageCase _case = new();

    private FakeUsageProxy Proxy => _case.Proxy;

    public void Dispose() => _case.Dispose();

    [Fact]
    [Feature("dydo.usage"), IntegrationTest(typeof(UsageCommand)), Contract("the key goes into two read calls only, listing the accounts and each provider's fixed usage URL")]
    [Trait("Job", "contract: DYD-1146 the key goes into two read calls only, listing the accounts and each provider's fixed usage URL")]
    public void TheCommand_MakesOnlyTheTwoReadCalls()
    {
        Proxy.Account("c1", "claude", UsageCase.Claude(40, "2026-12-26T12:00:00+00:00"))
            .Account("x1", "codex", UsageCase.Codex(40, "1798286400"));

        Assert.Equal(0, _case.Run().Code);

        Assert.All(Proxy.Calls, call => Assert.Equal($"Bearer {UsageCase.Key}", call.Authorization));
        Assert.Equal(
            [
                "GET /v0/management/auth-files ",
                """POST /v0/management/api-call {"auth_index":"c1","method":"GET","url":"https://api.anthropic.com/api/oauth/usage","header":{"Authorization":"Bearer $TOKEN$","anthropic-beta":"oauth-2025-04-20"}}""",
                """POST /v0/management/api-call {"auth_index":"x1","method":"GET","url":"https://chatgpt.com/backend-api/wham/usage","header":{"Authorization":"Bearer $TOKEN$"}}""",
            ],
            Proxy.Calls.Select(call => $"{call.Method} {call.Target} {call.Body}").Order(StringComparer.Ordinal));
    }

    [Fact]
    [Feature("dydo.usage"), IntegrationTest(typeof(UsageCommand)), Contract("a redirect is never followed, so the key stays with the proxy")]
    [Trait("Job", "contract: DYD-1146 a redirect is never followed, so the key stays with the proxy")]
    public void ARedirect_IsNotFollowed()
    {
        using var elsewhere = new FakeUsageProxy();
        Proxy.ListAnswer = (307, "", $"http://127.0.0.1:{elsewhere.Port}/v0/management/auth-files");

        var (code, _, stderr) = _case.Run();

        Assert.Equal(2, code);
        Assert.Contains("answered HTTP 307", stderr, StringComparison.Ordinal);
        Assert.Empty(elsewhere.Calls);
    }

    [Fact]
    [Feature("dydo.usage"), IntegrationTest(typeof(UsageCommand)), Contract("the key goes to loopback only, so an HTTP proxy the environment names is not used")]
    [Trait("Job", "contract: DYD-1146 the key goes to loopback only, so an HTTP proxy the environment names is not used")]
    public void AnEnvironmentProxy_NeverSeesTheKey()
    {
        using var elsewhere = new FakeUsageProxy();
        Proxy.Account("x1", "codex", UsageCase.Codex(40, "1798286400"));
        var original = HttpClient.DefaultProxy;
        HttpClient.DefaultProxy = new EverythingThrough(elsewhere.Port);
        try
        {
            Assert.Equal(0, _case.Run().Code);
        }
        finally
        {
            HttpClient.DefaultProxy = original;
        }

        Assert.Empty(elsewhere.Calls);
        Assert.Equal(2, Proxy.Calls.Length);
    }

    [Fact]
    [Feature("dydo.usage"), IntegrationTest(typeof(UsageCommand)), Contract("no option or argument names a host, a port, a path or a key")]
    [Trait("Job", "contract: DYD-1146 no option or argument names a host, a port, a path or a key")]
    public void TheCommand_TakesOnlyJson()
    {
        var usage = DydoRootCommand.Create().Subcommands.Single(command => command.Name == "usage");

        Assert.Equal(["--json"], usage.Options.Select(option => option.Name));
        Assert.Empty(usage.Arguments);
        Assert.Empty(usage.Subcommands);
    }

    [Theory]
    [Feature("dydo.usage"), IntegrationTest(typeof(UsageCommand)), Contract("dydo-commands-utilities.md dydo usage, without a usable key file it names the file, exit 2, before any call and without printing what the file holds")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, without a usable key file it names the file, exit 2, before any call and without printing what the file holds")]
    [InlineData(null)]
    [InlineData(" \n")]
    [InlineData("two\nlines-of-secret")]
    public void WithoutAUsableKey_ItNamesTheFile_BeforeAnyCall(string? content)
    {
        File.Delete(_case.KeyFile);
        if (content != null)
            File.WriteAllText(_case.KeyFile, content);

        var (code, stdout, stderr) = _case.Run();

        Assert.Equal((2, ""), (code, stdout));
        Assert.Contains(_case.KeyFile, stderr, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", stderr, StringComparison.Ordinal);
        Assert.Empty(Proxy.Calls);
    }

    [Theory]
    [Feature("dydo.usage"), IntegrationTest(typeof(UsageCommand)), Contract("it never prints the key, an account name, an e-mail address or text a provider sent")]
    [Trait("Job", "contract: DYD-1146 it never prints the key, an account name, an e-mail address or text a provider sent")]
    [InlineData(200)]
    [InlineData(401)]
    [InlineData(429)]
    public void NothingPrivate_IsPrinted(int status)
    {
        Proxy.Account("c1", "claude", $$"""{"error":"{{UsageCase.Key}} c1@private.example"}""", status, coolingUntil: "2026-12-23T14:30:00Z")
            .Account("o1", "o1@private.example", "{}")
            .Account("o2", "private-alias", "{}")
            .Account("o3", UsageCase.Key, "{}");

        foreach (var arguments in new[] { Array.Empty<string>(), ["--json"] })
        {
            var (code, stdout, stderr) = _case.Run(arguments);

            Assert.Equal(0, code);
            Assert.All([UsageCase.Key, "private", "@", "c1"],
                secret => Assert.DoesNotContain(secret, stdout + stderr, StringComparison.Ordinal));
        }
    }

    [Fact]
    [Feature("dydo.usage"), IntegrationTest(typeof(UsageCommand)), Contract("dydo-commands-utilities.md dydo usage --json, the documented object")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage --json, the documented object")]
    public void Json_IsTheDocumentedObject()
    {
        Proxy.Account("x1", "codex", UsageCase.Codex(40, "1798286400"));

        Assert.Equal(
            """{"checkedAt":"2026-12-23T12:00:00Z","error":null,"providers":[{"provider":"codex","state":"room","backAt":null,"notBefore":null,"accounts":[{"account":"codex 1","state":"room","backAt":null,"notBefore":null,"expiringSoon":false,"cooling":false,"coolingUntil":null,"problem":null,"windows":[{"window":"weekly","leftPercent":60,"resetsAt":"2026-12-26T12:00:00Z"},{"window":"5h","leftPercent":null,"resetsAt":null}]}]}]}""",
            JsonSerializer.Serialize(_case.Json()));
    }

    private sealed class EverythingThrough(int port) : IWebProxy
    {
        public ICredentials? Credentials { get; set; }

        public Uri GetProxy(Uri destination) => new($"http://127.0.0.1:{port}/");

        public bool IsBypassed(Uri host) => false;
    }
}
