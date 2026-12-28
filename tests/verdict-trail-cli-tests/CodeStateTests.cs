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

    // NuGet tool 29: a file that nobody may look at is not one that went away. The message says how the system answers.
    [Theory]
    [InlineData("folder")]
    [InlineData("file and folder")]
    public async Task AClosedFolderIsNotAnEmptyOne(string closed)
    {
        await Git("init", "--quiet");
        Directory.CreateDirectory(Path.Combine(_root, "sealed"));
        Write("sealed/code.cs", "one");
        await Git("add", ".");
        await Git(
            "-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false",
            "commit", "--quiet", "-m", "first");
        var file = Path.Combine(_root, "sealed", "code.cs");
        // Everyone, by its number, because the name changes with the language.
        const string Everyone = "*S-1-1-0";
        string[][] close = !OperatingSystem.IsWindows() ? [["chmod", "000", "sealed"]]
            : closed == "folder" ? [["icacls", "sealed", "/deny", $"{Everyone}:(OI)(CI)(RX)"]]
            // The file first, because afterwards nobody gets to it. Then the folder does not answer for it either.
            : [["icacls", "sealed\\code.cs", "/deny", $"{Everyone}:(RX)"], ["icacls", "sealed", "/deny", $"{Everyone}:(RX)"]];
        string[][] open = !OperatingSystem.IsWindows() ? [["chmod", "700", "sealed"]]
            : [["icacls", "sealed", "/remove:d", Everyone], ["icacls", "sealed\\code.cs", "/remove:d", Everyone]];
        await RunAsync(close);
        try
        {
            var error = await Record.ExceptionAsync(Read);

            Assert.True(
                error is ToolException { Failure: ToolFailure.NoAccess, Subject: "sealed/code.cs" },
                $"State: {Said(error)}. Attributes: {Said(Record.Exception(() => File.GetAttributes(file)))}. "
                + $"Exists: {new FileInfo(file).Exists}. Folder: {Directory.Exists(file)}. Target: {new FileInfo(file).LinkTarget ?? "null"}. "
                + $"Content: {Said(Record.Exception(() => File.ReadAllBytes(file)))}.");
        }
        finally
        {
            await RunAsync(open);
        }

        static string Said(Exception? error) => error is null ? "no error" : $"{error.GetType().Name} {error.HResult:X8}";

        async Task RunAsync(string[][] commands)
        {
            foreach (var command in commands)
            {
                Assert.Equal(0, (await ChildProcess.RunAsync(command[0], command[1..], _root, TimeSpan.FromSeconds(30))).ExitCode);
            }
        }
    }

    // NuGet tool 29: not the same as what the person may not look at. Windows has no file with the last name.
    [Theory]
    [InlineData("missing")]
    [InlineData("missing/file.txt")]
    [InlineData("folder")]
    [InlineData("folder/file.txt")]
    [InlineData("folder/file.txt/below")]
    [InlineData("a<b")]
    public void WhereThereIsNoLinkThereIsNoTarget(string path)
    {
        Directory.CreateDirectory(Path.Combine(_root, "folder"));
        Write("folder/file.txt", "one");

        Assert.Null(SymbolicLink.TargetOf(Path.Combine(_root, path)));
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

    // NuGet tool 23 and 24: the moment between the question and the opening. The file goes away in it, alone or with its folder.
    private static ReadResult<byte[]> GoesAway(string path) => ExistingFile.Try(path, file =>
    {
        File.Delete(file);
        return File.ReadAllBytes(file);
    });

    [Fact]
    public void AReadingTellsAFileThatWentAwayFromOneThatWasNotThere()
    {
        var folder = Path.Combine(_root, "folder");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "file.txt");
        File.WriteAllText(path, "content");

        Assert.Equal("content"u8.ToArray(), ExistingFile.Read(path, "file").OrDeleted());
        var gone = GoesAway(path);
        Assert.True(gone.WentAway);
        Assert.Null(gone.OrDeleted());
        var absent = ExistingFile.Read(path, "file");
        Assert.False(absent.WentAway);
        Assert.Null(absent.OrDeleted());

        File.WriteAllText(path, "content");
        Assert.True(ExistingFile.Try(path, file =>
        {
            TestFolder.Delete(folder);
            return File.ReadAllBytes(file);
        }).WentAway);
    }

    // NuGet tool 29: these are not closed. There is no file, also when the text cannot be a path.
    [Theory]
    [InlineData("")]
    [InlineData("missing")]
    [InlineData("missing/file.txt")]
    [InlineData("file.txt/inside")]
    [InlineData("a\0b")]
    [InlineData("folder")]
    public void WhatIsNotAFileIsAbsent(string name)
    {
        File.WriteAllText(Path.Combine(_root, "file.txt"), "content");
        Directory.CreateDirectory(Path.Combine(_root, "folder"));
        var path = name.Length == 0 ? "" : Path.Combine(_root, name);

        var read = ExistingFile.Read(path, "file");

        Assert.False(ExistingFile.IsThere(path, "file"));
        Assert.False(read.WentAway);
        Assert.Null(read.OrDeleted());
    }

    // NuGet tool 23
    [Fact]
    public async Task AFileThatGoesAwayWhileItIsHashedCountsAsDeleted()
    {
        await CommitOneFile();
        var path = Path.Combine(_root, "extra");
        File.WriteAllText(path, "extra");

        var (files, wentAway, _) = CodeState.HashFiles(
            new Repository(_root), ["tracked.txt", "extra"], file => file == path ? GoesAway(file) : ExistingFile.Read(file, "file"));

        Assert.Equal("tracked.txt", Assert.Single(files).Key);
        Assert.Equal("extra", Assert.Single(wentAway));
    }

    // NuGet tool 24: both readings of a run.
    [Theory]
    [InlineData("hash")]
    [InlineData("comparison")]
    public async Task ARunStopsWhenAFileGoesAwayWhileItIsRead(string reading)
    {
        await CommitOneFile();
        var repository = new Repository(_root);

        var error = await Assert.ThrowsAsync<ToolException>(async () =>
        {
            if (reading == "hash") await RunCode.ReadStateAsync(repository, read: GoesAway);
            else await FilesOnDisk.ReadAsync(repository, new GitRunner(), GoesAway);
        });

        Assert.Contains("'tracked.txt'", error.Message);
        Assert.Equal(ToolFailure.CodeChanged, error.Failure);
    }

    // NuGet tool 24: what the reports of a run are read with.
    [Fact]
    public void AFileOfTheRepositoryThatGoesAwayIsNotOneThatWasNotThere()
    {
        File.WriteAllText(Path.Combine(_root, "report"), "content");
        var repository = new Repository(_root);

        Assert.True(repository.TryRead("report", GoesAway).WentAway);
        Assert.False(repository.TryRead("report").WentAway);
        var error = Assert.Throws<ToolException>(() => ReadResult<SourceFile>.Gone.OrStop("report"));
        Assert.Contains("'report'", error.Message);
    }

    // Weak tests 9 and NuGet tool 24: a problem of the manifest is never one of the options.
    [Fact]
    public void WeakTestsStopWhenTheirManifestGoesAwayWhileItIsRead()
    {
        File.WriteAllText(Path.Combine(_root, "dotnet-tools.json"), "{}");

        var error = Assert.Throws<ToolException>(() => WeakSetup.Manifest(new Repository(_root), "suite/suite.csproj", GoesAway));

        Assert.Contains("'dotnet-tools.json'", error.Message);
    }

    // NuGet tool 26: between the two states of a run, and between the hash and the comparison.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARunStopsWhenALinkAndAFileWithItsTargetTakeEachOthersPlace(bool linkFirst)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows asks for a permission to create links.");
        await CommitOneFile();
        var repository = new Repository(_root);
        var path = Path.Combine(_root, "Rule.cs");
        // The tree has changes before and after, so only the hash can tell.
        Put(linkFirst);
        var (before, diskBefore) = await RunCode.ReadAsync(repository, "git");

        File.Delete(path);
        Put(!linkFirst);
        var (after, diskAfter) = await RunCode.ReadAsync(repository, "git");

        Assert.NotEqual(before, after);
        Assert.Equal("Rule.cs", Assert.Single(before.PathsChangedIn(after)));
        foreach (var (state, disk) in new[] { (before, diskAfter), (after, diskBefore) })
        {
            var error = Assert.Throws<ToolException>(() => RunCode.RequireSame(state, disk));
            Assert.Contains("'Rule.cs'", error.Message);
            Assert.Equal(ToolFailure.CodeChanged, error.Failure);
        }

        void Put(bool link)
        {
            if (link) File.CreateSymbolicLink(path, "tracked.txt");
            else File.WriteAllText(path, "tracked.txt");
        }
    }

    // NuGet tool 24: without the file, the suite would run in another way.
    [Fact]
    public async Task SettingsOfTheSdkInAClosedFolderAreNotMissing()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The permissions are not the same on Windows.");
        var folder = Directory.CreateDirectory(Path.Combine(_root, "closed")).FullName;
        await File.WriteAllTextAsync(Path.Combine(folder, "global.json"), "{}", TestContext.Current.CancellationToken);
        await ChmodAsync("000");
        try
        {
            var error = Assert.Throws<ToolException>(() => TestSuite.CommandFor("suite.csproj", "suite.dll", folder, "results"));

            Assert.Equal((ToolFailure.NoAccess, "global.json"), (error.Failure, error.Subject));
        }
        finally
        {
            await ChmodAsync("700");
        }

        async Task ChmodAsync(string mode) =>
            Assert.Equal(0, (await ChildProcess.RunAsync("chmod", [mode, folder], _root, TimeSpan.FromSeconds(30))).ExitCode);
    }

    // NuGet tool 23
    [Fact]
    public void ARunStopsWhenTheSettingsOfTheSdkGoAwayWhileTheyAreRead()
    {
        File.WriteAllText(Path.Combine(_root, "global.json"), "{}");

        var error = Assert.Throws<ToolException>(() => TestSuite.CommandFor("suite.csproj", "suite.dll", _root, "results", path =>
            ExistingFile.Try(path, file =>
            {
                File.Delete(file);
                return File.ReadAllText(file);
            })));

        Assert.Contains("'global.json'", error.Message);
        Assert.Equal(ToolFailure.CodeChanged, error.Failure);
    }

    // NuGet tool 25
    [Fact]
    public void OneNameNeverLooksLikeTwo()
    {
        Assert.NotEqual(CodeChange.Of(["a", "b.cs"]).Message, CodeChange.Of(["a', 'b.cs"]).Message);
        // Nor like the text of its own escape.
        Assert.NotEqual(CodeChange.Of(["a'b"]).Message, CodeChange.Of([@"a\u0027b"]).Message);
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
