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

    // Run review 16
    [Fact]
    public async Task NamesANestedWorktreeInsteadOfCallingItASubmodule()
    {
        await CommitOneFile();
        await Git("worktree", "add", "--quiet", "inner", "-b", "inner-branch");

        var error = await Assert.ThrowsAsync<ToolException>(Read);

        Assert.Equal(ToolFailure.NestedCheckout, error.Failure);
        Assert.Equal("inner/", error.Subject);
        Assert.Contains("worktree", error.Message);
        Assert.DoesNotContain("submodule", error.Message);
        Assert.DoesNotContain(_root, error.Message);
    }

    // Run review 16
    [Fact]
    public async Task NamesANestedCloneToo()
    {
        await CommitOneFile();
        Directory.CreateDirectory(Path.Combine(_root, "inner"));
        await Git("init", "--quiet", "inner");

        var error = await Assert.ThrowsAsync<ToolException>(Read);

        Assert.Equal(ToolFailure.NestedCheckout, error.Failure);
        Assert.Equal("inner/", error.Subject);
        Assert.DoesNotContain("submodule", error.Message);
    }

    // Run review 16
    [Fact]
    public async Task StillNamesARealSubmodule()
    {
        using var source = new TemporaryRepository();
        source.Write("file.txt", "one");
        await source.CommitAllAsync();
        await CommitOneFile();
        await Git("-c", "protocol.file.allow=always", "submodule", "add", "--quiet", source.Root, "vendor/lib");

        var error = await Assert.ThrowsAsync<ToolException>(Read);

        Assert.Equal(ToolFailure.Submodule, error.Failure);
        Assert.Equal("vendor/lib", error.Subject);
        Assert.Contains("submodule", error.Message);
    }

    // Run review 16: ignoring the folder is the documented way out, and everything else is still hashed.
    [Fact]
    public async Task ANestedWorktreeListedInGitignoreNoLongerStopsTheCheck()
    {
        await CommitOneFile();
        await Git("worktree", "add", "--quiet", "inner", "-b", "inner-branch");
        Write(".gitignore", "inner/\n");

        var before = await Read();
        File.WriteAllText(Path.Combine(_root, "inner", "tracked.txt"), "changed inside the worktree");
        var afterNested = await Read();
        Write("tracked.txt", "changed outside");
        var afterOutside = await Read();

        Assert.Equal(before.TreeSha256, afterNested.TreeSha256);
        Assert.NotEqual(before.TreeSha256, afterOutside.TreeSha256);
    }

    // Run review 17
    [Fact]
    public async Task SaysThatGitCannotStart()
    {
        await CommitOneFile();

        var error = await Assert.ThrowsAsync<ToolException>(() =>
            CodeState.ReadAsync(new Repository(_root), Path.Combine(_root, "no-such-git")));

        Assert.Equal(ToolFailure.GitUnavailable, error.Failure);
    }

    // Run review 17. The subject names the query and the exit code, never Git's own words.
    [Fact]
    public async Task SaysWhichGitQueryFailedWithoutRepeatingItsOutput()
    {
        await CommitOneFile();
        var git = FakeGit("echo 'fatal: detected dubious ownership in /Users/someone/private token=ghp_NotARealToken' >&2; exit 128");

        var error = await Assert.ThrowsAsync<ToolException>(() => CodeState.ReadAsync(new Repository(_root), git));

        Assert.Equal(ToolFailure.GitFailed, error.Failure);
        Assert.Equal("git rev-parse (exit code 128)", error.Subject);
    }

    // Run review 17
    [Fact]
    public async Task SaysWhichGitQueryRanOutOfTime()
    {
        await CommitOneFile();
        var git = FakeGit("sleep 5");

        var error = await Assert.ThrowsAsync<ToolException>(() =>
            CodeState.ReadAsync(new Repository(_root), git, TimeSpan.FromMilliseconds(300)));

        Assert.Equal(ToolFailure.GitTimedOut, error.Failure);
        Assert.Equal("git rev-parse", error.Subject);
        Assert.Contains("did not finish", error.Message);
    }

    private string FakeGit(string body)
    {
        var path = Path.Combine(_root, "fake-git.sh");
        File.WriteAllText(path, $"#!/bin/sh\n{body}\n");
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The stand-in for Git is a shell script.");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }

    private async Task CommitOneFile()
    {
        await Git("init", "--quiet");
        Write("tracked.txt", "one");
        await Git("add", ".");
        await Git(
            "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false",
            "commit", "--quiet", "-m", "first");
    }

    private Task<CodeState> Read() => CodeState.ReadAsync(new Repository(_root));

    private void Write(string name, string content) => File.WriteAllText(Path.Combine(_root, name), content);

    // Without maintenance, which "git commit" can leave running while the test deletes the folder.
    private async Task Git(params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("git", ["-c", "maintenance.auto=false", .. arguments], _root, TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
    }
}
