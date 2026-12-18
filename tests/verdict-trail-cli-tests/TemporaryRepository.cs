using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>A throwaway folder that looks like a repository and holds the specs and fixtures.</summary>
public sealed class TemporaryRepository : IDisposable
{
    public TemporaryRepository()
    {
        Directory.CreateDirectory(Path.Combine(Root, ".git"));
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

    /// <summary>Turns the folder into a real Git repository with everything committed.</summary>
    public async Task CommitAllAsync()
    {
        await GitAsync("init", "--quiet");
        await GitAsync("add", "--all");
        await GitAsync(
            "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false",
            "commit", "--quiet", "--allow-empty", "-m", "test");
    }

    private async Task GitAsync(params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("git", arguments, Root, TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
    }

    public void Dispose() => Directory.Delete(Root, recursive: true);
}
