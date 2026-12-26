using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// A throwaway repository with one empty commit and, not yet added, the specs and fixtures. It ignores what a run writes, as
/// the tool asks, but not in a file of its own.
/// </summary>
public sealed class TemporaryRepository : IDisposable
{
    public TemporaryRepository()
    {
        Directory.CreateDirectory(Root);
        CommitNothingAsync().GetAwaiter().GetResult();
        foreach (var folder in new[] { "specs", "fixtures" })
        {
            var source = Path.Combine(AppContext.BaseDirectory, folder);
            foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                Write(Path.GetRelativePath(AppContext.BaseDirectory, file), File.ReadAllText(file));
            }
        }
    }

    public string Root { get; } = Path.Combine(Path.GetTempPath(), $"verdict-trail-cli-{Guid.NewGuid():N}");

    public void Write(string relativePath, string content)
    {
        var path = Path.Combine(Root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public async Task CommitAllAsync()
    {
        await GitAsync("add", "--all");
        await CommitAsync();
    }

    /// <summary>Without maintenance, which "git commit" can leave running while the test deletes the folder.</summary>
    public async Task GitAsync(params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("git", ["-c", "maintenance.auto=false", .. arguments], Root, TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
    }

    private async Task CommitNothingAsync()
    {
        await GitAsync("init", "--quiet");
        Write(".git/info/exclude", "/artifacts/\nbin/\nobj/\n");
        await CommitAsync();
    }

    private Task CommitAsync() => GitAsync(
        "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false",
        "commit", "--quiet", "--allow-empty", "-m", "test");

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
