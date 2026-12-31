namespace DynaDocs.Tests.Integration;

using DynaDocs.Services;

internal static class PushedRepository
{
    public static void Create(string tree, string origin)
    {
        Directory.CreateDirectory(tree);
        Git(Path.GetDirectoryName(origin)!, "init", "--bare", "-b", "master", origin);
        Git(tree, "init", "-b", "feature");
        Git(tree, "config", "user.name", "Test");
        Git(tree, "config", "user.email", "test@example.com");
        Git(tree, "config", "commit.gpgsign", "false");
        File.AppendAllText(Path.Combine(tree, ".gitignore"), "\ndydo/_system/.local/\ndydo/agents/\n");
        File.WriteAllText(Path.Combine(tree, "readme.md"), "hello\n");
        Commit(tree, "seed");
        Git(tree, "remote", "add", "origin", origin);
        Git(tree, "push", "-u", "origin", "feature");
    }

    public static void AddTarget(string tree)
    {
        Git(tree, "update-ref", "refs/remotes/origin/target", "HEAD");
        Git(tree, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/target");
    }

    public static void Commit(string tree, string message)
    {
        Git(tree, "add", "-A");
        Git(tree, "commit", "-m", message);
    }

    public static GitResult Git(string directory, params string[] args)
    {
        var result = GitRunner.Run(directory, args);
        Assert.True(result.Ok, $"git {string.Join(' ', args)} failed: {result.Error}");
        return result;
    }
}
