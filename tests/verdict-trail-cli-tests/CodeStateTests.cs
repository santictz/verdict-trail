using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public sealed class CodeStateTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("verdict-trail-git-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task ChangesWithTrackedEditsAndWithTheContentOfUntrackedFiles()
    {
        await Git("init", "--quiet");
        Write("tracked.txt", "one");
        await Git("add", ".");
        await Git(
            "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false",
            "commit", "--quiet", "-m", "first");

        var clean = await Read();
        Write("tracked.txt", "two");
        var edited = await Read();
        Write("new.txt", "one");
        var untracked = await Read();
        Write("new.txt", "two");
        var untrackedEdited = await Read();

        Assert.False(clean.WorkingTreeDirty);
        Assert.True(edited.WorkingTreeDirty);
        Assert.Equal(40, clean.Commit.Length);
        Assert.Equal(4, new[] { clean, edited, untracked, untrackedEdited }.DistinctBy(state => state.TreeSha256).Count());
        Assert.Equal(untrackedEdited, await Read());
    }

    [Fact]
    public async Task RefusesARepositoryWithoutCommits()
    {
        await Git("init", "--quiet");

        await Assert.ThrowsAsync<ToolException>(Read);
    }

    // Run review 1
    [Fact]
    public async Task RefusesATrackedFolderReplacedByALinkThatLeavesTheRepository()
    {
        var outside = Directory.CreateTempSubdirectory("verdict-trail-outside-").FullName;
        try
        {
            await Git("init", "--quiet");
            Directory.CreateDirectory(Path.Combine(_root, "code"));
            Write("code/file.txt", "one");
            await Git("add", ".");
            await Git(
                "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false",
                "commit", "--quiet", "-m", "first");
            Directory.Delete(Path.Combine(_root, "code"), recursive: true);
            File.WriteAllText(Path.Combine(outside, "file.txt"), "one");
            Directory.CreateSymbolicLink(Path.Combine(_root, "code"), outside);

            await Assert.ThrowsAsync<InvalidInputException>(Read);
        }
        finally
        {
            Directory.Delete(outside, recursive: true);
        }
    }

    private Task<CodeState> Read() => CodeState.ReadAsync(new Repository(_root));

    private void Write(string name, string content) => File.WriteAllText(Path.Combine(_root, name), content);

    private async Task Git(params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("git", arguments, _root, TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
    }
}
