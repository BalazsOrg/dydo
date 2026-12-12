namespace DynaDocs.Tests.Survey;

using static DynaDocs.Tests.Map.LinearJson;

public sealed partial class SurveyBoardTests
{
    [Theory]
    [InlineData("Review round 2 following DYD-10", false, "unknown")]
    [InlineData("Review round 2 following DYD-10", true, "unknown")]
    [InlineData("Review DYD-1 round 2 following DYD-10", true, "FAIL DYD-5")]
    [Trait("Job", "trap: DYD-2590 a contextual title reference displaced the linked work and revived an old PASS")]
    public void TitleReferencesCannotReplaceTheLinkedReviewSubject(string title, bool sibling, string expected)
    {
        var feature = Parent("7", Labels("Feature:green"));
        var work = Issue("1", Started, parent: feature, labels: Labels("Bug:red", "should:orange"));
        var other = Issue("10", Started);
        var labels = Labels("Review:blue", "Ticket review:blue");
        var older = Issue("4", Done, parent: feature, labels: labels);
        var previous = Node(Details(older, attachments: Reviewer, comments: SignedPass()),
            Connection(Outgoing("a", "related", work)));
        var newer = Issue("5", Done, parent: sibling ? feature : "null", labels: labels)
            .Replace("Issue 5", title, StringComparison.Ordinal);
        var round = Node(Details(newer, "2026-02-03T00:00:00Z", Reviewer, Comment($"{Failure}\n{Signature}")),
            Connection(Outgoing("b", "related", work)));
        _linear.Serve(_ => IssuesPage(string.Join(",", Node(Details(work)), Node(Details(other)), previous, round)));

        var board = Board();
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected, board);
        Assert.DoesNotMatch(@"DYD-10 Issue 10[^\n]*review:", board);
    }

    [Theory]
    [InlineData("Example only: `sample\nBlocker: missing input.` (illustration only)")]
    [InlineData("Example only: ``sample\nBlocker: missing `input`.`` (illustration only)")]
    [InlineData("## Blocker")]
    [InlineData("Blocker:")]
    [InlineData("Blocker: `sample`")]
    [InlineData("Blocker: none")]
    [InlineData("## Blockers\n1. ...")]
    [Trait("Job", "trap: DYD-2590 hidden text and empty blocker markers cannot supply a finding")]
    public void FailureNeedsASubstantiveVisibleFinding(string example)
    {
        ServeReview(Comment($"## FAIL · Ticket review\n{example}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Theory]
    [InlineData("## PASS · Ticket review\n`example` " + Pass + "\n" + Signature)]
    [InlineData("## FAIL\nScope: `example` Ticket review\nBlocker: missing input.\n" + Signature)]
    [InlineData(Failure + "\n`example` t3-thread://local/reviewer")]
    [Trait("Job", "trap: DYD-2590 removing inline code must not manufacture a PASS line, scope or signature")]
    public void LiteralFragmentsCannotBeErasedToMakeARecord(string body)
    {
        ServeReview(Comment(body));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Theory]
    [InlineData("## Blocker\n1. Missing `input` in the command.")]
    [InlineData("**Blocker:** Missing `input` in the command.")]
    [InlineData("## Blockers\n1. **Missing** `input` in the command.")]
    [Trait("Job", "trap: DYD-2590 visible findings survive inline examples and Markdown emphasis")]
    public void VisibleMarkdownFindingsEstablishFailure(string finding)
    {
        ServeReview(Comment($"## FAIL · Ticket review\n{finding}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*FAIL DYD-2", Board());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-2568 a newer named Review without a matching edge leaves a stale PASS")]
    public void MissingOrInconsistentReviewLinkMakesTheNamedWorksVerdictUnknown(bool wrongSibling)
    {
        var work = Issue("1", Started);
        var other = Issue("10", Started);
        var older = Node(Details(Review("4"), attachments: Reviewer, comments: SignedPass()),
            relations: Connection(Outgoing("a", "related", work)));
        var newer = Review("5").Replace("Issue 5", "Review DYD-1 round 2", StringComparison.Ordinal);
        var round = Node(Details(newer, "2026-02-03T00:00:00Z", Reviewer, Comment($"{Failure}\n{Signature}")),
            inverseRelations: wrongSibling ? Connection(Incoming("b", "blocks", other)) : null);
        _linear.Serve(_ => IssuesPage(string.Join(",", Node(Details(work)), Node(Details(other)), older, round)));

        var board = Board();
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown", board);
        Assert.DoesNotContain("PASS", board);
        Assert.DoesNotContain("FAIL", board);
    }

    [Theory]
    [InlineData("Feature")]
    [InlineData("Review")]
    [Trait("Job", "contract: R17, FR31 and S17, only a root Review beside a should can give its verdict")]
    public void ParentTypeDistinguishesRootRoundsFromSeatsEvenOutsideBoardRows(string type)
    {
        var parent = Parent("7", Labels(type + ":green"));
        var work = Issue("1", Started, parent: parent, labels: Labels("Bug:red", "should:orange"));
        var done = Issue("2", Done, parent: parent, labels: Labels("Review:blue", "Ticket review:blue"));
        var active = Issue("3", Started, parent: parent, labels: Labels("Review:blue", "Ticket review:blue"));
        _linear.Serve(_ => IssuesPage(string.Join(",", Node(Details(work)),
            Node(Details(done, attachments: Reviewer, comments: SignedPass()), Connection(Outgoing("a", "related", work))),
            Node(Details(active), Connection(Outgoing("b", "related", work))))));

        var board = Board();
        Assert.DoesNotContain("DYD-7", board);
        if (type == "Feature")
        {
            Assert.Matches(@"DYD-1 Issue 1[^\n]*now: DYD-3 Issue 3[^\n]*PASS DYD-2", board);
        }
        else
        {
            Assert.DoesNotContain("PASS", board);
            Assert.DoesNotContain("now: DYD-3", board);
        }
        Assert.Matches(@"parent\s*\{[^{}]*\blabels\s*\(", Assert.Single(_linear.Calls).Query);
    }

    [Theory]
    [InlineData("project", true, "unknown")]
    [InlineData("sibling", true, "FAIL DYD-5")]
    [InlineData("seat", true, "PASS DYD-4")]
    [InlineData("project", false, "unknown")]
    [InlineData("sibling", false, "FAIL DYD-5")]
    [InlineData("seat", false, "PASS DYD-4")]
    [Trait("Job", "trap: DYD-2578 and DYD-2584 a misplaced root Review left an older PASS current, while seats give no verdict")]
    public void RoundRequiresSiblingPlacementAndSeatsDoNotDecide(string placement, bool named, string expected)
    {
        var feature = Parent("7", Labels("Feature:green"));
        var work = Issue("1", Started, parent: feature, labels: Labels("Bug:red", "should:orange"));
        var other = Issue("10", Started);
        var labels = Labels("Review:blue", "Ticket review:blue");
        var older = Issue("4", Done, parent: feature, labels: labels);
        var previous = Node(Details(older, attachments: Reviewer, comments: SignedPass()),
            Connection(Outgoing("a", "related", work)));
        var parent = placement switch
        {
            "sibling" => feature,
            "seat" => Parent("6", Labels("Review:blue")),
            _ => "null",
        };
        var newer = Issue("5", Done, parent: parent, labels: labels);
        var links = Outgoing("b", "related", work);
        if (named)
        {
            newer = newer.Replace("Issue 5", "Review DYD-1 round 2", StringComparison.Ordinal);
            links += "," + Outgoing("c", "related", other);
        }
        var round = Node(Details(newer, "2026-02-03T00:00:00Z", Reviewer, Comment($"{Failure}\n{Signature}")),
            Connection(links));
        _linear.Serve(_ => IssuesPage(string.Join(",", Node(Details(work)), Node(Details(other)), previous, round)));

        var board = Board();
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected, board);
        Assert.DoesNotMatch(@"DYD-10 Issue 10[^\n]*review:", board);
    }

    [Theory]
    [InlineData("## FAIL\n```markdown\nScope: Ticket review\n## Blockers\n1. Missing input.\n```\n" + Signature)]
    [InlineData("## FAIL · Ticket review\n~~~~ text\nBlocker: only an example.\n~~~~\n" + Signature)]
    [InlineData("## FAIL · Ticket review\n\n    Blocker: only an example.\n\n" + Signature)]
    [InlineData("## FAIL\n> Example\nScope: Ticket review\n\n## Blockers\n1. Missing input.\n" + Signature)]
    [InlineData("## PASS · Ticket review\n````\n" + Pass + "\n````\n" + Signature)]
    [InlineData("## PASS · Ticket review\nExample `sample\n" + Pass + "\nend`\n" + Signature)]
    [InlineData(Failure + "\n\n    " + Signature)]
    [InlineData(Failure + "\n\n> Example\n" + Signature)]
    [InlineData(Failure + "\n\n```\n" + Signature)]
    [InlineData("## FAIL · Ticket review\n## Blockers\n1. > Example only.\n\n" + Signature)]
    [InlineData("    ## FAIL · Ticket review\n\nBlocker: missing input.\n" + Signature)]
    [Trait("Job", "trap: DYD-2584 code and quoted examples supplied parts of a signed verdict")]
    public void MarkdownExamplesCannotSupplyVerdictEvidence(string body)
    {
        ServeReview(Comment(body));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2584 a literal signature cannot establish the Review holder")]
    public void IndentedHolderExampleCannotAttributeAVerdict()
    {
        var work = Issue("1", Started);
        var comments = Comment("    " + Signature, "2026-02-02T00:00:00Z") + "," + SignedPass();
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(Review("2"), comments: comments), Connection(Outgoing("a", "related", work)))));

        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Theory]
    [InlineData("## FAIL\nScope: Ticket review\n\n> Previous result\n\n```text\n" + Pass +
        "\n```\n\n## Blockers\n1. Missing `input` in the command.", "FAIL")]
    [InlineData("## PASS · Ticket review\n\n~~~text\nBlocker: example only.\n~~~\n\n" + Pass, "PASS")]
    [Trait("Job", "trap: DYD-2584 literal examples masked genuine root records in the same comment")]
    public void VerdictCanExplainItsFindingsWithExamples(string body, string expected)
    {
        ServeReview(Comment($"{body}\n\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("## FAIL · Leaf evidence check\nThe Ticket review verdict is still pending.", "unknown")]
    [InlineData("## FAIL\nThe Ticket review verdict is still pending.", "unknown")]
    [InlineData("## FAIL · Leaf evidence check\nScope: Ticket review", "unknown")]
    [InlineData("## FAIL · Leaf evidence check · round 2\nScope: Ticket review", "unknown")]
    [InlineData("## FAIL · Independent Ticket review · round 2", "FAIL")]
    [InlineData("## FAIL · Ticket review\nThe Leaf evidence check came first.", "FAIL")]
    [InlineData("Scope: Ticket review\n## FAIL", "FAIL")]
    [Trait("Job", "trap: DYD-2578 incidental prose supplied the wrong scope for a signed verdict")]
    public void VerdictScopeComesFromTheHeadingOrDeclaration(string evidence, string expected)
    {
        ServeReview(Comment($"{evidence}\n## Blockers\n1. Missing input.\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: " + expected + " DYD-2", Board());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("""{"nodes":[]}""")]
    [Trait("Job", "trap: DYD-2578 a partial parent label connection cannot exclude a Review seat")]
    public void IncompleteParentLabelsPreventAConfidentBoard(string labels)
    {
        var parent = Parent("7", labels);
        var work = Issue("1", Started, parent: parent);
        var review = Issue("2", Done, parent: parent, labels: Labels("Review:blue", "Ticket review:blue"));
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(review, attachments: Reviewer, comments: SignedPass()), Connection(Outgoing("a", "related", work)))));

        var (code, stdout, stderr) = DydoCli.Run("survey", "board", Project);
        Assert.True(code == 2, $"expected incomplete read, got exit {code}: {stdout}{stderr}");
        Assert.Empty(stdout);
        Assert.Contains("labels", stderr);
    }

    [Theory]
    [InlineData("## FAIL\nScope: Ticket review\nBlocker: missing input.")]
    [InlineData("FAIL · Independent Ticket review\nBlocker: missing input.")]
    [InlineData("FAIL — Ticket review\n\n## Blockers\n\n1. Missing input.\n2. Wrong output.")]
    [Trait("Job", "trap: DYD-2568 Markdown verdict headings and numbered blockers were missed in root FAIL records")]
    public void StructuredFailureLayoutsShowTheRootVerdict(string body)
    {
        ServeReview(Comment($"{body}\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*FAIL DYD-2", Board());
    }

    [Theory]
    [InlineData("## FAIL\n## Blockers\n1. Missing scope.")]
    [InlineData("FAIL · Independent Ticket review\n## Blockers\n## Shoulds\n1. Minor issue.")]
    [InlineData("## FAIL would require evidence\nScope: Ticket review\n## Blockers\n1. For example.")]
    [Trait("Job", "contract: R17 and Review resource, FAIL needs scope, verdict and a blocker")]
    public void AHeadingAloneCannotEstablishAFailure(string body)
    {
        ServeReview(Comment($"{body}\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown", Board());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2568 recording the same holder again erased a signed verdict")]
    public void LaterHolderRecordDoesNotEraseTheVerdict()
    {
        ServeReview(SignedPass() + "," + Comment(Signature, "2026-02-05T00:00:00Z"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*PASS DYD-2", Board());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2568 a linked Review with a late Type label looked like a second work ticket")]
    public void LinkedOnlyReviewIsClassifiedAcrossLabelPages()
    {
        var work = Issue("1", Started);
        var ten = string.Join(",", Enumerable.Range(1, 10).Select(n => $$"""{"name":"tag{{n}}","color":"red"}"""));
        var other = Issue("3", Done, project: InOther, labels: Connection(ten, more: true, cursor: "next"));
        var round = Node(Details(Review("2"), attachments: Reviewer, comments: SignedPass()),
            Connection(Outgoing("a", "related", work) + "," + Outgoing("b", "related", other)));
        var rest = Connection("""{"name":"Review","color":"blue"}""");
        _linear.Serve(call => call.Var("after") == "next" && call.Var("id") == "3"
            ? $$"""{"data":{"issue":{"labels":{{rest}} } } }"""
            : IssuesPage(Node(Details(work)) + "," + round));

        Assert.Matches(@"DYD-1 Issue 1[^\n]*PASS DYD-2", Board());
        Assert.Equal(2, _linear.Calls.Count);
    }
}
