namespace DynaDocs.Tests.Usage;

using System.Text.Json;
using DynaDocs.Tests.Map;

/// <summary>
/// <c>dydo usage</c> as an agent runs it, against a fake proxy: which provider has room, when the rest
/// come back, and what it says when the proxy does not report something (DYD-1146, DR 065 §8, spec R14).
/// </summary>
[Collection("Integration")]
public sealed class UsageCommandTests : IDisposable
{
    // 2026-12-26 12:00 UTC, three days after the case's clock, as Codex and as Claude send it.
    private const string InThreeDays = "1798286400";
    private const string InThreeDaysIso = "2026-12-26T12:00:00+00:00";

    private readonly UsageCase _case = new();

    private FakeUsageProxy Proxy => _case.Proxy;

    public void Dispose() => _case.Dispose();

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, providers with room come first, then low (under 20%), then no room with the time it is back")]
    public void ProvidersAreListedByRoom_WithWhenTheRestComeBack()
    {
        Proxy.Account("c1", "claude", UsageCase.Claude(100, InThreeDaysIso))
            .Account("x1", "codex", UsageCase.Codex(81, InThreeDays))
            .Account("x2", "codex", UsageCase.Codex(40, InThreeDays));

        var (code, stdout, stderr) = _case.Run();

        Assert.Equal((0, ""), (code, stderr));
        Assert.Equal(
            """
            dydo usage 2026-12-23 12:00 UTC
            codex: room now
              codex 2: room now; weekly 60% left, resets 2026-12-26 12:00 UTC (in 3d); 5h quota not reported
              codex 1: low; weekly 19% left, resets 2026-12-26 12:00 UTC (in 3d); 5h quota not reported
            claude: no room, back 2026-12-26 12:00 UTC (in 3d)
              claude 1: no room, back 2026-12-26 12:00 UTC (in 3d); weekly 0% left, resets 2026-12-26 12:00 UTC (in 3d); 5h 90% left, resets 2026-12-23 15:00 UTC (in 3h)

            """.ReplaceLineEndings("\n"), stdout.ReplaceLineEndings("\n"));
    }

    // The whole rule, for both providers. The clock is 2026-12-23 12:00 UTC, the 5h window resets at
    // 15:00 and the week on 2026-12-26 12:00; "endless" is spent with no reset reported, "passed" is
    // spent with a reset already behind the clock.
    [Theory]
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
    [Trait("Job", "contract: DYD-1146 the provider line, and --json's backAt and notBefore for the provider, give the earliest of its accounts' times in that account's words; trap: DYD-3793 it said not known while one of its accounts proved a return")]
    [InlineData(NotBefore28, NotBefore26, "not before 2026-12-26 12:00 UTC (in 3d)", null, "2026-12-26T12:00:00Z")]
    [InlineData(Back28, NotBefore26, "not before 2026-12-26 12:00 UTC (in 3d)", null, "2026-12-26T12:00:00Z")]
    [InlineData(NotBefore28, Back26, "back 2026-12-26 12:00 UTC (in 3d)", "2026-12-26T12:00:00Z", null)]
    [InlineData(NotBefore26, Back26, "back 2026-12-26 12:00 UTC (in 3d)", "2026-12-26T12:00:00Z", null)]
    [InlineData(NotKnown, Back28, "back 2026-12-28 12:00 UTC (in 5d)", "2026-12-28T12:00:00Z", null)]
    [InlineData(NotKnown, NotBefore26, "return time not known", null, null)] // The first account may be back before the 26th.
    public void TheProviderLine_GivesTheEarliestTimeItsAccountsProve(string first, string second, string expected, string? backAt, string? notBefore)
    {
        Proxy.Account("c1", "claude", first).Account("c2", "claude", second);

        Assert.Equal($"claude: no room, {expected}", _case.Line("claude:"));
        var provider = _case.Json().GetProperty("providers")[0];
        Assert.Equal((backAt, notBefore), (provider.GetProperty("backAt").GetString(), provider.GetProperty("notBefore").GetString()));
    }

    [Theory]
    [Trait("Job", "contract: DYD-3785 a cooldown counts as one more block: with every window known the account is back when the last block ends, and a cooldown with no end proves no return")]
    [InlineData("open", "2026-12-23T14:30:00Z", "claude: no room, back 2026-12-23 14:30 UTC (in 2h 30m)")]
    [InlineData("spent", "2026-12-23T14:30:00Z", "claude: no room, back 2026-12-23 15:00 UTC (in 3h)")]
    [InlineData("spent", "2026-12-23T16:00:00Z", "claude: no room, back 2026-12-23 16:00 UTC (in 4h)")]
    [InlineData("spent", "", "claude: no room, not before 2026-12-23 15:00 UTC (in 3h)")]
    [InlineData("open", "", "claude: no room, return time not known")]
    [InlineData("open", "2026-12-23T11:00:00Z", "claude: no room, return time not known")] // A passed end is no return time.
    public void ACooldown_EndsTheReturnTimeWithTheLastBlock(string fiveHours, string until, string expected)
    {
        Proxy.Account("c1", "claude", UsageCase.Windows("claude", "open", fiveHours), coolingUntil: until);

        Assert.Equal(expected, _case.Line("claude:"));
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, expiring soon marks weekly quota that is left and resets within 24 hours")]
    [InlineData(40, "2026-12-24T11:00:00+00:00", true)]
    [InlineData(40, "2026-12-24T13:00:00+00:00", false)]
    [InlineData(100, "2026-12-24T11:00:00+00:00", false)]
    public void ExpiringSoon_IsQuotaLeftThatResetsWithinADay(double used, string reset, bool expected)
    {
        Proxy.Account("c1", "claude", UsageCase.Claude(used, reset));

        Assert.Equal(expected, _case.Line("claude 1:").Contains("expiring soon", StringComparison.Ordinal));
        Assert.Equal(expected, FirstAccount().GetProperty("expiringSoon").GetBoolean());
    }

    [Theory]
    [Trait("Job", "trap: LC-1421 reset_at -1 was read as a date in 1970; a reset the provider does not report is said to be missing, and the percentage it does report stays")]
    [InlineData("-1")]
    [InlineData("-1.0")]
    [InlineData("\"-1\"")]
    [InlineData("0")]
    [InlineData("null")]
    [InlineData("1e300")]
    [InlineData("\"15:00:00Z\"")]
    [InlineData("\"2026-12-26\"")]
    [InlineData("\"2026-12-26T12:00:00\"")]
    public void AResetThatIsNoTime_IsNeverShownAsADate(string reset)
    {
        Proxy.Account("x1", "codex", UsageCase.Codex(40, reset));

        Assert.Equal("codex 1: room now; weekly 60% left, no reset time reported; 5h quota not reported", _case.Line("codex 1:"));
        Assert.Equal(JsonValueKind.Null, FirstAccount().GetProperty("windows")[0].GetProperty("resetsAt").ValueKind);
    }

    [Theory]
    [Trait("Job", "contract: DYD-1146 a missing field is said to be missing, never filled in: no weekly number means the room is unknown")]
    [InlineData("claude", "{}")]
    [InlineData("claude", """{"seven_day":null,"five_hour":null}""")]
    [InlineData("claude", """{"seven_day":{"resets_at":"2026-12-26T12:00:00+00:00"}}""")]
    [InlineData("claude", """{"seven_day":{"utilization":-1,"resets_at":null}}""")]
    [InlineData("codex", """{"rate_limit":{"primary_window":{"limit_window_seconds":604800}}}""")]
    [InlineData("codex", """{"rate_limit":null}""")]
    [InlineData("codex", "[]")]
    [InlineData("codex", "not json")]
    public void AMissingField_LeavesTheRoomUnknown(string provider, string usage)
    {
        Proxy.Account("a1", provider, usage);

        var line = _case.Line($"{provider} 1:");

        Assert.StartsWith($"{provider} 1: unknown; ", line, StringComparison.Ordinal);
        Assert.DoesNotContain("% left", line, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Job", "contract: DYD-1146 a window whose reset has passed holds an outdated percentage, so its quota is unknown")]
    public void AResetThatHasPassed_DropsTheOldPercentage()
    {
        Proxy.Account("x1", "codex", UsageCase.Codex(100, "1797854400"));

        Assert.Equal("codex 1: unknown; weekly quota not reported since its reset 2026-12-21 12:00 UTC; 5h quota not reported", _case.Line("codex 1:"));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, an account whose usage request is refused is unknown and does not hide the others")]
    public void ARateLimitedUsageRequest_IsUnknown_AndTheOtherAccountStillCounts()
    {
        Proxy.Account("c1", "claude", "{}", status: 429)
            .Account("c2", "claude", UsageCase.Claude(40, InThreeDaysIso));

        Assert.Equal("claude 1: unknown; the usage request answered HTTP 429 (rate limited)", _case.Line("claude 1:"));
        Assert.Equal("claude: room now", _case.Line("claude:"));
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, an account the proxy is cooling down has no room; the cooldown's end is shown as that, and is no return time while the usage is not reported")]
    [InlineData("2026-12-23T14:30:00Z", "claude 1: no room, return time not known; cooling down until 2026-12-23 14:30 UTC (in 2h 30m); the usage request answered HTTP 429 (rate limited)")]
    [InlineData("2026-12-23T14:29:59.123456789Z", "claude 1: no room, return time not known; cooling down until 2026-12-23 14:29 UTC (in 2h 30m); the usage request answered HTTP 429 (rate limited)")]
    [InlineData("", "claude 1: no room, return time not known; cooling down, no end reported; the usage request answered HTTP 429 (rate limited)")]
    [InlineData("15:00:00Z", "claude 1: no room, return time not known; cooling down, no end reported; the usage request answered HTTP 429 (rate limited)")]
    [InlineData("2026-12-23T11:00:00Z", "claude 1: no room, return time not known; cooling down past its reported end 2026-12-23 11:00 UTC; the usage request answered HTTP 429 (rate limited)")] // trap: DYD-3794 it read as no end reported.
    public void ACoolingAccount_HasNoRoomUntilTheProxysTime(string until, string expected)
    {
        Proxy.Account("c1", "claude", "{}", status: 429, coolingUntil: until);

        Assert.Equal(expected, _case.Line("claude 1:"));
    }

    [Theory]
    [Trait("Job", "contract: DYD-3795 --json says of a cooldown what the text says: whether the account is cooling down, and the proxy's time only when it is")]
    [InlineData(true, "2026-12-23T14:30:00Z", "2026-12-23T14:30:00Z")]
    [InlineData(true, "", null)]
    [InlineData(true, "2026-12-23T11:00:00Z", "2026-12-23T11:00:00Z")] // A passed end stays, as the text shows it.
    [InlineData(false, "2026-12-23T14:30:00Z", null)] // The proxy gives a retry time for an account it is not cooling down.
    public void Json_SaysOfACooldownWhatTheTextSays(bool cooling, string retryAfter, string? coolingUntil)
    {
        Proxy.Account("c1", "claude", UsageCase.Claude(40, InThreeDaysIso), coolingUntil: retryAfter, unavailable: cooling);

        var account = FirstAccount();

        Assert.Equal((cooling, coolingUntil), (account.GetProperty("cooling").GetBoolean(), account.GetProperty("coolingUntil").GetString()));
        Assert.Equal(cooling, _case.Line("claude 1:").Contains("cooling down", StringComparison.Ordinal));
    }

    [Theory]
    [Trait("Job", "trap: DYD-3766 Codex said its limit was reached while the window that caused it was not reported, and the account read as having room")]
    [InlineData(""" "allowed":false,"limit_reached":true """, "no room, return time not known", "; the provider says its limit is reached")]
    [InlineData(""" "allowed":true,"limit_reached":true """, "no room, return time not known", "; the provider says its limit is reached")]
    [InlineData(""" "allowed":false """, "no room, return time not known", "; the provider says its limit is reached")]
    [InlineData(""" "allowed":true,"limit_reached":false """, "room now", "")]
    public void ALimitTheProviderReports_LeavesNoRoom_WithNoGuessedReturn(string flags, string state, string reason)
    {
        const string window = """{"used_percent":40,"limit_window_seconds":604800,"reset_at":1798286400}""";
        Proxy.Account("x1", "codex", $$$"""{"rate_limit":{{{{flags}}},"primary_window":{{{window}}}}}""");

        Assert.Equal($"codex 1: {state}; weekly 60% left, resets 2026-12-26 12:00 UTC (in 3d); 5h quota not reported{reason}", _case.Line("codex 1:"));
        Assert.Equal(JsonValueKind.Null, FirstAccount().GetProperty("backAt").ValueKind);
    }

    [Theory]
    [Trait("Job", "trap: DYD-3774 the proxy's retry time was shown as the return of an account whose provider reports a limit and no end to it")]
    [InlineData(null, "")]
    [InlineData("2026-12-23T14:30:00Z", "; cooling down until 2026-12-23 14:30 UTC (in 2h 30m)")]
    public void AReportedLimitWithNoEnd_HasNoReturnTime_WhateverTheProxysRetryTime(string? coolingUntil, string cooldown)
    {
        Proxy.Account("x1", "codex", """{"rate_limit":{"allowed":false,"primary_window":{"used_percent":40,"limit_window_seconds":604800,"reset_at":1798286400},"secondary_window":{"used_percent":40,"limit_window_seconds":18000,"reset_at":1798038000}}}""", coolingUntil: coolingUntil);

        Assert.Equal($"codex 1: no room, return time not known; weekly 60% left, resets 2026-12-26 12:00 UTC (in 3d); 5h 60% left, resets 2026-12-23 15:00 UTC (in 3h){cooldown}; the provider says its limit is reached", _case.Line("codex 1:"));
        Assert.Equal("codex: no room, return time not known", _case.Line("codex:"));
        Assert.Equal(JsonValueKind.Null, FirstAccount().GetProperty("backAt").ValueKind);
    }

    [Fact]
    [Trait("Job", "trap: DYD-3767 a 5h window reported without a week was taken for the week, so the account read as having room and as expiring soon")]
    public void AShortWindowAlone_IsNotTakenForTheWeek()
    {
        Proxy.Account("x1", "codex", """{"rate_limit":{"primary_window":{"used_percent":40,"limit_window_seconds":18000,"reset_at":1798038000}}}""");

        Assert.Equal(
            "codex 1: unknown; weekly quota not reported; 5h 60% left, resets 2026-12-23 15:00 UTC (in 3h)", _case.Line("codex 1:"));
        Assert.False(FirstAccount().GetProperty("expiringSoon").GetBoolean());
    }

    [Fact]
    [Trait("Job", "contract: DYD-1146 a slow answer ends at the time limit, is named, and does not hold up the other accounts")]
    public void ASlowAnswer_IsNamed_AndTheOthersAreShown()
    {
        _case.Timeout = TimeSpan.FromSeconds(3);
        Proxy.Account("c1", "claude", "{}", delay: TimeSpan.FromMinutes(5))
            .Account("x1", "codex", UsageCase.Codex(40, InThreeDays));

        var (code, stdout, _) = _case.Run();

        Assert.Equal(0, code);
        Assert.Contains("claude 1: unknown; no answer within 3 seconds", stdout, StringComparison.Ordinal);
        Assert.Contains("codex: room now", stdout, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, a proxy that is not running is said to be, exit 2, in text and in --json")]
    public void AProxyThatIsDown_IsSaidToBe()
    {
        _case.Port = FakeLinear.FreePort();

        var (code, stdout, stderr) = _case.Run();

        Assert.Equal((2, ""), (code, stdout));
        Assert.Contains($"CLIProxyAPI is not answering on 127.0.0.1:{_case.Port}", stderr, StringComparison.Ordinal);
        var json = _case.Json(code: 2);
        Assert.Contains("not answering", json.GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Empty(json.GetProperty("providers").EnumerateArray());
    }

    [Theory]
    [Trait("Job", "contract: DYD-1146 an unusable account list is an error, never an empty answer, and a refused key is not sent again")]
    [InlineData(401, """{"error":"invalid management key"}""", "refused the management key (HTTP 401)")]
    [InlineData(500, "", "answered HTTP 500")]
    [InlineData(200, "<html>", "unreadable account list")]
    [InlineData(200, "{}", "unreadable account list")]
    public void AnUnusableAccountList_IsAToolError_AfterOneCall(int status, string body, string message)
    {
        Proxy.Account("c1", "claude", "{}").ListAnswer = (status, body, null);

        var (code, stdout, stderr) = _case.Run();

        Assert.Equal((2, ""), (code, stdout));
        Assert.Contains(message, stderr, StringComparison.Ordinal);
        Assert.Single(Proxy.Calls);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo usage, disabled accounts are left out, and a provider dydo cannot read usage for is unknown and gets no call")]
    public void DisabledAccountsAreLeftOut_AndAnUnreadableProviderIsUnknown()
    {
        Proxy.Account("c1", "claude", UsageCase.Claude(1, InThreeDaysIso), disabled: true)
            .Account("g1", "gemini", "{}")
            .Listed(new { provider = "codex" });

        var (code, stdout, _) = _case.Run();

        Assert.Equal(0, code);
        Assert.DoesNotContain("claude", stdout, StringComparison.Ordinal);
        Assert.Contains("other 1: unknown; dydo reads no usage for this provider", stdout, StringComparison.Ordinal);
        Assert.Contains("codex 1: unknown; the proxy lists it without an auth_index", stdout, StringComparison.Ordinal);
        Assert.Single(Proxy.Calls);
    }

    private JsonElement FirstAccount() => _case.Json().GetProperty("providers")[0].GetProperty("accounts")[0];
}
