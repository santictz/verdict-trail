using System.Diagnostics;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public sealed class CodeStateTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("verdict-trail-git-").FullName;

    public void Dispose() => TestFolder.Delete(_root);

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

        var error = await Assert.ThrowsAsync<ToolException>(Read);

        Assert.Equal(ToolFailure.NoCommits, error.Failure);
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
            TestFolder.Delete(Path.Combine(_root, "code"));
            File.WriteAllText(Path.Combine(outside, "file.txt"), "one");
            Directory.CreateSymbolicLink(Path.Combine(_root, "code"), outside);

            await Assert.ThrowsAsync<InvalidInputException>(Read);
        }
        finally
        {
            TestFolder.Delete(outside);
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

    // NuGet tool 23. Windows does not let a file that is open go away, so there this cannot happen in the same way.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFileThatGoesAwayWhileItIsReadCountsAsDeleted(bool hash)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows does not delete or rename a file that is being read.");
        var repository = new Repository(_root);
        var (path, aside) = (Path.Combine(_root, "comes-and-goes.txt"), Path.Combine(_root, "aside.txt"));
        File.WriteAllText(aside, "content");
        using var end = new CancellationTokenSource();
        var toggling = Task.Run(() =>
        {
            while (!end.IsCancellationRequested)
            {
                File.Move(aside, path);
                File.Move(path, aside);
            }
        }, TestContext.Current.CancellationToken);

        var (there, gone, wentAway) = (0, 0, 0);
        var clock = Stopwatch.StartNew();
        try
        {
            // The hash also has to say which file went away, so it goes on until that was seen.
            for (var i = 0; i < 20_000 || (hash && wentAway == 0 && clock.Elapsed < TimeSpan.FromSeconds(60)); i++)
            {
                bool isThere;
                if (hash)
                {
                    var read = CodeState.HashFiles(repository, ["comes-and-goes.txt"]);
                    isThere = read.Files.Count > 0;
                    wentAway += read.WentAway.Count;
                    Assert.False(isThere && read.WentAway.Count > 0);
                }
                else
                {
                    isThere = repository.ReadIfExists("comes-and-goes.txt") is not null;
                }

                if (isThere) there++;
                else gone++;
            }
        }
        finally
        {
            await end.CancelAsync();
            await toggling;
        }

        // Otherwise nothing came and went, and the test shows nothing.
        Assert.True(there > 0 && gone > 0, $"There {there} times, gone {gone}.");
        if (hash) Assert.True(wentAway > 0, "No read said that the file went away.");
    }

    // NuGet tool 24: every reading of a run, as the commands use it. The folder that comes and goes has many files, so that a
    // reading soon finds one that is there and cannot be opened.
    [Theory]
    [InlineData("hash")]
    [InlineData("comparison")]
    public async Task ARunStopsWhenAFileGoesAwayWhileItIsRead(string reading)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows does not delete or rename a file that is being read.");
        var (folder, aside) = (Path.Combine(_root, "comes-and-goes"), Path.Combine(_root, ".git", "aside"));
        Directory.CreateDirectory(folder);
        for (var i = 0; i < 200; i++) File.WriteAllText(Path.Combine(folder, $"{i}.txt"), "content");
        await CommitOneFile();
        var repository = new Repository(_root);
        using var end = new CancellationTokenSource();
        var toggling = Task.Run(() =>
        {
            while (!end.IsCancellationRequested)
            {
                Directory.Move(folder, aside);
                Directory.Move(aside, folder);
            }
        }, TestContext.Current.CancellationToken);

        ToolException? stop = null;
        var clock = Stopwatch.StartNew();
        try
        {
            while (stop is null && clock.Elapsed < TimeSpan.FromSeconds(30))
            {
                try
                {
                    if (reading == "hash") await RunCode.ReadStateAsync(repository);
                    else await FilesOnDisk.ReadAsync(repository, new GitRunner());
                }
                catch (ToolException exception)
                {
                    stop = exception;
                }
            }
        }
        finally
        {
            await end.CancelAsync();
            await toggling;
        }

        Assert.NotNull(stop);
        Assert.Contains("'comes-and-goes/", stop.Message);
    }

    // NuGet tool 24: the tests above show when a state has one.
    [Fact]
    public async Task ARunDoesNotUseAStateWithAFileThatWentAway()
    {
        await CommitOneFile();
        var state = await Read();
        RunCode.RequireWhole(state);

        var error = Assert.Throws<ToolException>(() => RunCode.RequireWhole(state with { WentAway = ["gone.txt"] }));

        Assert.Contains("'gone.txt'", error.Message);
    }

    // NuGet tool 24
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFileThatGoesAwayBeforeItsCopyIsAChange(bool link)
    {
        if (link) Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows asks for a permission to create links.");
        await CommitOneFile();
        var path = Path.Combine(_root, "extra");
        if (link) File.CreateSymbolicLink(path, "tracked.txt");
        else File.WriteAllText(path, "extra");
        var disk = await FilesOnDisk.ReadAsync(new Repository(_root), new GitRunner());
        File.Delete(path);
        using var target = new TemporaryRepository();

        var error = Assert.Throws<ToolException>(() => { disk.CopyTo(target.Root, disk.Files["extra"]); });

        Assert.Contains("'extra'", error.Message);
        Assert.DoesNotContain(_root, error.Message);
    }

    private string FakeGit(string body) =>
        TestFiles.WriteProgram(Path.Combine(_root, "fake-git.sh"), $"#!/bin/sh\n{body}\n");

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
