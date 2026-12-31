namespace DynaDocs.Tests.Usage;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class UsageReturnTimeTests : IDisposable
{
    private readonly UsageCase _case = new();

    private FakeUsageProxy Proxy => _case.Proxy;

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.usage"), IntegrationTest(typeof(DynaDocs.Commands.UsageCommand)), Contract("the coordinator's rule of 23 December: back only when every window is reported, otherwise not before the latest reset among the spent windows, and not known when none reports a reset; trap:, where a reset that did not prove it was shown as the return")]
    [Trait("Job", "contract: DYD-1146 the coordinator's rule of 23 December: back only when every window is reported, otherwise not before the latest reset among the spent windows, and not known when none reports a reset; trap: DYD-3774 and DYD-3784, where a reset that did not prove it was shown as the return")]
    [InlineData("open", "open", "room now", null, null)]
    [InlineData("open", "spent", "no room, back 2026-12-23 15:00 UTC (in 3h)", "2026-12-23T15:00:00Z", null)]
    [InlineData("open", "endless", "no room, return time not known", null, null)]
    [InlineData("open", "missing", "room now", null, null)]
    [InlineData("spent", "open", "no room, back 2026-12-26 12:00 UTC (in 3d)", "2026-12-26T12:00:00Z", null)]
    [InlineData("spent", "spent", "no room, back 2026-12-26 12:00 UTC (in 3d)", "2026-12-26T12:00:00Z", null)]
    [InlineData("spent", "endless", "no room, not before 2026-12-26 12:00 UTC (in 3d)", null, "2026-12-26T12:00:00Z")]
    [InlineData("spent", "missing", "no room, not before 2026-12-26 12:00 UTC (in 3d)", null, "2026-12-26T12:00:00Z")]
    [InlineData("spent", "passed", "no room, not before 2026-12-26 12:00 UTC (in 3d)", null, "2026-12-26T12:00:00Z")]
    [InlineData("endless", "open", "no room, return time not known", null, null)]
    [InlineData("endless", "spent", "no room, not before 2026-12-23 15:00 UTC (in 3h)", null, "2026-12-23T15:00:00Z")]
    [InlineData("endless", "endless", "no room, return time not known", null, null)]
    [InlineData("endless", "missing", "no room, return time not known", null, null)]
    [InlineData("missing", "open", "unknown", null, null)]
    [InlineData("missing", "spent", "no room, not before 2026-12-23 15:00 UTC (in 3h)", null, "2026-12-23T15:00:00Z")]
    [InlineData("missing", "endless", "no room, return time not known", null, null)]
    [InlineData("missing", "missing", "unknown", null, null)]
    [InlineData("passed", "spent", "no room, not before 2026-12-23 15:00 UTC (in 3h)", null, "2026-12-23T15:00:00Z")]
    public void TheReturnTime_SaysOnlyWhatTheWindowsProve(string week, string fiveHours, string state, string? backAt, string? notBefore)
    {
        foreach (var provider in new[] { "claude", "codex" })
            Proxy.Account(provider, provider, UsageCase.Windows(provider, week, fiveHours));

        Assert.All(["claude", "codex"], provider =>
        {
            Assert.Equal($"{provider}: {state}", _case.Line($"{provider}:"));
            Assert.StartsWith($"{provider} 1: {state}; ", _case.Line($"{provider} 1:"), StringComparison.Ordinal);
        });
        Assert.All(_case.Json().GetProperty("providers").EnumerateArray(), provider =>
            Assert.All([provider, provider.GetProperty("accounts")[0]], shown => Assert.Equal(
                (backAt, notBefore), (shown.GetProperty("backAt").GetString(), shown.GetProperty("notBefore").GetString()))));
    }

    private const string Back28 = """{"seven_day":{"utilization":100,"resets_at":"2026-12-28T12:00:00Z"},"five_hour":{"utilization":0,"resets_at":null}}""";
    private const string Back26 = """{"seven_day":{"utilization":100,"resets_at":"2026-12-26T12:00:00Z"},"five_hour":{"utilization":0,"resets_at":null}}""";
    private const string NotBefore28 = """{"seven_day":{"utilization":100,"resets_at":"2026-12-28T12:00:00Z"},"five_hour":null}""";
    private const string NotBefore26 = """{"seven_day":{"utilization":100,"resets_at":"2026-12-26T12:00:00Z"},"five_hour":null}""";
    private const string NotKnown = """{"seven_day":{"utilization":40,"resets_at":"2026-12-24T12:00:00Z"},"five_hour":{"utilization":100,"resets_at":null}}""";

    [Theory]
    [Feature("dydo.usage"), IntegrationTest(typeof(DynaDocs.Commands.UsageCommand)), Contract("the provider line, and --json's backAt and notBefore for the provider, give the earliest of its accounts' times in that account's words; trap: it said not known while one of its accounts proved a return")]
    [Trait("Job", "contract: DYD-1146 the provider line, and --json's backAt and notBefore for the provider, give the earliest of its accounts' times in that account's words; trap: DYD-3793 it said not known while one of its accounts proved a return")]
    [InlineData(NotBefore28, NotBefore26, "not before 2026-12-26 12:00 UTC (in 3d)", null, "2026-12-26T12:00:00Z")]
    [InlineData(Back28, NotBefore26, "not before 2026-12-26 12:00 UTC (in 3d)", null, "2026-12-26T12:00:00Z")]
    [InlineData(NotBefore28, Back26, "back 2026-12-26 12:00 UTC (in 3d)", "2026-12-26T12:00:00Z", null)]
    [InlineData(NotBefore26, Back26, "back 2026-12-26 12:00 UTC (in 3d)", "2026-12-26T12:00:00Z", null)]
    [InlineData(NotKnown, Back28, "back 2026-12-28 12:00 UTC (in 5d)", "2026-12-28T12:00:00Z", null)]
    [InlineData(NotKnown, NotBefore26, "return time not known", null, null)]
    public void TheProviderLine_GivesTheEarliestTimeItsAccountsProve(string first, string second, string expected, string? backAt, string? notBefore)
    {
        Proxy.Account("c1", "claude", first).Account("c2", "claude", second);

        Assert.Equal($"claude: no room, {expected}", _case.Line("claude:"));
        var provider = _case.Json().GetProperty("providers")[0];
        Assert.Equal((backAt, notBefore), (provider.GetProperty("backAt").GetString(), provider.GetProperty("notBefore").GetString()));
    }

    [Theory]
    [Feature("dydo.usage"), IntegrationTest(typeof(DynaDocs.Commands.UsageCommand)), Contract("a cooldown counts as one more block: with every window known the account is back when the last block ends, and a cooldown with no end proves no return")]
    [Trait("Job", "contract: DYD-3785 a cooldown counts as one more block: with every window known the account is back when the last block ends, and a cooldown with no end proves no return")]
    [InlineData("open", "2026-12-23T14:30:00Z", "claude: no room, back 2026-12-23 14:30 UTC (in 2h 30m)")]
    [InlineData("spent", "2026-12-23T14:30:00Z", "claude: no room, back 2026-12-23 15:00 UTC (in 3h)")]
    [InlineData("spent", "2026-12-23T16:00:00Z", "claude: no room, back 2026-12-23 16:00 UTC (in 4h)")]
    [InlineData("spent", "", "claude: no room, not before 2026-12-23 15:00 UTC (in 3h)")]
    [InlineData("open", "", "claude: no room, return time not known")]
    [InlineData("open", "2026-12-23T11:00:00Z", "claude: no room, return time not known")]
    public void ACooldown_EndsTheReturnTimeWithTheLastBlock(string fiveHours, string until, string expected)
    {
        Proxy.Account("c1", "claude", UsageCase.Windows("claude", "open", fiveHours), coolingUntil: until);

        Assert.Equal(expected, _case.Line("claude:"));
    }

    [Theory]
    [Feature("dydo.usage"), IntegrationTest(typeof(DynaDocs.Commands.UsageCommand)), Contract("dydo-commands-utilities.md dydo usage, an account the proxy is cooling down has no room; the cooldown's end is shown as that, and is no return time while the usage is not reported")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, an account the proxy is cooling down has no room; the cooldown's end is shown as that, and is no return time while the usage is not reported")]
    [InlineData("2026-12-23T14:30:00Z", "claude 1: no room, return time not known; cooling down until 2026-12-23 14:30 UTC (in 2h 30m); the usage request answered HTTP 429 (rate limited)")]
    [InlineData("2026-12-23T14:29:59.123456789Z", "claude 1: no room, return time not known; cooling down until 2026-12-23 14:29 UTC (in 2h 30m); the usage request answered HTTP 429 (rate limited)")]
    [InlineData("", "claude 1: no room, return time not known; cooling down, no end reported; the usage request answered HTTP 429 (rate limited)")]
    [InlineData("15:00:00Z", "claude 1: no room, return time not known; cooling down, no end reported; the usage request answered HTTP 429 (rate limited)")]
    [InlineData("2026-12-23T11:00:00Z", "claude 1: no room, return time not known; cooling down past its reported end 2026-12-23 11:00 UTC; the usage request answered HTTP 429 (rate limited)")]
    public void ACoolingAccount_HasNoRoomUntilTheProxysTime(string until, string expected)
    {
        Proxy.Account("c1", "claude", "{}", status: 429, coolingUntil: until);

        Assert.Equal(expected, _case.Line("claude 1:"));
    }

    [Theory]
    [Feature("dydo.usage"), IntegrationTest(typeof(DynaDocs.Commands.UsageCommand)), Contract("--json says of a cooldown what the text says: whether the account is cooling down, and the proxy's time only when it is")]
    [Trait("Job", "contract: DYD-3795 --json says of a cooldown what the text says: whether the account is cooling down, and the proxy's time only when it is")]
    [InlineData(true, "2026-12-23T14:30:00Z", "2026-12-23T14:30:00Z")]
    [InlineData(true, "", null)]
    [InlineData(true, "2026-12-23T11:00:00Z", "2026-12-23T11:00:00Z")]
    [InlineData(false, "2026-12-23T14:30:00Z", null)]
    public void Json_SaysOfACooldownWhatTheTextSays(bool cooling, string retryAfter, string? coolingUntil)
    {
        Proxy.Account("c1", "claude", UsageCase.Claude(40, "2026-12-26T12:00:00+00:00"), coolingUntil: retryAfter);
        if (!cooling)
            Proxy.NotCooling();

        var account = _case.Json().GetProperty("providers")[0].GetProperty("accounts")[0];

        Assert.Equal((cooling, coolingUntil), (account.GetProperty("cooling").GetBoolean(), account.GetProperty("coolingUntil").GetString()));
        Assert.Equal(cooling, _case.Line("claude 1:").Contains("cooling down", StringComparison.Ordinal));
    }
}
