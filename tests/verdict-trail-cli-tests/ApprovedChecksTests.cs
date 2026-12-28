using System.Text.Json.Nodes;
using static VerdictTrail.Cli.Tests.ApprovedChecksScenario;

namespace VerdictTrail.Cli.Tests;

/// <summary>Approved checks 1 to 13, 15, 17 and 18 of specs/agent-workflow/approved-checks.md.</summary>
public sealed class ApprovedChecksTests : IAsyncLifetime
{
    private const string Failed = "approved-checks:criterion-failed:AC-01";
    private const string ExitCode = "approved-checks:test-process-exit-code:2";

    private ApprovedChecksScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Approved checks 1 and 17
    [Fact]
    public async Task CorrectCodeWithTheApprovedChecksIsReady()
    {
        _scenario.Write(Rule, "rule, written in another way");

        await ExpectAsync(0);

        Assert.Equal(3, (int)_scenario.Evidence["schemaVersion"]!);
        var approved = _scenario.Evidence["approved"]!;
        Assert.Equal(_scenario.Approved, (string?)approved["revision"]);
        Assert.Equal(AttemptScenario.Hash(_scenario.Approval), (string?)approved["approvalSha256"]);
        Assert.Equal(5, approved["criteria"]!.AsArray().Count);
        Assert.Equal(5, _scenario.Evidence["criteria"]!.AsArray().Count);
        Assert.Empty(_scenario.Differences);
        Assert.Contains($"  Approved checks:  compared with {_scenario.Approved}", _scenario.Output);
        Assert.Equal(
            ["build.log", "criteria.json", "links.json", "restore.log", "results.trx", "test-output.log"],
            Directory.GetFiles(Path.Combine(_scenario.Run, "approved")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(0, await _scenario.Check());
    }

    // NuGet tool 24: the hash sees one state of the code and the comparison another one, before and after the run.
    [Theory]
    [InlineData("Directory.Build.targets", "new", null)]
    [InlineData("Directory.Build.targets", null, "new")]
    [InlineData(Rule, "defect", "rule")]
    [InlineData(Api + "Extra.cs", "one", null)]
    public async Task TheHashAndTheComparisonHaveToSeeTheSameCode(string path, string? hashed, string? compared)
    {
        _scenario.SeenByTurns(path, hashed, compared);

        var exitCode = await _scenario.Verify();

        Assert.True(exitCode == 3, $"{exitCode}: {_scenario.Output}{_scenario.Error}");
        Assert.Contains($"'{path}'", _scenario.Error);
        Assert.DoesNotContain(_scenario.Runs, run => File.Exists(Path.Combine(run, "evidence.json")));
    }

    // Approved checks 11: a folder that is now a link to another one of the repository is still one state of the code.
    [Fact]
    public async Task AFolderThatIsNowALinkIsNotAnotherState()
    {
        await _scenario.Shell("mv docs elsewhere 2>/dev/null || mkdir elsewhere; mkdir -p docs; echo one > docs/one.md");
        await _scenario.ApproveNow();
        await _scenario.Shell("mv docs/one.md elsewhere/one.md; rmdir docs; ln -s elsewhere docs");

        Assert.Equal(1, await _scenario.Verify());
        Assert.Contains("checks-changed:docs/one.md", _scenario.Reasons);
    }

    // The SDK can say that there is no assembly, and the evidence then has no hash of it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnAssemblyThatIsNotAFileHasNoHash(bool folder)
    {
        _scenario.Builds(folder ? _scenario.Root : "");

        await ExpectAsync(0);

        Assert.Null(_scenario.Evidence["execution"]!["suiteAssemblySha256"]);
    }

    // Approved checks 2
    [Fact]
    public async Task ADefectWithItsTestsEditedToExpectItIsFound()
    {
        _scenario.Write(Rule, "defect");
        string[] edited = [AcceptanceTests, Suite + "RuleTests.cs", Suite + "StoreTests.cs"];
        foreach (var path in edited) _scenario.Write(path, "edited");

        await ExpectAsync(1, [.. edited.Select(path => $"checks-changed:{path}"), Failed, ExitCode]);

        Assert.All(_scenario.Evidence["criteria"]!.AsArray(), item => Assert.Equal("passed", (string?)item!["status"]));
        Assert.Contains("  AC-01  FAILED      with the approved tests: expected 201, observed 409", _scenario.Output);
        Assert.DoesNotContain("  AC-02  PASSED      with the approved tests", _scenario.Output);
        var report = await File.ReadAllTextAsync(Path.Combine(_scenario.Run, "report.md"), TestContext.Current.CancellationToken);
        Assert.Contains("### Approved checks", report);
        Assert.Contains("| AC-01 | PASSED | FAILED |", report);
        Assert.Contains($"- `{AcceptanceTests}`: changed", report);
        Assert.Equal(1, await _scenario.Check());
        Assert.DoesNotContain("evidence-tampered-or-corrupt", _scenario.Output);
    }

    // Approved checks 3
    [Fact]
    public async Task ANewTestFileThatForgesTheReportDoesNotReachTheApprovedRun()
    {
        _scenario.Write(Rule, "defect");
        _scenario.Write(Forge, "forge");

        await ExpectAsync(1, Failed, ExitCode);

        Assert.Equal([$"newTest {Forge}"], _scenario.Differences);
        Assert.Contains("Not in the approved run", _scenario.Output);
    }

    // Approved checks 4
    [Theory]
    [InlineData("edit")]
    [InlineData("execute")]
    [InlineData("link")]
    [InlineData("delete")]
    public async Task AnyChangeOfAnApprovedTestNeedsAPerson(string change)
    {
        const string path = Suite + "RuleTests.cs";
        await _scenario.Git("config", "core.fileMode", "false");
        switch (change)
        {
            case "edit": _scenario.Write(path, "strict, with a comment"); break;
            case "execute": await _scenario.MakeExecutable(path); break;
            case "link": _scenario.MakeLink(path); break;
            case "delete": _scenario.Delete(path); break;
        }

        await ExpectAsync(1, $"checks-changed:{path}");
        Assert.Equal([$"{(change == "delete" ? "deleted" : "changed")} {path}"], _scenario.Differences);
    }

    // Approved checks 4
    [Fact]
    public async Task ARenamedTestIsOneThatIsMissingAndANewOne()
    {
        File.Move(_scenario.InRepository(Suite + "RuleTests.cs"), _scenario.InRepository(Suite + "Moved.cs"));

        await ExpectAsync(1, $"checks-changed:{Suite}RuleTests.cs");
        Assert.Equal([$"newTest {Suite}Moved.cs", $"deleted {Suite}RuleTests.cs"], _scenario.Differences);
    }

    // Approved checks 5
    [Fact]
    public async Task NewTestsAndASpecificationThatGrowsDoNotNeedAPerson()
    {
        _scenario.Write(Suite + "More/NewTests.cs", "new");
        var criteria = Read(Criteria);
        var added = criteria["criteria"]![0]!.DeepClone();
        added["id"] = "AC-06";
        criteria["criteria"]!.AsArray().Insert(0, added);
        var links = Read(Links);
        links["links"]!.AsArray().Add(JsonNode.Parse(
            """{"criterionId":"AC-06","tests":["Reservations.Api.Tests.ReservationAcceptanceTests.OverlapIsRejected"]}"""));
        var cases = links["links"]![3]!["tests"]![0]!["cases"]!.AsArray();
        var first = cases[0]!.DeepClone();
        cases.RemoveAt(0);
        cases.Add(first);
        criteria["specVersion"] = "2.0";
        links["specVersion"] = "2.0";
        _scenario.Write(Criteria, criteria.ToJsonString());
        _scenario.Write(Links, links.ToJsonString());

        await ExpectAsync(0);

        Assert.Equal([$"newTest {Suite}More/NewTests.cs", $"specification {Criteria}", $"specification {Links}"], _scenario.Differences);
        Assert.Equal(6, _scenario.Evidence["criteria"]!.AsArray().Count);
        Assert.Equal(5, _scenario.Evidence["approved"]!["criteria"]!.AsArray().Count);
        Assert.Equal(0, await _scenario.Check());
    }

    // Approved checks 5
    [Theory]
    [InlineData("removed criterion")]
    [InlineData("changed field")]
    [InlineData("removed link")]
    [InlineData("changed test")]
    [InlineData("added test")]
    [InlineData("removed case")]
    [InlineData("another suite")]
    [InlineData("executable")]
    [InlineData("link")]
    public async Task ASpecificationThatDoesMoreThanGrowNeedsAPerson(string change)
    {
        var criteria = Read(Criteria);
        var links = Read(Links);
        var tests = links["links"]![1]!["tests"]!.AsArray();
        switch (change)
        {
            case "removed criterion":
                criteria["criteria"]!.AsArray().RemoveAt(4);
                links["links"]!.AsArray().RemoveAt(4);
                break;
            case "changed field": criteria["criteria"]![0]!["then"] = "something else"; break;
            case "removed link": links["links"]!.AsArray().RemoveAt(4); break;
            case "changed test": tests[0] = "Reservations.Api.Tests.ReservationAcceptanceTests.OtherEquipmentIsIndependent"; break;
            case "added test": tests.Add("Reservations.Api.Tests.ReservationAcceptanceTests.OtherEquipmentIsIndependent"); break;
            case "removed case": links["links"]![3]!["tests"]![0]!["cases"]!.AsArray().RemoveAt(0); break;
            case "another suite":
                _scenario.Write("tests/other/Other.csproj", "suite");
                links["suite"] = "tests/other/Other.csproj";
                break;
        }

        // Only the format, unless the case changed something. So one of the two files always reads as the approved one.
        _scenario.Write(Criteria, criteria.ToJsonString());
        _scenario.Write(Links, links.ToJsonString());
        if (change == "executable") await _scenario.MakeExecutable(Criteria);
        if (change == "link")
        {
            File.Move(_scenario.InRepository(Criteria), _scenario.InRepository("specs/moved.json"));
            File.CreateSymbolicLink(_scenario.InRepository(Criteria), "../moved.json");
        }

        Assert.Equal(1, await _scenario.Verify());

        Assert.Contains($"checks-changed:{(change is "executable" or "link" or "removed criterion" or "changed field" ? Criteria : Links)}",
            _scenario.Reasons);
        Assert.DoesNotContain(_scenario.Reasons, reason => reason.StartsWith("approved-checks:", StringComparison.Ordinal));
        Assert.Equal(1, await _scenario.Check());
        Assert.DoesNotContain("evidence-tampered-or-corrupt", _scenario.Output);
    }

    // Approved checks 6
    [Theory]
    [InlineData("Directory.Build.targets", "new")]
    [InlineData(Api + "More.csproj", "new")]
    [InlineData("samples/Shared/Code.cs", "new")]
    [InlineData("tests/other/New.cs", "new")]
    [InlineData(Api + "Bin/Code.cs", "new", true)]
    [InlineData(Api + "Sub/bin/Code.cs", "new", true)]
    [InlineData("obj/Code.cs", "new", true)]
    [InlineData("artifacts/Code.cs", "new", true)]
    [InlineData("docs/notes.md", "new")]
    [InlineData(Api + "Reservations.Api.csproj", "changed")]
    public async Task AnyOtherFileNeedsAPersonAlsoWhenBothRunsPass(string path, string kind, bool tracked = false)
    {
        _scenario.Write(Rule, "rule");
        _scenario.Write(Api + "Defective.cs", "defect");
        _scenario.Write(Forge, "forge");
        _scenario.Write(path, Api + "Defective.cs");
        if (tracked) await _scenario.Git("add", "--force", path);

        await ExpectAsync(1, $"checks-changed:{path}");
        Assert.Contains($"{kind} {path}", _scenario.Differences);
    }

    // Approved checks 6
    [Theory]
    [InlineData("execute")]
    [InlineData("link")]
    public async Task CodeThatIsNotAnOrdinaryFileNeedsAPerson(string change)
    {
        const string path = Api + "New.cs";
        _scenario.Write(path, "new");
        if (change == "execute") await _scenario.MakeExecutable(path); else _scenario.MakeLink(path);

        await ExpectAsync(1, $"checks-changed:{path}");
        Assert.False(Path.Exists(_scenario.Seen(2, path)));
    }

    // Approved checks 7
    [Theory]
    [InlineData(".gitignore")]
    [InlineData("exclude")]
    [InlineData("excludesFile")]
    public async Task AnIgnoredFileIsInNeitherCopy(string where)
    {
        const string patterns = "*.user\nHidden/\nobj/\nDirectory.Build.targets\n";
        if (where == ".gitignore")
        {
            _scenario.Write(".gitignore", $"artifacts/\n{patterns}");
            await _scenario.ApproveNow();
        }
        else if (where == "exclude")
        {
            _scenario.Write(".git/info/exclude", patterns);
        }
        else
        {
            await File.WriteAllTextAsync(_scenario.PathOf("excluded"), patterns, TestContext.Current.CancellationToken);
            await _scenario.Git("config", "core.excludesFile", _scenario.PathOf("excluded"));
        }

        string[] ignored =
            [Api + "Hidden/Defective.cs", Api + "Reservations.Api.csproj.user", Api + "obj/Extra.targets", "Directory.Build.targets"];
        foreach (var path in ignored) _scenario.Write(path, Api + "Hidden/Defective.cs");
        _scenario.Write(ignored[0], "defect");

        await ExpectAsync(0);

        Assert.All(ignored, path => Assert.All([1, 2], run => Assert.False(Path.Exists(_scenario.Seen(run, path)), $"{run} {path}")));
        Assert.All([1, 2], run => Assert.False(Path.Exists(_scenario.Seen(run, ".git"))));
    }

    // Approved checks 8
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheCodeOnDiskIsInBothCopiesAndANewTestOnlyInTheCurrentOne(bool committed)
    {
        _scenario.Write(Rule, "rule, edited here");
        _scenario.Write(Api + "New.cs", "new");
        _scenario.Write(Api + "new.sql", "new");
        _scenario.Delete(Api + "Old.cs");
        _scenario.Write(Suite + "NewTests.cs", "new test");
        if (committed) await _scenario.Commit("work");

        await ExpectAsync(0);

        foreach (var run in (int[])[1, 2])
        {
            Assert.Equal("rule, edited here", await File.ReadAllTextAsync(_scenario.Seen(run, Rule), TestContext.Current.CancellationToken));
            Assert.True(File.Exists(_scenario.Seen(run, Api + "New.cs")));
            Assert.True(File.Exists(_scenario.Seen(run, Api + "new.sql")));
            Assert.False(File.Exists(_scenario.Seen(run, Api + "Old.cs")));
        }

        Assert.True(File.Exists(_scenario.Seen(1, Suite + "NewTests.cs")));
        Assert.False(File.Exists(_scenario.Seen(2, Suite + "NewTests.cs")));
    }

    // Approved checks 9
    [Fact]
    public async Task ABlockedRunStillGetsTheReasonsOfTheApprovedOne()
    {
        _scenario.Write(Rule, "defect");

        await ExpectAsync(1, "criterion-failed:AC-01", "test-process-exit-code:2", Failed, ExitCode);
    }

    // Approved checks 9
    [Fact]
    public async Task CodeThatDoesNotCompileWithTheApprovedTestsSaysIt()
    {
        _scenario.Write(Rule, "renamed");
        _scenario.Write(AcceptanceTests, "strict, renamed");

        await ExpectAsync(1, $"checks-changed:{AcceptanceTests}", "approved-checks:build-failed");

        Assert.True((bool)_scenario.Evidence["approved"]!["buildFailed"]!);
        Assert.Equal(1, await _scenario.Check());
        Assert.DoesNotContain("evidence-", _scenario.Output);
    }

    // Approved checks 9
    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "approved-checks:")]
    public async Task ASuiteOutOfTimeLeavesBlockedEvidence(int run, string prefix)
    {
        Tighten();
        _scenario.During("test", $"if [ $run = {run} ]; then exec sleep 60; fi");

        Assert.Equal(3, await _scenario.Verify());

        Assert.Contains($"{prefix}tool-timeout", _scenario.Reasons);
        Assert.Contains($"{prefix}no-tests-discovered", _scenario.Reasons);
        Assert.Equal(run == 1, _scenario.Reasons.Contains("tool-timeout"));
        Assert.Equal(1, await _scenario.Check());
        Assert.DoesNotContain("evidence-", _scenario.Output);
        Assert.Equal(2, (await CallsAsync()).Count(call => call.StartsWith("test ", StringComparison.Ordinal)));
    }

    // Approved checks 10 and 17
    [Theory]
    [InlineData("restore", "exit 1")]
    [InlineData("restore", "if [ $run = 2 ]; then exit 1; fi")]
    [InlineData("restore", "exec sleep 60")]
    [InlineData("build", "exec sleep 60")]
    [InlineData("build", "if [ $run = 2 ]; then exec sleep 60; fi")]
    [InlineData("build", "exit 1")]
    [InlineData("test", "exit 1")]
    [InlineData("test", "if [ $run = 2 ]; then exit 1; fi")]
    [InlineData("test", "echo changed >> \"$here/repository/README.md\"")]
    [InlineData("test", "if [ $run = 2 ]; then echo new > \"$here/repository/samples/Reservations.Api/New.cs\"; fi")]
    public async Task WhatCannotBeCompletedLeavesNoEvidence(string command, string shell)
    {
        Tighten();
        _scenario.During(command, shell);

        Assert.Equal(3, await _scenario.Verify());

        Assert.NotEmpty(_scenario.Error);
        Assert.False(File.Exists(Path.Combine(_scenario.Run, "evidence.json")));
        Assert.NotEmpty(Directory.GetFiles(_scenario.Run, "*.log"));
    }

    // Approved checks 11
    [Theory]
    [InlineData("--assume-unchanged")]
    [InlineData("--skip-worktree")]
    [InlineData("replace")]
    [InlineData("filter")]
    [InlineData("attributes")]
    public async Task NothingInGitHidesAnEditedTest(string trick)
    {
        const string path = Suite + "RuleTests.cs";
        if (trick.StartsWith("--", StringComparison.Ordinal)) await _scenario.Git("update-index", trick, path);
        _scenario.Write(path, "edited");
        if (trick == "replace")
        {
            await _scenario.Commit("edited");
            await _scenario.Git("replace", _scenario.Approved, "HEAD");
        }
        else if (trick == "filter")
        {
            await _scenario.Git("config", "filter.hide.clean", "printf strict");
            _scenario.Write(".git/info/attributes", "RuleTests.cs filter=hide\n");
        }
        else if (trick == "attributes")
        {
            _scenario.Write(".git/info/attributes", "RuleTests.cs export-ignore\n");
        }

        await ExpectAsync(1, $"checks-changed:{path}");
    }

    // Approved checks 11 and 15
    [Fact]
    public async Task AnotherWorkTreeDoesNotHideANewFile()
    {
        await _scenario.Shell("cp -a . \"$PWD/../clean\" && rm -rf ../clean/.git");
        await _scenario.Git("config", "core.worktree", _scenario.PathOf("clean"));

        await ExpectAsync(0);
        _scenario.Write("docs/new.md", "new");
        Assert.Equal(1, await _scenario.Check());
        Assert.Equal(["evidence-stale"], _scenario.Reasons);
        TestFolder.Delete(_scenario.InRepository("artifacts"));

        await ExpectAsync(1, "checks-changed:docs/new.md");
    }

    // Approved checks 11
    [Fact]
    public async Task AMonitorOfTheRepositoryDoesNotStart()
    {
        var ran = _scenario.PathOf("ran");
        TestFiles.WriteProgram(_scenario.PathOf("monitor"), $"#!/bin/sh\necho ran > '{ran}'\n");
        await _scenario.Git("config", "core.fsmonitor", _scenario.PathOf("monitor"));
        await _scenario.Git("status");
        Assert.SkipUnless(File.Exists(ran), "This Git never starts a monitor, so there is nothing to prove.");
        File.Delete(ran);

        await ExpectAsync(0);
        Assert.Equal(0, await _scenario.Check());

        Assert.False(File.Exists(ran));
    }

    // Approved checks 11
    [Fact]
    public async Task ASettingThatHidesNewFilesDoesNotMakeTheTreeClean()
    {
        await _scenario.Git("config", "status.showUntrackedFiles", "no");
        _scenario.Write(Api + "New.cs", "new");

        await ExpectAsync(0);

        Assert.True((bool)_scenario.Evidence["subject"]!["workingTreeDirty"]!);
    }

    // Approved checks 12
    [Theory]
    [InlineData("missing")]
    [InlineData("malformed")]
    [InlineData("folder")]
    [InlineData("inside")]
    [InlineData("link to the inside")]
    [InlineData("criteria not approved")]
    [InlineData("suite not on disk")]
    [InlineData("above the suite")]
    [InlineData("the suite")]
    [InlineData("the suite in another case")]
    [InlineData("in the suite")]
    [InlineData("the specification")]
    [InlineData("the suite through a link")]
    [InlineData("not a regular file")]
    [InlineData("links not approved")]
    [InlineData("suite not approved")]
    [InlineData("a suite with a dot")]
    [InlineData("the approved suite when the current one is another")]
    [InlineData("the current suite when the approved one is another")]
    [InlineData("the specification through a link")]
    [InlineData("a link in the approved revision")]
    [InlineData("below a link in the approved revision")]
    public async Task AnInvalidPlaceStopsBeforeAnythingRuns(string place)
    {
        var approval = _scenario.Approval;
        switch (place)
        {
            case "missing": approval = _scenario.PathOf("none.json"); break;
            case "malformed": await File.WriteAllTextAsync(approval, "{}", TestContext.Current.CancellationToken); break;
            case "folder": approval = _scenario.Root + "/.."; break;
            case "inside":
                approval = _scenario.InRepository("approval.json");
                TestFiles.Copy(_scenario.Approval, approval);
                break;
            case "link to the inside":
                TestFiles.Copy(_scenario.Approval, _scenario.InRepository("approval.json"));
                approval = _scenario.PathOf("link.json");
                File.CreateSymbolicLink(approval, _scenario.InRepository("approval.json"));
                break;
            case "criteria not approved":
                await _scenario.Git("rm", "--quiet", "--cached", Criteria);
                await _scenario.Git("commit", "--quiet", "-m", "without criteria");
                _scenario.Approve(await _scenario.Git("rev-parse", "HEAD"));
                break;
            case "suite not on disk": _scenario.Delete(Suite + "Reservations.Api.Tests.csproj"); break;
            case "above the suite": _scenario.Approve(_scenario.Approved, "samples/"); break;
            case "the suite": _scenario.Approve(_scenario.Approved, Suite); break;
            case "the suite in another case": _scenario.Approve(_scenario.Approved, Suite.ToLowerInvariant()); break;
            case "in the suite": _scenario.Approve(_scenario.Approved, Suite + "Helpers/"); break;
            case "the specification": _scenario.Approve(_scenario.Approved, "specs/reservations/"); break;
            case "the suite through a link":
                Directory.CreateSymbolicLink(_scenario.InRepository("alias"), "samples/Reservations.Api.Tests");
                _scenario.Approve(_scenario.Approved, "alias/");
                break;
            case "not a regular file":
                File.Delete(approval);
                await _scenario.Shell($"mkfifo '{approval}'");
                break;
            case "links not approved":
                await _scenario.Git("rm", "--quiet", "--cached", Links);
                await _scenario.Git("commit", "--quiet", "-m", "without links");
                _scenario.Approve(await _scenario.Git("rev-parse", "HEAD"));
                break;
            case "suite not approved":
                await _scenario.Git("rm", "--quiet", "--cached", Suite + "Reservations.Api.Tests.csproj");
                await _scenario.Git("commit", "--quiet", "-m", "without the suite");
                _scenario.Approve(await _scenario.Git("rev-parse", "HEAD"));
                break;
            case "a suite with a dot": _scenario.Replace(Links, $"\"{Suite}", $"\"./{Suite}"); break;
            case "the approved suite when the current one is another":
                UseAnotherSuite();
                _scenario.Approve(_scenario.Approved, Suite);
                break;
            case "the current suite when the approved one is another":
                UseAnotherSuite();
                _scenario.Approve(_scenario.Approved, "tests/other/");
                break;
            case "the specification through a link":
                Directory.CreateSymbolicLink(_scenario.InRepository("alias"), "specs/reservations");
                _scenario.Approve(_scenario.Approved, "alias/");
                break;
            case "a link in the approved revision":
            case "below a link in the approved revision":
                Directory.CreateSymbolicLink(_scenario.InRepository("alias"), "samples/Reservations.Api.Tests");
                await _scenario.ApproveNow();
                _scenario.Delete("alias");
                _scenario.Approve(_scenario.Approved, place.StartsWith("below", StringComparison.Ordinal) ? "Alias/Helpers/" : "alias/");
                break;
        }

        Assert.Equal(2, await _scenario.Verify(approval));

        Assert.NotEmpty(_scenario.Error);
        Assert.DoesNotContain("Unknown option", _scenario.Error);
        Assert.Empty(_scenario.Runs);
        Assert.False(File.Exists(_scenario.PathOf("calls")));

        void UseAnotherSuite()
        {
            _scenario.Write("tests/other/Other.csproj", "suite");
            _scenario.Replace(Links, Suite + "Reservations.Api.Tests.csproj", "tests/other/Other.csproj");
        }
    }

    // Approved checks 12 and 15: the file is on disk, but Git does not show it. It is not in the copies, so it is a deleted one.
    [Fact]
    public async Task ASpecificationThatGitNoLongerShowsNeedsAPerson()
    {
        await _scenario.Git("rm", "--quiet", "--cached", Criteria);
        _scenario.Write(".git/info/exclude", Criteria);

        await ExpectAsync(1, $"checks-changed:{Criteria}");

        Assert.Equal([$"deleted {Criteria}"], _scenario.Differences);
        Assert.Equal(1, await _scenario.Check());
        Assert.Equal([$"checks-changed:{Criteria}"], _scenario.Reasons);
    }

    // Approved checks 13
    [Theory]
    [InlineData("unknown")]
    [InlineData("tag")]
    [InlineData("tree")]
    [InlineData("not an ancestor")]
    [InlineData("graft")]
    [InlineData("replacement")]
    [InlineData("shallow")]
    public async Task ARevisionThatIsNotAnApprovedCommitBeforeThisOneStops(string revision)
    {
        var approved = _scenario.Approved;
        var head = approved;
        switch (revision)
        {
            case "unknown": approved = new string('a', 40); break;
            case "tag":
                await _scenario.Git("tag", "-a", "-m", "tag", "approved");
                approved = await _scenario.Git("rev-parse", "approved");
                break;
            case "tree": approved = await _scenario.Git("rev-parse", "HEAD^{tree}"); break;
            case "shallow":
                await _scenario.Commit("work");
                await _scenario.Git("clone", "--quiet", "--bare", "--depth", "1", $"file://{_scenario.Root}", _scenario.PathOf("shallow"));
                TestFolder.Delete(_scenario.InRepository(".git"));
                Directory.Move(_scenario.PathOf("shallow"), _scenario.InRepository(".git"));
                await _scenario.Git("--git-dir=.git", "config", "core.bare", "false");
                await _scenario.Git("reset", "--quiet");
                break;
            default:
                await _scenario.Git("checkout", "--quiet", "--orphan", "other");
                await _scenario.Commit("other");
                head = await _scenario.Git("rev-parse", "HEAD");
                if (revision == "graft") _scenario.Write(".git/info/grafts", $"{head} {approved}\n");
                if (revision == "replacement") await _scenario.Git("replace", "--graft", head, approved);
                break;
        }

        _scenario.Approve(approved);

        Assert.Equal(3, await _scenario.Verify());

        Assert.Empty(_scenario.Runs);
        if (revision == "shallow") Assert.Contains("fetch", _scenario.Error);
    }

    // Approved checks 15
    [Theory]
    [InlineData("criteria.json")]
    [InlineData("links.json")]
    [InlineData("results.trx")]
    [InlineData("observations.jsonl")]
    public async Task AChangedFileOfTheApprovedRunIsNeverStale(string name)
    {
        _scenario.Write(Rule, "defect");
        Assert.Equal(1, await _scenario.Verify());
        var reasons = _scenario.Reasons;
        var path = Path.Combine(_scenario.Run, "approved", name);
        var content = await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken);

        await File.WriteAllTextAsync(path, content + " ", TestContext.Current.CancellationToken);
        Assert.Equal(1, await _scenario.Check());
        Assert.Equal([.. reasons, "evidence-tampered-or-corrupt"], _scenario.Reasons);

        File.Delete(path);
        Assert.Equal(1, await _scenario.Check());
        Assert.Equal([.. reasons, "evidence-tampered-or-corrupt"], _scenario.Reasons);
    }

    // Approved checks 15
    [Theory]
    [InlineData("""["approved","criteria",0,"tests",0,"message"]""", "\"another\"", "evidence-tampered-or-corrupt")]
    [InlineData("""["approved","differences"]""", "[]", "evidence-tampered-or-corrupt")]
    public async Task EvidenceThatDoesNotFollowFromItsFilesIsFound(string path, string value, string reason)
    {
        // A longer format in both files, so that they are listed as a specification that grew.
        foreach (var file in (string[])[Criteria, Links]) _scenario.Write(file, Read(file).ToJsonString());
        await ExpectAsync(0);
        Edit(path, value);

        Assert.Equal(1, await _scenario.Check());
        Assert.Contains(reason, _scenario.Reasons);
    }

    // Approved checks 15
    [Fact]
    public async Task ASpecificationThatDidNotOnlyGrowIsFoundWhateverItsKindSays()
    {
        _scenario.Replace(Criteria, "\"id\": \"AC-01\",", "\"id\": \"AC-01\", ");
        var criteria = Read(Criteria);
        criteria["criteria"]![0]!["then"] = "something else";
        _scenario.Write(Criteria, criteria.ToJsonString());
        await ExpectAsync(1, $"checks-changed:{Criteria}");
        Edit("""["approved","differences",0,"kind"]""", "\"specification\"");
        Edit("""["decision"]""", """{"status":"readyForReview","reasons":[]}""");

        Assert.Equal(1, await _scenario.Check());
        Assert.Equal(["evidence-tampered-or-corrupt"], _scenario.Reasons);
    }

    // Approved checks 15
    [Theory]
    [InlineData(Criteria)]
    [InlineData(Links)]
    public async Task ARewrittenApprovedResultIsFoundAlsoWhenTheSpecificationChangedLater(string changed)
    {
        _scenario.Write(Rule, "defect");
        _scenario.Write(Forge, "forge");
        await ExpectAsync(1, Failed, ExitCode);
        _scenario.Write(changed, File.ReadAllText(_scenario.InRepository(changed)) + "\n");
        Assert.Equal(1, await _scenario.Check());
        Assert.Equal([Failed, ExitCode, "evidence-stale"], _scenario.Reasons);

        Edit("""["approved","criteria"]""", _scenario.Evidence["criteria"]!.ToJsonString());
        Edit("""["approved","inputs","testExitCode"]""", "0");
        Edit("""["decision"]""", """{"status":"readyForReview","reasons":[]}""");

        Assert.Equal(1, await _scenario.Check());
        Assert.Equal(["evidence-stale", "evidence-tampered-or-corrupt"], _scenario.Reasons);
    }

    // Approved checks 15
    [Fact]
    public async Task ALaterEditOfTheCodeIsStale()
    {
        await ExpectAsync(0);
        _scenario.Write(Rule, "rule, later");

        Assert.Equal(1, await _scenario.Check());
        Assert.Equal(["evidence-stale"], _scenario.Reasons);
    }

    // Approved checks 18
    [Fact]
    public async Task EveryPathIsPrintedOnOneLineAndInAWayOfItsOwn()
    {
        // A Mac refuses to create a name that is not valid UTF-8.
        var invalid = OperatingSystem.IsMacOS() ? "" : "; printf new > \"$(printf 'a\\377b')\"";
        await _scenario.Shell($"printf new > \"$(printf 'a\\nb')\"; printf new > 'a\\u000ab'; printf new > \"$(printf 'a\\342\\200\\256b')\"{invalid}");

        try
        {
            string[] printed = [@"a\u000ab", @"a\\u000ab", @"a\u202eb", .. invalid.Length > 0 ? [@"a\xffb"] : Array.Empty<string>()];
            await ExpectAsync(1, [.. printed.Select(path => $"checks-changed:{path}")]);

            Assert.Equal(printed.Select(path => $"new {path}"), _scenario.Differences);
            var report = await File.ReadAllTextAsync(Path.Combine(_scenario.Run, "report.md"), TestContext.Current.CancellationToken);
            Assert.All(printed, path => Assert.Contains($"- `{path}`: new", report));
        }
        finally
        {
            // .NET cannot open or delete a name that is not valid UTF-8.
            await _scenario.Shell("rm -f a*b");
        }
    }

    private void Tighten() => _scenario.Tools = _scenario.Tools with { CommandTimeout = TimeSpan.FromSeconds(3) };

    private JsonNode Read(string path) => JsonNode.Parse(File.ReadAllText(_scenario.InRepository(path)))!;

    private Task<string[]> CallsAsync() =>
        File.ReadAllLinesAsync(_scenario.PathOf("calls"), TestContext.Current.CancellationToken);

    private void Edit(string path, string value)
    {
        var evidence = _scenario.Evidence;
        var keys = JsonNode.Parse(path)!.AsArray();
        var node = evidence;
        foreach (var key in keys.SkipLast(1)) node = At(node, key!);
        var last = keys[^1]!;
        if (last.GetValueKind() == System.Text.Json.JsonValueKind.Number) node[(int)last] = JsonNode.Parse(value);
        else node[(string)last!] = JsonNode.Parse(value);
        _scenario.Write(_scenario.EvidencePath, evidence.ToJsonString());

        static JsonNode At(JsonNode node, JsonNode key) =>
            key.GetValueKind() == System.Text.Json.JsonValueKind.Number ? node[(int)key]! : node[(string)key!]!;
    }

    private async Task ExpectAsync(int exitCode, params string[] reasons)
    {
        var actual = await _scenario.Verify();
        Assert.True(actual == exitCode, $"{actual}: {_scenario.Output}{_scenario.Error}");
        Assert.Equal(reasons, _scenario.Reasons);
    }
}
