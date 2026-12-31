namespace DynaDocs.Tests.Integration;

internal static class ReleasedEntryTexts
{
    public const string V1 = """
        This project uses **DynaDocs** for documentation and AI agent workflow management.
        Before starting any task, read [dydo/index.md](dydo/index.md) and follow the onboarding process.
        """;

    public const string V2_1 = """
        <!-- Describe the project here in 2-3 sentences: what it is, who it's for. -->

        This project's knowledge lives in [dydo/](dydo/index.md) — the docs are the source of
        truth. Read what bears on your task before acting.

        Work happens through skills. Whatever you're about to do, a skill most likely defines how it's done
        here — invoke it and follow it.
        """;

    public const string V2_2_4 = """
        <!-- Describe the project here in 2-3 sentences: what it is, who it's for. -->

        This project's knowledge lives in [dydo/](dydo/index.md) — the docs are the source of
        truth. Read what bears on your task before acting.

        Work happens through skills. Whatever you're about to do, a skill most likely defines how it's done
        here — invoke it and follow it.

        Practice kaizen: when a failure, correction, or workaround recurs, treat the pattern as evidence
        that the harness may need one small, durable improvement. Invoke the `self-improvement` skill to
        choose and route the smallest justified change without expanding the current task or silently
        changing policy.
        """;

    public const string V2_2_6 = """
        <!-- Describe the project here in 2-3 sentences: what it is, who it's for. -->

        This project's knowledge lives in [dydo/](dydo/index.md) — the docs are the source of
        truth. Read what bears on your task before acting.

        Work happens through skills. Whatever you're about to do, a skill most likely defines how it's done
        here — invoke it and follow it.

        When work touches dydo records, planning, roles, skills, or workflows, consult
        `dydo/reference/dydo-glossary.md` and treat defined terms as locked. For project-domain terms,
        consult `dydo/glossary.md`.

        Practice kaizen: when a failure, correction, or workaround recurs, treat the pattern as evidence
        that the harness may need one small, durable improvement. Invoke the `self-improvement` skill to
        choose and route the smallest justified change without expanding the current task or silently
        changing policy.
        """;

    public const string V3_0 = """
        Linear owns live work. Git and dydo own durable knowledge and evidence.
        [dydo/index.md](dydo/index.md) is the root of the documentation.

        ## Sort yourself

        - Opened or spawned with a role? Keep it: an officer holds its Project, Issue or board to the end; crew does its one job and returns.
        - Thinking with the human? Load `co-thinker`.
        - Load any other skill when the work needs it; each skill names the next.

        The human hands out the officer roles by name: an issue-captain by default, an admiral only when invoked.
        """;

    public const string V3_5Base = """
        Linear owns live work. Git and dydo own durable knowledge and evidence.
        [dydo/index.md](dydo/index.md) is the root of the documentation.

        ## Sort yourself

        - Opened or spawned with a role? Keep it: an officer holds its Project, ticket or board to the end; crew does its one job and returns.
        - Thinking with the human? Load `co-thinker`.
        - Load any other skill when the work needs it; each skill names the next.

        The human hands out the officer roles by name: a ticket-captain by default, an admiral only when invoked.
        """;

    public static string Generated(string title, string body, string newline) =>
        $"# {title}\n\n{body}".ReplaceLineEndings(newline);
}
