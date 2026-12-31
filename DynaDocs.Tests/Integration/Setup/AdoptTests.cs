namespace DynaDocs.Tests.Integration.Setup;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class AdoptTests : SetupCaseBase
{
    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo adopt: sets dydoVersion to a release like 3.5.0 or 3.5.0-beta.3; a leading v is dropped")]
    [InlineData("3.5.0", "3.5.0")]
    [InlineData("v3.5.0", "3.5.0")]
    [InlineData("3.5.0-beta.3", "3.5.0-beta.3")]
    [Trait("Job", "contract: dydo-commands-core.md dydo adopt: sets dydoVersion to a release like 3.5.0 or 3.5.0-beta.3; a leading v is dropped")]
    public async Task Adopt_RecordsTheRelease(string argument, string recorded)
    {
        await InitAsync("none");

        var result = await DydoAsync("adopt", argument);

        result.AssertSuccess();
        Assert.Equal(recorded, (string?)Json("dydo.json")["dydoVersion"]);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo adopt: rewrites dydo.json the way --join does, keeping its text")]
    [Trait("Job", "contract: dydo-commands-core.md dydo adopt: rewrites dydo.json the way --join does, keeping its text")]
    public async Task Adopt_KeepsTheFilesText()
    {
        const string Original = "{\r\n  \"zeta\":   \"unknown, kept\",\r\n  \"version\": 1,\r\n  \"dydoVersion\": \"3.4.0\",\r\n  \"structure\": {\"root\": \"dydo\"}\r\n}\r\n";
        await InitAsync("none");
        WriteBytes("dydo.json", [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes(Original)]);

        (await DydoAsync("adopt", "3.5.0")).AssertSuccess();

        var bytes = Bytes("dydo.json");
        Assert.True(bytes.AsSpan().StartsWith((byte[])[0xEF, 0xBB, 0xBF]), "the byte-order mark was dropped");
        var text = System.Text.Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        Assert.Contains("\"zeta\":   \"unknown, kept\"", text);
        Assert.Contains("\"structure\": {\"root\": \"dydo\"}", text);
        Assert.Contains("\"dydoVersion\": \"3.5.0\"", text);
        Assert.True(text.IndexOf("\"zeta\"", StringComparison.Ordinal) < text.IndexOf("\"version\"", StringComparison.Ordinal), "key order changed");
        Assert.DoesNotMatch(@"(?<!\r)\n", text);
        Assert.EndsWith("}\r\n", text);
    }

    [Fact]
    [Feature("dydo.setup"), EndToEndTest, Trap("adopt rewrote a downstream project's dydo.json out of its encoding; a UTF-16 file stays UTF-16 with its mark")]
    [Trait("Job", "trap: DYD-392: adopt rewrote a downstream project's dydo.json out of its encoding; a UTF-16 file stays UTF-16 with its mark")]
    public async Task Adopt_KeepsAUtf16File()
    {
        await InitAsync("none");
        var text = """{ "version": 1, "dydoVersion": "3.4.0", "structure": { "root": "dydo" } }""";
        WriteBytes("dydo.json", [.. System.Text.Encoding.Unicode.GetPreamble(), .. System.Text.Encoding.Unicode.GetBytes(text)]);

        (await DydoAsync("adopt", "3.5.0")).AssertSuccess();

        var bytes = Bytes("dydo.json");
        Assert.True(bytes.AsSpan().StartsWith(System.Text.Encoding.Unicode.GetPreamble()), "the UTF-16 mark was dropped");
        Assert.Contains("\"dydoVersion\": \"3.5.0\"", System.Text.Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2));
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo adopt: a value that is not a release exits 2 and leaves dydo.json as it was")]
    [InlineData("latest")]
    [InlineData("3.5")]
    [InlineData("3.5.0.1")]
    [InlineData("")]
    [Trait("Job", "contract: dydo-commands-core.md dydo adopt: a value that is not a release exits 2 and leaves dydo.json as it was")]
    public async Task ANonRelease_ExitsTwo_AndLeavesTheFile(string argument)
    {
        await InitAsync("none");
        var before = Snapshot();

        var result = await DydoAsync("adopt", argument);

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}, expected 2\n{result.Stdout}\n{result.Stderr}");
        AssertUnchanged(before, result);
    }

    [Theory]
    [Feature("dydo.setup"), EndToEndTest, Contract("dydo-commands-core.md dydo adopt: a missing dydo.json, or one that does not parse, exits 2 and leaves the file as it was")]
    [InlineData(null)]
    [InlineData("{ \"version\": ")]
    [Trait("Job", "contract: dydo-commands-core.md dydo adopt: a missing dydo.json, or one that does not parse, exits 2 and leaves the file as it was")]
    public async Task AMissingOrUnparsableConfig_ExitsTwo(string? config)
    {
        if (config != null) WriteText("dydo.json", config);
        var before = Snapshot();

        var result = await DydoAsync("adopt", "3.5.0");

        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}, expected 2\n{result.Stdout}\n{result.Stderr}");
        AssertUnchanged(before, result);
    }
}
