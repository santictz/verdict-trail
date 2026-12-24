using System.Security.Cryptography;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>The acceptance checks of specs/agent-workflow/frozen-checks.md, with real Git repositories.</summary>
public sealed class GuardCommandTests : IAsyncLifetime
{
    private const string Test = "samples/Reservations.Api.Tests/AcceptanceTests.cs";

    private GuardScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await GuardScenario.CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario.Dispose();
        return ValueTask.CompletedTask;
    }

    // Frozen checks 1
    [Fact]
    public async Task ChangesInsideTheScopeCanBeVerified()
    {
        await _scenario.Stage("samples/Reservations.Api/Program.cs");
        await _scenario.Stage("samples/Reservations.Api/Rules/New.cs");
        await _scenario.Stage("samples/Reservations.Api/more.sql");
        await _scenario.Unstage("samples/Reservations.Api/schema.sql");
        await _scenario.Rename("samples/Reservations.Api/Old.cs", "samples/Reservations.Api/Renamed.cs");
        var candidate = await _scenario.Commit();
        await _scenario.Export();

        Assert.Equal(0, await _scenario.Guard(candidate));

        Assert.Contains(candidate, _scenario.Output);
        Assert.Empty(_scenario.Reasons);
        Assert.Empty(_scenario.Error);
    }

    // Frozen checks 2 and 12
    [Theory]
    [InlineData("specs/reservations/criteria.json")]
    [InlineData("specs/reservations/links.json")]
    [InlineData(Test)]
    [InlineData("src/verdict-trail-core/DecisionPolicy.cs")]
    [InlineData("samples/Reservations.Api.Tests/Faults/bin/Hidden.cs")]
    [InlineData("scripts/check.sh")]
    [InlineData(".github/workflows/ci.yml")]
    [InlineData(".gitignore")]
    [InlineData("Directory.Build.props")]
    [InlineData("global.json")]
    public async Task AChangeToWhatJudgesTheWorkNeedsAPerson(string path)
    {
        await _scenario.Stage(path);
        await _scenario.Stage("samples/Reservations.Api/Program.cs");

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal([$"checks-changed:{path}"], _scenario.Reasons);
    }

    // Frozen checks 3
    [Fact]
    public async Task NewAndDeletedFilesOutsideTheScopeAreReported()
    {
        await _scenario.Stage("samples/Directory.Build.targets");
        await _scenario.Unstage(Test);

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal(["checks-changed:samples/Directory.Build.targets", $"checks-changed:{Test}"], _scenario.Reasons);
    }

    // Frozen checks 3
    [Theory]
    [InlineData(Test, "src/Moved.cs", new[] { Test, "src/Moved.cs" })]
    [InlineData(Test, "samples/Reservations.Api/Moved.cs", new[] { Test })]
    [InlineData("samples/Reservations.Api/Old.cs", "samples/Reservations.Api.Tests/Old.cs", new[] { "samples/Reservations.Api.Tests/Old.cs" })]
    public async Task ARenameIsJudgedOnBothSides(string from, string to, string[] reported)
    {
        await _scenario.Rename(from, to);

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal(reported.Select(path => $"checks-changed:{path}"), _scenario.Reasons);
    }

    // Frozen checks 4
    [Theory]
    [InlineData("Reservations.Api.csproj", "100644")]
    [InlineData("Directory.Build.targets", "100644")]
    [InlineData("bin/New.cs", "100644")]
    [InlineData("obj/New.cs", "100644")]
    [InlineData("Sub/bin/New.cs", "100644")]
    [InlineData("Bin/New.cs", "100644")]
    [InlineData("New.cs", "100755")]
    [InlineData("Link.cs", "120000")]
    [InlineData("Module.cs", "160000")]
    public async Task SomeFilesInsideTheScopeStillNeedAPerson(string name, string mode)
    {
        await _scenario.Stage(GuardScenario.Allowed + name, mode: mode);

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal([$"checks-changed:{GuardScenario.Allowed}{name}"], _scenario.Reasons);
    }

    // Frozen checks 4
    [Fact]
    public async Task AModeChangeNeedsAPerson()
    {
        await _scenario.Stage("samples/Reservations.Api/Program.cs", "program", "100755");

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal(["checks-changed:samples/Reservations.Api/Program.cs"], _scenario.Reasons);
    }

    // Frozen checks 4: what the approved revision already had.
    [Theory]
    [InlineData("120000")]
    [InlineData("160000")]
    public async Task DeletingALinkOrASubmoduleNeedsAPerson(string mode)
    {
        await _scenario.Stage("samples/Reservations.Api/Entry.cs", mode: mode);
        await ApproveTheAgentsCommit();
        await _scenario.Unstage("samples/Reservations.Api/Entry.cs");

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal(["checks-changed:samples/Reservations.Api/Entry.cs"], _scenario.Reasons);
    }

    // Frozen checks 4 and 6
    [Fact]
    public async Task UnusualNamesNeedAPersonAndNeverLookTheSame()
    {
        string[] names = [@"a\012b", @"a\015b", @"a\033b", @"a\\b", @"a\\u000ab", @"a\376b", @"a\377b", @"a\342\200\213b"];
        foreach (var name in names)
        {
            await _scenario.Stage($"{GuardScenario.Allowed}{name}.cs");
        }

        Assert.Equal(1, await _scenario.JudgeStaged());

        Assert.Equal(
            new[] { @"a\u000ab", @"a\u000db", @"a\u001bb", @"a\\b", @"a\\u000ab", @"a\u200bb", @"a\xfeb", @"a\xffb" }
                .Select(name => $"checks-changed:{GuardScenario.Allowed}{name}.cs"),
            _scenario.Reasons);
    }

    // Frozen checks 5
    [Theory]
    [InlineData(Test)]
    [InlineData("samples/reservations.api/Program.cs")]
    public async Task ASimilarFolderIsNotInsideTheScope(string path)
    {
        await _scenario.Stage(path);

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal([$"checks-changed:{path}"], _scenario.Reasons);
    }

    // Frozen checks 6
    [Fact]
    public async Task EveryPathIsReportedInOrdinalOrder()
    {
        foreach (var path in new[] { "b.txt", "A.txt", "a.txt", "B.txt", "a/z.txt" })
        {
            await _scenario.Stage(path);
        }

        Assert.Equal(1, await _scenario.JudgeStaged());
        Assert.Equal(["A.txt", "B.txt", "a.txt", "a/z.txt", "b.txt"], _scenario.Reasons.Select(reason => reason["checks-changed:".Length..]));
    }

    // Frozen checks 7
    [Fact]
    public async Task ARestoredFileIsNotAChangeButItsEarlierCommitIs()
    {
        await _scenario.Stage(Test);
        var changed = await _scenario.Commit();
        await _scenario.Stage(Test, "tests");
        var restored = await _scenario.Commit();
        await _scenario.Export();

        Assert.Equal(0, await _scenario.Guard(restored));
        Assert.Equal(1, await _scenario.Guard(changed));
    }

    // Frozen checks 7
    [Fact]
    public async Task WorkThatDoesNotStartFromTheApprovedRevisionIsRefused()
    {
        var older = _scenario.Approved;
        await _scenario.Stage(Test);
        await ApproveTheAgentsCommit();
        await _scenario.Git(_scenario.Agent, "checkout", "--quiet", "--force", "-b", "separate", older);
        await _scenario.Stage("samples/Reservations.Api/Program.cs");
        var separate = await _scenario.Commit();
        await _scenario.Export("main", "separate");

        Assert.Equal(3, await _scenario.Guard(older));
        Assert.Contains("approved revision", _scenario.Error);
        Assert.Equal(3, await _scenario.Guard(separate));
        Assert.Contains("approved revision", _scenario.Error);
    }

    // Frozen checks 8
    [Theory]
    [InlineData("not json")]
    [InlineData("""{"schemaVersion":1}""")]
    [InlineData("""{"schemaVersion":2,"approvedRevision":"SHA","allowedPaths":["a/"]}""")]
    [InlineData("""{"schemaVersion":1,"approvedRevision":"SHA","allowedPaths":["a/"],"more":1}""")]
    [InlineData("""{"schemaVersion":1,"approvedRevision":"HEAD","allowedPaths":["a/"]}""")]
    [InlineData("""{"schemaVersion":1,"approvedRevision":"SHA","allowedPaths":[]}""")]
    [InlineData("""{"schemaVersion":1,"approvedRevision":"SHA","allowedPaths":[null]}""")]
    [InlineData("""{"schemaVersion":1,"approvedRevision":"SHA","allowedPaths":["SAMPLES/"]}""")]
    public async Task AnInvalidApprovalIsRefused(string content)
    {
        await _scenario.Export();
        await File.WriteAllTextAsync(_scenario.Approval, content.Replace("SHA", _scenario.Approved), TestContext.Current.CancellationToken);

        Assert.Equal(2, await _scenario.Guard(_scenario.Approved));
        Assert.StartsWith("approval: ", _scenario.Error);
    }

    // Frozen checks 8
    [Fact]
    public async Task ANameOrAnOptionIsNotARevision()
    {
        await _scenario.Export();
        foreach (var revision in new[] { "HEAD", "--all", _scenario.Approved[..12], new string('A', 40), _scenario.Approved + "0", _scenario.Approved + "\n" })
        {
            Assert.Equal(2, await _scenario.Guard(revision));
            Assert.Contains("--revision", _scenario.Error);
        }
    }

    // Frozen checks 8
    [Theory]
    [InlineData(null)]
    [InlineData("""{"schemaVersion":1,"protectedPaths":[]}""")]
    [InlineData("""{"schemaVersion":1,"protectedPaths":["src"]}""")]
    public async Task TheListOfProtectedPathsIsRequired(string? content)
    {
        const string list = "specs/agent-workflow/protected-paths.json";
        File.Delete(Path.Combine(_scenario.Judge, list));
        if (content is not null) _scenario.WriteInJudge(list, content);
        await _scenario.CommitJudgeAsync();
        _scenario.Approve();
        await _scenario.Git(_scenario.Agent, "pull", "--quiet");
        await _scenario.Export();

        Assert.Equal(2, await _scenario.Guard(_scenario.Approved));
        Assert.Contains("protected", _scenario.Error);
    }

    // Frozen checks 9
    [Fact]
    public async Task OnlyACommitInTheBundleCanBeJudged()
    {
        await _scenario.Git(_scenario.Agent, "tag", "-a", "v1", "-m", "tag");
        var tag = await _scenario.Git(_scenario.Agent, "rev-parse", "v1");
        var tree = await _scenario.Git(_scenario.Agent, "rev-parse", "HEAD^{tree}");
        await _scenario.Export("HEAD", "v1");

        Assert.Equal(0, await _scenario.Guard(_scenario.Approved));
        foreach (var revision in new[] { tag, tree, new string('a', 40) })
        {
            Assert.Equal(3, await _scenario.Guard(revision));
            Assert.Contains("not a commit in the bundle", _scenario.Error);
        }
    }

    // Frozen checks 9
    [Fact]
    public async Task ACandidateThatOnlyTheJudgeHasIsNotInTheBundle()
    {
        await _scenario.Export();
        await _scenario.Git(_scenario.Judge, "checkout", "--quiet", "-b", "other");
        await _scenario.Git(_scenario.Judge, "commit", "--quiet", "--allow-empty", "-m", "later");
        var onlyInJudge = await _scenario.Git(_scenario.Judge, "rev-parse", "HEAD");
        await _scenario.Git(_scenario.Judge, "checkout", "--quiet", "main");

        Assert.Equal(3, await _scenario.Guard(onlyInJudge));
        Assert.Contains("candidate is not a commit in the bundle", _scenario.Error);
        Assert.Equal(0, await _scenario.Guard(_scenario.Approved));

        // The same for the approved revision.
        await _scenario.Git(_scenario.Judge, "checkout", "--quiet", "other");
        await _scenario.AdoptJudge();
        Assert.Equal(3, await _scenario.Guard(_scenario.Approved));
        Assert.Contains("approved revision is not a commit in the bundle", _scenario.Error);
    }

    // Frozen checks 9
    [Fact]
    public async Task ACraftedOrIncompleteTreeIsRefused()
    {
        var blob = await _scenario.Git(_scenario.Agent, "rev-parse", "HEAD:samples/Reservations.Api/Program.cs");
        var inner = await Tree("100644 Evil.cs", blob);
        var dots = await CommitTree(await Tree("40000 ..", inner));
        await _scenario.Git(_scenario.Agent, "branch", "dots", dots);
        await _scenario.Export("HEAD", "dots");

        Assert.Equal(3, await _scenario.Guard(dots));
        Assert.Contains("git fsck", _scenario.Error);
        Assert.Equal(3, await _scenario.Guard(_scenario.Approved)); // The bundle is refused whole.
    }

    // Frozen checks 9: the judge has the file that the bundle lacks.
    [Fact]
    public async Task TheJudgeNeverCompletesABundle()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses a shell to write the bundle.");
        var blob = await _scenario.Git(_scenario.Agent, "rev-parse", "HEAD:samples/Reservations.Api/Program.cs");
        var objects = (await _scenario.Git(_scenario.Agent, "rev-list", "--objects", "--no-object-names", "HEAD")).Split('\n');
        Assert.Contains(blob, objects);
        var list = _scenario.PathOf("objects");
        await File.WriteAllLinesAsync(list, objects.Where(id => id != blob), TestContext.Current.CancellationToken);
        var script = $"{{ printf '# v2 git bundle\\n%s refs/heads/main\\n\\n' {_scenario.Approved}; git pack-objects --stdout -q < '{list}'; }} > '{_scenario.Bundle}'";
        var result = await ChildProcess.RunAsync("sh", ["-c", script], _scenario.Agent, TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);

        Assert.Equal(3, await _scenario.Guard(_scenario.Approved));
        Assert.Contains("git fsck", _scenario.Error);
    }

    // Frozen checks 9
    [Fact]
    public async Task ABundleThatIsNotCompleteOrNotABundleIsRefused()
    {
        await _scenario.Stage("samples/Reservations.Api/Program.cs");
        var candidate = await _scenario.Commit();
        await _scenario.Export($"{_scenario.Approved}..HEAD");
        Assert.Equal(3, await _scenario.Guard(candidate));
        Assert.Contains("git bundle", _scenario.Error);

        await _scenario.Export();
        var whole = await File.ReadAllBytesAsync(_scenario.Bundle, TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(_scenario.Bundle, whole[..^40], TestContext.Current.CancellationToken);
        Assert.Equal(3, await _scenario.Guard(candidate));
        Assert.Contains("git bundle", _scenario.Error);

        await File.WriteAllTextAsync(_scenario.Bundle, $"gitdir: {_scenario.Agent}/.git\n", TestContext.Current.CancellationToken);
        Assert.Equal(3, await _scenario.Guard(candidate));
        Assert.Contains("git bundle", _scenario.Error);
    }

    // Frozen checks 9
    [Theory]
    [InlineData("unstaged")]
    [InlineData("staged")]
    [InlineData("untracked")]
    [InlineData("revision")]
    public async Task AJudgeThatIsNotTheApprovedRevisionIsRefused(string change)
    {
        await _scenario.Export();
        switch (change)
        {
            case "revision":
                await _scenario.Git(_scenario.Judge, "commit", "--quiet", "--allow-empty", "-m", "later");
                break;
            case "untracked":
                await _scenario.Git(_scenario.Judge, "config", "status.showUntrackedFiles", "no");
                _scenario.WriteInJudge("src/New.cs", "new");
                break;
            default:
                _scenario.WriteInJudge("scripts/check.sh", "changed");
                if (change == "staged") await _scenario.Git(_scenario.Judge, "add", "--all");
                break;
        }

        Assert.Equal(3, await _scenario.Guard(_scenario.Approved));
        Assert.Contains("judge", _scenario.Error);
    }

    // Frozen checks 10
    [Fact]
    public async Task TheFilesMustBeOutsideTheJudge()
    {
        await _scenario.Export();
        Directory.CreateSymbolicLink(_scenario.PathOf("linked"), _scenario.Judge);
        var inside = Path.Combine(_scenario.Judge, ".git", "inside");
        File.Copy(_scenario.Approval, inside);
        File.CreateSymbolicLink(_scenario.PathOf("to-inside"), inside);
        string[] places = [inside, _scenario.PathOf("linked/.git/inside"), _scenario.PathOf("to-inside"), _scenario.PathOf("missing"), _scenario.Agent];

        foreach (var place in places)
        {
            Assert.Equal(2, await _scenario.Guard(_scenario.Approved, approval: place));
            Assert.Contains("--approval", _scenario.Error);
            Assert.Equal(2, await _scenario.Guard(_scenario.Approved, bundle: place));
            Assert.Contains("--bundle", _scenario.Error);
        }
    }

    // Frozen checks 10
    [Theory]
    [InlineData("link")]
    [InlineData("file")]
    public async Task TheJudgeNeedsItsOwnGitFolder(string kind)
    {
        await _scenario.Export();
        var git = Path.Combine(_scenario.Judge, ".git");
        var moved = _scenario.PathOf("moved");
        Directory.Move(git, moved);
        if (kind == "link") Directory.CreateSymbolicLink(git, moved);
        else await File.WriteAllTextAsync(git, $"gitdir: {moved}\n", TestContext.Current.CancellationToken);

        Assert.Equal(2, await _scenario.Guard(_scenario.Approved));
        Assert.Contains(".git", _scenario.Error);
    }

    // Frozen checks 11
    [Fact]
    public async Task NothingIsLeftBehindAndTheAgentsRepositoryIsNotNeeded()
    {
        await _scenario.Export();
        Directory.Move(_scenario.Agent, _scenario.PathOf("gone"));
        // A newer time makes Git want to refresh its index, which would be a write.
        File.SetLastWriteTimeUtc(Path.Combine(_scenario.Judge, "global.json"), DateTime.UtcNow.AddMinutes(-5));
        var before = Snapshot();

        Assert.Equal(0, await _scenario.Guard(_scenario.Approved));
        Assert.Equal(3, await _scenario.Guard(new string('a', 40)));

        Assert.Equal(before, Snapshot());
        Assert.Empty(Directory.GetDirectories(Path.GetTempPath(), "verdict-trail-guard-*"));
    }

    // Frozen checks 10: the judge itself is reached through a link.
    [Fact]
    public async Task AJudgeReachedThroughALinkIsStillTheSameFolder()
    {
        await _scenario.Export();
        Directory.CreateSymbolicLink(_scenario.PathOf("linked"), _scenario.Judge);
        var inside = Path.Combine(_scenario.Judge, ".git", "inside");
        File.Copy(_scenario.Bundle, inside);

        Assert.Equal(2, await _scenario.Guard(_scenario.Approved, bundle: inside, from: _scenario.PathOf("linked")));
        Assert.Contains("--bundle", _scenario.Error);
    }

    // Git sets GIT_DIR for the programs that its hooks start. It must not send guard to another repository.
    [Fact]
    public async Task VariablesOfAnotherRepositoryAreIgnored()
    {
        await _scenario.Stage(Test);
        var candidate = await _scenario.Commit();
        await _scenario.Export();

        var result = await RunAlone(candidate, "GIT_DIR", Path.Combine(_scenario.Agent, ".git"));

        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"checks-changed:{Test}", System.Text.Encoding.UTF8.GetString(result.Output));
    }

    // Frozen checks 9: the user's own Git settings must not relax the checks of the bundle.
    [Fact]
    public async Task TheSettingsOfTheUserDoNotRelaxTheChecks()
    {
        await File.WriteAllTextAsync(_scenario.PathOf(".gitconfig"),
            "[fsck]\n\thasDotdot = ignore\n[init]\n\tdefaultObjectFormat = sha256\n", TestContext.Current.CancellationToken);
        var blob = await _scenario.Git(_scenario.Agent, "rev-parse", "HEAD:samples/Reservations.Api/Program.cs");
        var up = await Tree("40000 ..", await Tree("40000 src", await Tree("100644 Evil.cs", blob)));
        var api = await Tree("40000 samples", await Tree("40000 Reservations.Api", await Tree("40000 ..", up)));
        var crafted = await CommitTree(api);
        await _scenario.Export();
        Assert.Equal(0, (await RunAlone(_scenario.Approved, "HOME", _scenario.PathOf("."))).ExitCode);

        await _scenario.Git(_scenario.Agent, "branch", "crafted", crafted);
        await _scenario.Export("HEAD", "crafted");
        var result = await RunAlone(crafted, "HOME", _scenario.PathOf("."));

        Assert.Equal(3, result.ExitCode);
        Assert.Contains("git fsck", System.Text.Encoding.UTF8.GetString(result.Error));
    }

    // Frozen checks 11: a file system monitor would write to the judge checkout, or run a program there.
    [Fact]
    public async Task TheJudgeNeverStartsAFileSystemMonitor()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The stand-in for the monitor is a shell script.");
        await _scenario.Export();
        var monitor = _scenario.PathOf("monitor.sh");
        await File.WriteAllTextAsync(monitor, $"#!/bin/sh\ntouch '{_scenario.PathOf("started")}'\nexit 1\n", TestContext.Current.CancellationToken);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(monitor, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        await _scenario.Git(_scenario.Judge, "config", "core.fsmonitor", monitor);
        await _scenario.Git(_scenario.Judge, "update-index", "--fsmonitor");
        File.Delete(_scenario.PathOf("started"));

        Assert.Equal(0, await _scenario.Guard(_scenario.Approved));
        Assert.False(File.Exists(_scenario.PathOf("started")));
    }

    // Frozen checks 9: a setting can hide a submodule at another commit.
    [Fact]
    public async Task AChangedSubmoduleIsAChangedJudge()
    {
        var submodule = Path.Combine(_scenario.Judge, "sub");
        Directory.CreateDirectory(submodule);
        await _scenario.Git(submodule, "init", "--quiet");
        await _scenario.Git(submodule, "commit", "--quiet", "--allow-empty", "-m", "first");
        await _scenario.CommitJudgeAsync();
        await _scenario.AdoptJudge();
        await _scenario.Export();
        await _scenario.Git(_scenario.Judge, "config", "diff.ignoreSubmodules", "all");
        await _scenario.Git(submodule, "commit", "--quiet", "--allow-empty", "-m", "second");

        Assert.Equal(3, await _scenario.Guard(_scenario.Approved));
        Assert.Contains("has changes", _scenario.Error);
    }

    // Frozen checks 10: ".." after a link starts from where the link leads.
    [Fact]
    public async Task AParentFolderIsTakenAfterFollowingTheLink()
    {
        await _scenario.Export();
        File.Copy(_scenario.Bundle, Path.Combine(_scenario.Judge, ".git", "candidate.bundle"));
        Directory.CreateSymbolicLink(_scenario.PathOf("into-judge"), Path.Combine(_scenario.Judge, ".git", "objects"));

        Assert.Equal(2, await _scenario.Guard(_scenario.Approved, bundle: _scenario.PathOf("into-judge") + "/../candidate.bundle"));
        Assert.Contains("outside", _scenario.Error);
    }

    // Frozen checks 10
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a\0b")]
    public async Task APathThatIsNotAPathIsRefused(string path)
    {
        await _scenario.Export();

        Assert.Equal(2, await _scenario.Guard(_scenario.Approved, approval: path));
        Assert.Contains("--approval", _scenario.Error);
        Assert.Equal(2, await _scenario.Guard(_scenario.Approved, bundle: path));
        Assert.Contains("--bundle", _scenario.Error);
    }

    // Frozen checks 10: such a path starts from the current drive or its current folder.
    [Fact]
    public async Task AWindowsPathWithoutItsDriveOrRootIsRefused()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Elsewhere every rooted path is complete.");
        await _scenario.Export();
        var inside = Path.Combine(_scenario.Judge, ".git", "inside");
        File.Copy(_scenario.Bundle, inside);

        foreach (var path in new[] { inside[2..], inside[..2] + @".git\inside" })
        {
            Assert.Equal(2, await _scenario.Guard(_scenario.Approved, bundle: path));
            Assert.Contains("must be a complete path or a relative one", _scenario.Error);
        }
    }

    // Frozen checks 10: macOS gives both spellings of an accent the same folder.
    [Fact]
    public async Task AnotherSpellingOfTheJudgeIsTheSameFolder()
    {
        Assert.SkipUnless(OperatingSystem.IsMacOS(), "Elsewhere they are two folders.");
        await _scenario.Export();
        File.Copy(_scenario.Bundle, Path.Combine(_scenario.Judge, ".git", "inside"));
        Directory.Move(_scenario.Judge, _scenario.PathOf("caf\u00e9"));

        Assert.Equal(2, await _scenario.Guard(
            _scenario.Approved, bundle: _scenario.PathOf("cafe\u0301/.git/inside"), from: _scenario.PathOf("caf\u00e9")));
        Assert.Contains("outside", _scenario.Error);
    }

    // Frozen checks 9: a judge with changes is refused before anything in it is read.
    [Theory]
    [InlineData(null)]
    [InlineData("not json")]
    public async Task AChangedListOfProtectedPathsIsAChangedJudge(string? content)
    {
        const string list = "specs/agent-workflow/protected-paths.json";
        await _scenario.Export();
        File.Delete(Path.Combine(_scenario.Judge, list));
        if (content is not null) _scenario.WriteInJudge(list, content);

        Assert.Equal(3, await _scenario.Guard(_scenario.Approved));
        Assert.Contains("judge", _scenario.Error);
    }

    // Frozen checks 13
    [Fact]
    public async Task UncommittedWorkChangesNothing()
    {
        await _scenario.Stage(Test);
        await _scenario.Export();
        Assert.Equal(0, await _scenario.Guard(_scenario.Approved));

        var candidate = await _scenario.Commit();
        await _scenario.Stage(Test, "tests");
        await _scenario.Export();
        Assert.Equal(1, await _scenario.Guard(candidate));
    }

    /// <summary>Runs the tool as its own process, with one environment variable changed.</summary>
    private Task<ProcessResult> RunAlone(string candidate, string variable, string value) => ChildProcess.RunAsync(
        "dotnet",
        [typeof(Application).Assembly.Location, "guard", "--approval", _scenario.Approval,
            "--bundle", _scenario.Bundle, "--revision", candidate],
        _scenario.Judge,
        TimeSpan.FromSeconds(60),
        new Dictionary<string, string?> { [variable] = value });

    private async Task ApproveTheAgentsCommit()
    {
        var approved = await _scenario.Commit();
        await _scenario.Git(_scenario.Judge, "pull", "--quiet", _scenario.Agent, "HEAD");
        await _scenario.Git(_scenario.Judge, "reset", "--quiet", "--hard", approved);
        await _scenario.AdoptJudge();
    }

    private async Task<string> Tree(string entry, string id)
    {
        var file = _scenario.PathOf("tree");
        await File.WriteAllBytesAsync(file, [.. System.Text.Encoding.ASCII.GetBytes(entry), 0, .. Convert.FromHexString(id)]);
        return await _scenario.Git(_scenario.Agent, "hash-object", "-w", "-t", "tree", "--literally", file);
    }

    private Task<string> CommitTree(string tree) =>
        _scenario.Git(_scenario.Agent, "commit-tree", tree, "-p", "HEAD", "-m", "crafted");

    private string[] Snapshot() =>
        [.. Directory.EnumerateFiles(_scenario.Judge, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => $"{file} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))}")];
}
