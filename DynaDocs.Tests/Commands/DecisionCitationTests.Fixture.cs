namespace DynaDocs.Tests.Commands;

public sealed partial class DecisionCitationTests
{
    private string Source(string name) =>
        Path.Combine(_root, name == "SKILL.md" ? "skills/engineering/acme-principles" : "manual/law/acme", name);

    private static string Named(string source) => source switch
    {
        "SKILL.md" => "skills/engineering/acme-principles/SKILL.md",
        "axioms.md" => "the document titled 'acme Axioms'",
        _ => "the document titled 'acme Retired Principles'",
    };

    private void Law(string name)
    {
        Write($"skills/engineering/{name}-principles/SKILL.md",
            $"---\nname: {name}-principles\n---\n\n# Principles\n\nSee `{name}-prose`, not `counter{name}-part`.\n\n```\n- [{name}-example](resources/{name}-example.md)\n```\n\n" +
            $"## Design\n\n- [{name}-design-simple](resources/{name}-design-simple.md) - When choosing. Prefer simplicity.\n");
        Write($"manual/law/{name}/axioms.md", Reference + $"# {name} Axioms\n\n## {name}-time\n\n- `{name}-listed`\n\n## Related\n");
        Write($"manual/law/{name}/retired.md", Reference + $"# {name} Retired Principles\n\n{Register}\n## Related\n");
    }

    private string Decide(string fields, string path = Record) =>
        Write("manual/" + path, $"---\narea: project\ntype: decision\nstatus: accepted\ndate: 2026-11-18\n{fields}\n---\n\n# Choice\n\napplies: acme-body\n");

    private string Write(string path, string content)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
        return file;
    }

    private string Check(string scope, int errors, int warnings, int files = 1)
    {
        var (code, output) = DydoCli.RunCombined("check", "--root", _root, scope);
        Assert.True(code == (errors > 0 ? 1 : 0), $"exit {code}\n{output}");
        Assert.Contains($"Found {errors} errors, {warnings} warnings in {files} files.", output);
        return output;
    }
}
