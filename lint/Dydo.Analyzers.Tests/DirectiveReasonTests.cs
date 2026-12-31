namespace Dydo.Analyzers.Tests;

using Dytest.TestTags;

public sealed class DirectiveReasonTests
{
    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("a tool directive with no reason fails, its content otherwise clean")]
    [Trait("Job", "contract: DYD-2458 - a tool directive with no reason fails, its content otherwise clean")]
    [InlineData("#pragma warning disable CS0618\nclass C { }", 1)]
    [InlineData("#pragma warning restore CS0618\nclass C { }", 1)]
    [InlineData("#pragma warning disable\nclass C { }", 1)]
    [InlineData("#pragma warning disable CS0618, CS0612\nclass C { }", 1)]
    [InlineData("class C { void M() {\n#pragma warning disable CS0168\nint unused;\n} }", 2)]
    [InlineData("class C { }\n#pragma warning restore CS0618", 2)]
    [InlineData("// ReSharper disable once UnusedMember.Local\nclass C { }", 1)]
    [InlineData("// ReSharper restore All\nclass C { }", 1)]
    public async Task A_directive_without_a_reason_fails(string source, int line)
    {
        await Analysis.AssertFails(source, "reason", line);
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("a reason is at least one word with a letter, on the directive's own line, after the separator")]
    [Trait("Job", "contract: DYD-2458 - a reason is at least one word with a letter, on the directive's own line, after the separator")]
    [InlineData("#pragma warning disable CS0618 //\nclass C { }")]
    [InlineData("#pragma warning disable CS0618 //:\nclass C { }")]
    [InlineData("#pragma warning disable CS0618 // .\nclass C { }")]
    [InlineData("#pragma warning disable CS0618 // 42\nclass C { }")]
    [InlineData("#pragma warning disable CS0618 /* Vendor shim. */\nclass C { }")]
    [InlineData("// ReSharper disable All --\nclass C { }")]
    [InlineData("// ReSharper disable All -- .\nclass C { }")]
    [InlineData("// ReSharper disable All // Vendor shim.\nclass C { }")]
    [InlineData("// ReSharper disable All Vendor shim.\nclass C { }")]
    [InlineData("#pragma warning disable CS0618 // {U+1F600}\nclass C { }")]
    [InlineData("#pragma warning disable CS0618 // {U+1D7D8}\nclass C { }")]
    [InlineData("// ReSharper disable All -- {U+1F600}\nclass C { }")]
    public async Task A_reason_that_is_not_a_word_after_the_separator_fails(string source)
    {
        await Analysis.AssertFails(source.Replace("{U+1F600}", "\U0001F600").Replace("{U+1D7D8}", "\U0001D7D8"), "reason");
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("a tool directive with a one-line reason after its separator passes")]
    [Trait("Job", "contract: DYD-2458 - a tool directive with a one-line reason after its separator passes")]
    [InlineData("#pragma warning disable CS0618 // Vendor shim.\nclass C { }")]
    [InlineData("#pragma warning restore CS0618 // IE\nclass C { }")]
    [InlineData("#pragma warning disable // Vendor shim.\nclass C { }\n#pragma warning restore // Vendor shim ends.")]
    [InlineData("class C { void M() {\n#pragma warning disable CS0168 // Fixture keeps the local.\nint unused;\n#pragma warning restore CS0168 // Fixture ends here.\n} }")]
    [InlineData("// ReSharper disable once UnusedMember.Local -- the vendor shim reads it\nclass C { }")]
    [InlineData("// ReSharper restore All -- the vendor shim ends\nclass C { }")]
    [InlineData("// ReSharper disable All --- IE\nclass C { }")]
    [InlineData("#pragma warning disable CS0618 // {U+20BB7}\nclass C { }")]
    [InlineData("// ReSharper disable All -- {U+20BB7}\nclass C { }")]
    public async Task A_directive_with_a_reason_passes(string source)
    {
        await Analysis.AssertPasses(source.Replace("{U+20BB7}", "\U00020BB7"));
    }

    [Theory]
    [Feature("dydo.analyzers"), IntegrationTest(typeof(CommentFormAnalyzer)), Contract("DR 074 §7 - a content ban still fails when the reason is valid")]
    [Trait("Job", "contract: DYD-2458 and DR 074 §7 - a content ban still fails when the reason is valid")]
    [InlineData("#pragma warning disable CS0618 // Vendor shim in src/a.cs.\nclass C { }", "path")]
    [InlineData("#pragma warning restore CS0618 // Since ab05c7f.\nclass C { }", "hash")]
    [InlineData("// ReSharper disable once UnusedMember.Local -- the new vendor shim\nclass C { }", "time-word")]
    [InlineData("// ReSharper disable once UnusedMember.Local -- read Name.cs:42 first\nclass C { }", "file-line")]
    public async Task A_content_ban_fails_beside_a_valid_reason(string source, string reason)
    {
        await Analysis.AssertFails(source, reason);
    }
}
