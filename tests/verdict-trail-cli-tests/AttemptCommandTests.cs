using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>The acceptance checks of specs/agent-workflow/attempts.md. A script stands in for the SDK.</summary>
public sealed class AttemptCommandTests : IAsyncLifetime
{
    private AttemptScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await AttemptScenario.CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Attempts 1
    [Fact]
    public async Task ACorrectCandidateIsReadyAndItsRecordSaysWhatHappened()
    {
        var candidate = await _scenario.AllowedCandidate();

        Assert.Equal(0, await _scenario.Run(candidate));

        var record = _scenario.Record;
        Assert.Equal(AttemptOutcome.ReadyForReview, record.Outcome);
        Assert.Empty(record.Reasons);
        Assert.Equal(AttemptSteps.InOrder, record.Steps.Select(step => step.Name));
        Assert.All(record.Steps, step => Assert.Equal(AttemptStepResult.Passed, step.Result));
        Assert.Equal(Path.GetFileName(_scenario.Folder), record.AttemptId);
        Assert.Equal(_scenario.Work.Approved, record.ApprovedRevision);
        Assert.Equal(_scenario.Work.Approved, record.ToolRevision);
        Assert.Equal(candidate, record.CandidateRevision);
        Assert.Equal([GuardScenario.Allowed], record.AllowedPaths);
        Assert.Equal("10.0.404", record.SdkVersion);
        Assert.StartsWith("git version", record.GitVersion);
        Assert.Equal(AttemptScenario.Hash(_scenario.Work.Approval), record.ApprovalSha256);
        Assert.Equal(AttemptScenario.Hash(_scenario.Work.Bundle), record.BundleSha256);
        Assert.Equal(_scenario.Criteria, record.CriteriaPath);
        Assert.Equal(AttemptScenario.Hash(Path.Combine(_scenario.Work.Judge, _scenario.Links)), record.LinksSha256);
        AttemptFile[] files = [.. record.Steps.Select(step => step.Log).Append(record.Evidence).OfType<AttemptFile>()];
        Assert.Equal(5, files.Length);
        Assert.All(files, file =>
        {
            Assert.False(Path.IsPathRooted(file.Path));
            Assert.Equal(AttemptScenario.Hash(Path.Combine(_scenario.Folder, file.Path)), file.Sha256);
        });

        Assert.Equal("changed", await File.ReadAllTextAsync(
            Path.Combine(_scenario.Checkout, AttemptScenario.Program), TestContext.Current.CancellationToken));
        Assert.Contains(_scenario.Calls, call => call.StartsWith("test --no-build ", StringComparison.Ordinal));
        Assert.Contains(candidate, _scenario.Work.Output);
        Assert.Contains("READY FOR REVIEW", _scenario.Work.Output);
        using var output = new StringWriter();
        var evidence = Path.GetRelativePath(_scenario.Checkout, Path.Combine(_scenario.Folder, record.Evidence!.Path));
        Assert.Equal(0, await Application.RunAsync(["check", "--evidence", evidence], _scenario.Checkout, output, output));
    }

    // Attempts 2
    [Fact]
    public async Task ABlockedCriterionGoesBackToTheAgent()
    {
        _scenario.Report("faulty.trx", exitCode: 2);

        Assert.Equal(1, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.Equal(AttemptOutcome.Blocked, _scenario.Record.Outcome);
        Assert.Contains("criterion-failed:AC-01", _scenario.Record.Reasons);
        Assert.Equal(_scenario.Record.Reasons, _scenario.Work.Reasons);
        Assert.Equal(["compare", "checkout", "restore", "build", "verify", "recheck"], Names());
        Assert.NotNull(_scenario.Record.Evidence);
    }

    // Attempts 3
    [Fact]
    public async Task ABuildFailureIsForTheAgentAndARestoreFailureIsNot()
    {
        var candidate = await _scenario.AllowedCandidate();
        _scenario.During("build", "exit 1");

        Assert.Equal(1, await _scenario.Run(candidate));
        Assert.Equal(AttemptOutcome.Blocked, _scenario.Record.Outcome);
        Assert.Equal(["build-failed"], _scenario.Record.Reasons);
        Assert.Equal(["compare", "checkout", "restore", "build", "recheck"], Names());
        Assert.Null(_scenario.Record.Evidence);

        TestFolder.Delete(_scenario.Folder);
        _scenario.During("restore", "exit 1");
        await RequireStop(candidate, "restore");
    }

    // Attempts 4
    [Fact]
    public async Task AChangeOutsideTheScopeNeedsAPersonAndNothingRuns()
    {
        await _scenario.Work.Stage(AttemptScenario.Program);
        await _scenario.Work.Stage("src/verdict-trail-core/DecisionPolicy.cs");

        Assert.Equal(4, await _scenario.Run(await _scenario.Export()));

        Assert.Equal(AttemptOutcome.NeedsPerson, _scenario.Record.Outcome);
        Assert.Equal(["checks-changed:src/verdict-trail-core/DecisionPolicy.cs"], _scenario.Record.Reasons);
        Assert.Equal(["compare"], Names());
        Assert.False(Path.Exists(_scenario.Checkout));
        Assert.Equal(["--version"], _scenario.Calls);
    }

    // Attempts 5
    [Theory]
    [InlineData("exit 1")]
    [InlineData("a-tool-that-is-missing")]
    public async Task SharedChecksThatFailNeedAPerson(string shell)
    {
        _scenario.During("check", shell);

        Assert.Equal(3, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.Equal(AttemptOutcome.Stopped, _scenario.Record.Outcome);
        Assert.Equal(["shared-checks-failed"], _scenario.Record.Reasons);
        Assert.Equal("shared-checks", Names()[^1]);
        Assert.NotNull(_scenario.Record.Evidence);
    }

    // Attempts 5
    [Fact]
    public async Task SharedChecksThatDoNotExistNeedAPerson()
    {
        File.Delete(Path.Combine(_scenario.Work.Judge, "scripts/check.sh"));
        await _scenario.Work.CommitJudgeAsync();
        _scenario.Work.Approve();
        _scenario.Tools = _scenario.Tools with { Revision = _scenario.Work.Approved };
        await _scenario.Work.Git(_scenario.Work.Agent, "pull", "--quiet", "--ff-only");

        Assert.Equal(3, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.Equal(["shared-checks-failed"], _scenario.Record.Reasons);
    }

    // Attempts 5
    [Fact]
    public async Task ADemoRunThatFailsOnPurposeIsNotTheEvidence()
    {
        _scenario.During("check", "mkdir -p artifacts/runs/demo; echo '{}' > artifacts/runs/demo/evidence.json; echo FAILED");

        Assert.Equal(0, await _scenario.Run(await _scenario.AllowedCandidate()));
        Assert.DoesNotContain("demo", _scenario.Record.Evidence!.Path);
    }

    // Attempts 6
    [Fact]
    public async Task TheAttemptUsesItsOwnCopies()
    {
        var candidate = await _scenario.AllowedCandidate();
        var (approval, bundle) = (AttemptScenario.Hash(_scenario.Work.Approval), AttemptScenario.Hash(_scenario.Work.Bundle));
        await File.WriteAllTextAsync(
            Path.Combine(_scenario.Work.Agent, AttemptScenario.Program), "not committed", TestContext.Current.CancellationToken);
        _scenario.Tools = _scenario.Tools with
        {
            Git = _scenario.Script("git-stand-in", $"""
                #!/bin/sh
                if ls '{_scenario.Attempts}'/*/attempt.json > /dev/null 2>&1; then
                  echo replaced > '{_scenario.Work.Approval}'
                  echo replaced > '{_scenario.Work.Bundle}'
                fi
                exec git "$@"
                """),
        };

        Assert.Equal(0, await _scenario.Run(candidate));

        Assert.Equal("replaced\n", await File.ReadAllTextAsync(_scenario.Work.Bundle, TestContext.Current.CancellationToken));
        Assert.Equal((approval, bundle), (_scenario.Record.ApprovalSha256, _scenario.Record.BundleSha256));
        Assert.Equal(bundle, AttemptScenario.Hash(Path.Combine(_scenario.Folder, "candidate.bundle")));
        Assert.Equal("changed", await File.ReadAllTextAsync(
            Path.Combine(_scenario.Checkout, AttemptScenario.Program), TestContext.Current.CancellationToken));
    }

    // Attempts 7
    [Theory]
    [InlineData(null)]
    [InlineData("1234567890123456789012345678901234567890")]
    public async Task AVerifierOfAnotherRevisionCreatesNothing(string? revision)
    {
        _scenario.Tools = _scenario.Tools with { Revision = revision };

        Assert.Equal(3, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.Contains("Build the judge checkout again", _scenario.Work.Error);
        Assert.Empty(Directory.GetFileSystemEntries(_scenario.Attempts));
    }

    // Attempts 7
    [Fact]
    public void TheRevisionComesFromTheVersionThatTheSdkWrites()
    {
        var revision = new string('a', 40);

        Assert.Equal(revision, AttemptTools.RevisionIn($"0.2.0+{revision}"));
        Assert.Null(AttemptTools.RevisionIn("0.2.0"));
        Assert.Null(AttemptTools.RevisionIn("0.2.0+local"));
        Assert.Null(AttemptTools.RevisionIn(null));
    }

    // Attempts 7
    [Fact]
    public async Task InvalidInputCreatesNothing()
    {
        var candidate = await _scenario.AllowedCandidate();

        Assert.Equal(2, await _scenario.Run("HEAD"));
        _scenario.Criteria = "specs/missing.json";
        Assert.Equal(2, await _scenario.Run(candidate));
        _scenario.Criteria = "specs/reservations/criteria.json";
        _scenario.Work.WriteInJudge("untracked.txt", "a change");
        Assert.Equal(3, await _scenario.Run(candidate));

        Assert.Empty(Directory.GetFileSystemEntries(_scenario.Attempts));
    }

    // NuGet tool 10
    [Fact]
    public async Task AJudgeWithANewFileInABinThatIsNotIgnoredIsRefused()
    {
        await _scenario.Work.WithApproved(".gitignore", "obj/\nartifacts/\n");
        _scenario.Tools = _scenario.Tools with { Revision = _scenario.Work.Approved };
        var candidate = await _scenario.AllowedCandidate();
        _scenario.Work.WriteInJudge("src/bin/New.cs", "new");

        Assert.Equal(3, await _scenario.Run(candidate));

        Assert.Contains("has changes", _scenario.Work.Error);
        Assert.Empty(Directory.GetFileSystemEntries(_scenario.Attempts));
    }

    // Attempts 7
    [Theory]
    [InlineData("samples/Reservations.Api/Suite.csproj", "agent may change")]
    [InlineData("samples/reservations.api/Suite.csproj", "agent may change")]
    [InlineData("samples/Reservations.Api.Tests/Missing.csproj", "does not exist")]
    [InlineData("../Outside.csproj", "must not contain")]
    [InlineData("linked/Suite.csproj", "agent may change")]
    public async Task TheSuiteHasToBeInTheJudgeAndOutOfReach(string suite, string message)
    {
        const string links = "specs/reservations/other.json";
        var original = await File.ReadAllTextAsync(Path.Combine(_scenario.Work.Judge, _scenario.Links), TestContext.Current.CancellationToken);
        _scenario.Work.WriteInJudge(links, original.Replace("samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj", suite));
        _scenario.Work.WriteInJudge("samples/Reservations.Api/Suite.csproj", "suite");
        if (suite.StartsWith("samples/reservations.api/", StringComparison.Ordinal)) _scenario.Work.WriteInJudge(suite, "suite");
        Directory.CreateSymbolicLink(Path.Combine(_scenario.Work.Judge, "linked"), "samples/Reservations.Api");
        await _scenario.Work.CommitJudgeAsync();
        _scenario.Work.Approve();
        _scenario.Tools = _scenario.Tools with { Revision = _scenario.Work.Approved };
        _scenario.Links = links;

        Assert.Equal(2, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.Contains(message, _scenario.Work.Error);
        Assert.Empty(Directory.GetFileSystemEntries(_scenario.Attempts));
    }

    // Attempts 7
    [Fact]
    public async Task TheCriteriaAndLinksHaveToBeOutOfReach()
    {
        var candidate = await _scenario.AllowedCandidate();
        foreach (var name in new[] { "criteria.json", "links.json" })
        {
            _scenario.Work.WriteInJudge($"samples/Reservations.Api/{name}", await File.ReadAllTextAsync(
                Path.Combine(_scenario.Work.Judge, "specs/reservations", name), TestContext.Current.CancellationToken));
        }

        Directory.CreateSymbolicLink(
            Path.Combine(_scenario.Work.Judge, "samples/Reservations.Api/link.json"), "../../specs/reservations/criteria.json");
        await _scenario.Work.CommitJudgeAsync();
        _scenario.Work.Approve();

        _scenario.Criteria = "samples/Reservations.Api/link.json";
        Assert.Equal(2, await _scenario.Run(candidate));
        Assert.Contains("agent may change", _scenario.Work.Error);
        _scenario.Criteria = "samples/Reservations.Api/criteria.json";
        Assert.Equal(2, await _scenario.Run(candidate));
        Assert.Contains("agent may change", _scenario.Work.Error);
        (_scenario.Criteria, _scenario.Links) = ("specs/reservations/criteria.json", "samples/Reservations.Api/links.json");
        Assert.Equal(2, await _scenario.Run(candidate));
        Assert.Contains("agent may change", _scenario.Work.Error);
    }

    // Attempts 8
    [Fact]
    public async Task TheAttemptsFolderHasToBeOutsideAnyRepository()
    {
        var candidate = await _scenario.AllowedCandidate();
        var ignored = Path.Combine(_scenario.Work.Judge, "artifacts");
        var inAgent = Path.Combine(_scenario.Work.Agent, "attempts");
        Directory.CreateDirectory(ignored);
        Directory.CreateDirectory(inAgent);
        Directory.CreateSymbolicLink(_scenario.Work.PathOf("link"), inAgent);

        foreach (var folder in new[] { ignored, inAgent, _scenario.Work.PathOf("link") })
        {
            Assert.Equal(2, await _scenario.Run(candidate, folder));
            Assert.Contains("outside any Git repository", _scenario.Work.Error);
        }

        foreach (var folder in new[] { "", "a\0b", _scenario.Work.PathOf("missing"), _scenario.Work.Approval })
        {
            Assert.Equal(2, await _scenario.Run(candidate, folder));
            Assert.Contains("--attempts", _scenario.Work.Error);
        }
    }

    // Attempts 8
    [Theory]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    [InlineData("Directory.Build.rsp")]
    [InlineData("Directory.Packages.props")]
    [InlineData("Directory.Solution.props")]
    [InlineData("Directory.Solution.targets")]
    [InlineData("nuget.config")]
    [InlineData("global.json")]
    [InlineData(".editorconfig")]
    [InlineData(".globalconfig")]
    public async Task AFileThatTheSdkWouldReadFromAboveIsRefused(string name)
    {
        var candidate = await _scenario.AllowedCandidate();
        var elsewhere = Directory.CreateTempSubdirectory("verdict-trail-attempts-").FullName;
        try
        {
            // In the attempts folder itself, above it, and then in the one that holds the judge and nothing else.
            var file = Path.Combine(_scenario.Attempts, name);
            await File.WriteAllTextAsync(file, "", TestContext.Current.CancellationToken);
            Assert.Equal(2, await _scenario.Run(candidate));
            Assert.Contains(name, _scenario.Work.Error);

            var inner = Directory.CreateDirectory(Path.Combine(_scenario.Attempts, "inner")).FullName;
            Assert.Equal(2, await _scenario.Run(candidate, inner));
            Assert.Contains($"--attempts: '{RealPath.Of(file)}'", _scenario.Work.Error);
            Assert.Empty(Directory.GetFileSystemEntries(inner));

            File.Move(file, _scenario.Work.PathOf(name));
            Assert.Equal(2, await _scenario.Run(candidate, elsewhere));
            Assert.Contains($"The judge checkout: '{RealPath.Of(_scenario.Work.PathOf(name))}'", _scenario.Work.Error);
            Assert.Empty(Directory.GetFileSystemEntries(elsewhere));
        }
        finally
        {
            TestFolder.Delete(elsewhere);
        }
    }

    // Attempts 8
    [Theory]
    [InlineData("nuget.config")]
    [InlineData("NuGet.config")]
    [InlineData("NuGet.Config")]
    public async Task AFolderThatCannotBeListedIsAlsoExamined(string name)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses Unix permissions.");
        Assert.SkipWhen(Environment.UserName == "root", "Root can list every folder.");
        var closed = Directory.CreateDirectory(_scenario.Work.PathOf("closed")).FullName;
        var inner = Directory.CreateDirectory(Path.Combine(closed, "inner")).FullName;
        await File.WriteAllTextAsync(Path.Combine(closed, name), "", TestContext.Current.CancellationToken);
        var candidate = await _scenario.AllowedCandidate();
        SetMode(UnixFileMode.UserExecute);
        try
        {
            Assert.Equal(2, await _scenario.Run(candidate, inner));
            Assert.Contains("would change the build", _scenario.Work.Error);
        }
        finally
        {
            SetMode(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        void SetMode(UnixFileMode mode)
        {
            if (!OperatingSystem.IsWindows()) new DirectoryInfo(closed).UnixFileMode = mode;
        }
    }

    // Attempts 9
    [Fact]
    public async Task AnIncompleteBundleStopsAtTheComparison()
    {
        var candidate = await _scenario.AllowedCandidate();
        await File.WriteAllTextAsync(_scenario.Work.Bundle, "not a bundle", TestContext.Current.CancellationToken);

        await RequireStop(candidate, "compare");
    }

    // Attempts 9
    [Fact]
    public async Task ASuiteWithoutAReportStops()
    {
        // The log of the run is the one in the record, not another that the suite leaves.
        _scenario.During("test", "mkdir -p artifacts/runs/0/1; echo other > artifacts/runs/0/1/test-output.log; echo broken; exit 1");

        await RequireStop(await _scenario.AllowedCandidate(), "verify");

        Assert.Null(_scenario.Record.Evidence);
        Assert.Equal(1, _scenario.Record.Steps[^1].ExitCode);
        Assert.Equal("broken\n", await File.ReadAllTextAsync(
            Path.Combine(_scenario.Folder, _scenario.Record.Steps[^1].Log!.Path), TestContext.Current.CancellationToken));
    }

    // Attempts 9
    [Fact]
    public async Task CodeThatChangesDuringTheSuiteStops()
    {
        _scenario.During("test", "echo x >> samples/Reservations.Api/Program.cs");

        await RequireStop(await _scenario.AllowedCandidate(), "verify");

        // NuGet tool 24
        Assert.Contains("'samples/Reservations.Api/Program.cs'", _scenario.Work.Output);
        Assert.Null(_scenario.Record.Evidence);
        Assert.Equal(0, _scenario.Record.Steps[^1].ExitCode);
        Assert.NotNull(_scenario.Record.Steps[^1].Log);
    }

    // Attempts 9
    [Theory]
    [InlineData("restore", "restore")]
    [InlineData("build", "build")]
    [InlineData("test", "verify")]
    [InlineData("check", "shared-checks")]
    public async Task AStepOutOfTimeStops(string command, string step)
    {
        _scenario.During(command, "sleep 20");
        var limit = TimeSpan.FromSeconds(3);
        _scenario.Tools = _scenario.Tools with { CommandTimeout = limit, SharedChecksTimeout = limit };

        await RequireStop(await _scenario.AllowedCandidate(), step);

        Assert.Equal(AttemptStepResult.TimedOut, _scenario.Record.Steps[^1].Result);
        if (step == "verify")
        {
            Assert.Contains("tool-timeout", await File.ReadAllTextAsync(
                Path.Combine(_scenario.Folder, _scenario.Record.Evidence!.Path), TestContext.Current.CancellationToken));
        }
    }

    // Attempts 9
    [Fact]
    public async Task SharedChecksThatCannotStartStop()
    {
        _scenario.Tools = _scenario.Tools with { Bash = "verdict-trail-does-not-exist" };

        await RequireStop(await _scenario.AllowedCandidate(), "shared-checks");
    }

    // Attempts 10
    [Theory]
    [InlineData("echo x >> samples/Reservations.Api/Program.cs")]
    [InlineData("echo x > samples/Reservations.Api/New.cs")]
    [InlineData("git -c user.name=a -c user.email=a@example.invalid commit -q --allow-empty -m other")]
    [InlineData("echo x >> \"$here/judge/scripts/check.sh\"")]
    [InlineData("sed -i.old 's/\"runId\": \"[^\"]*\"/\"runId\": \"other\"/' artifacts/runs/*/evidence.json")]
    [InlineData("echo x >> \"$(ls artifacts/runs/*/results.trx)\"")]
    // The same bytes, where "check" does not read them.
    [InlineData("file=$(ls artifacts/runs/*/evidence.json); mv \"$file\" \"$here/moved.json\"; ln -s \"$here/moved.json\" \"$file\"")]
    public async Task AChangeDuringTheSharedChecksIsFound(string shell)
    {
        _scenario.During("check", shell);

        await RequireStop(await _scenario.AllowedCandidate(), "recheck");
        Assert.Equal(AttemptStepResult.Passed, _scenario.Record.Steps[^2].Result);
    }

    // Attempts 9, NuGet tool 29: the same bytes, behind a link that "check" refuses.
    [Fact]
    public async Task EvidenceBehindATargetThatIsNotUtf8IsFound()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux(), "Only Linux has a file with such a name.");
        _scenario.During("check", """
            file=$(ls artifacts/runs/*/evidence.json); name=$(printf 'a\377b')
            mv "$file" "$(dirname "$file")/$name"; ln -s "$name" "$file"
            """);

        try
        {
            await RequireStop(await _scenario.AllowedCandidate(), "recheck");

            Assert.Contains("evidence.json'", _scenario.Work.Output);
            Assert.Contains("UTF-8", _scenario.Work.Output);
        }
        finally
        {
            // .NET cannot delete it.
            await ChildProcess.RunAsync("sh", ["-c", "rm -rf attempts/*/checkout/artifacts"], _scenario.Work.PathOf(""), TimeSpan.FromSeconds(30));
        }
    }

    // Attempts 10
    [Fact]
    public async Task ValidEvidenceOfAnotherRunIsFound()
    {
        var candidate = await _scenario.AllowedCandidate();
        Assert.Equal(0, await _scenario.Run(candidate));
        TestFiles.Copy(Path.Combine(_scenario.Folder, _scenario.Record.Evidence!.Path), _scenario.Work.PathOf("other.json"));
        TestFolder.Delete(_scenario.Folder);
        _scenario.During("check", "cp \"$here/other.json\" \"$(ls artifacts/runs/*/evidence.json)\"");

        await RequireStop(candidate, "recheck");
    }

    // Attempts 10
    [Theory]
    [InlineData("build", "exit 1")]
    [InlineData("test", "")]
    public async Task AChangeInTheJudgeIsFoundAlsoWhenTheCandidateIsBlocked(string command, string shell)
    {
        _scenario.Report("faulty.trx", exitCode: 2);
        _scenario.During(command, $"echo x >> \"$here/judge/scripts/check.sh\"; {shell}");

        await RequireStop(await _scenario.AllowedCandidate(), "recheck");
    }

    // Attempts 11
    [Fact]
    public async Task AnInterruptedAttemptStaysIncompleteAndIsNotReused()
    {
        var candidate = await _scenario.AllowedCandidate();
        _scenario.During("build", "mkdir \"$here/interrupted\"; cp -R ../attempt.json \"$here/interrupted\"");

        Assert.Equal(0, await _scenario.Run(candidate));

        // The record as it was during the build is what an interruption leaves.
        var interrupted = AttemptScenario.ReadRecord(_scenario.Work.PathOf("interrupted"));
        Assert.Equal(AttemptOutcome.Incomplete, interrupted.Outcome);
        Assert.Null(interrupted.FinishedAtUtc);

        var first = _scenario.Folder;
        TestFiles.Copy(Path.Combine(_scenario.Work.PathOf("interrupted"), "attempt.json"), Path.Combine(first, "attempt.json"), overwrite: true);
        var before = Snapshot(first);
        _scenario.During("build", "");
        Assert.Equal(0, await _scenario.Run(candidate));

        Assert.Equal(before, Snapshot(first));
        Assert.Equal(2, Directory.GetDirectories(_scenario.Attempts).Length);
    }

    // Attempts 13
    [Theory]
    [InlineData("samples/Reservations.Api/program.cs")]
    [InlineData("samples/Reservations.Api/program.cs/Other.cs")]
    [InlineData("samples/Reservations.Api/Sub/A.cs", "samples/Reservations.Api/sub/B.cs")]
    [InlineData(@"samples/Reservations.Api/Caf\303\251.cs", @"samples/Reservations.Api/Cafe\314\201.cs")]
    public async Task FilesThatSomeSystemsCannotTellApartStop(params string[] paths)
    {
        foreach (var path in paths) await _scenario.Work.Stage(path, "program");

        await RequireStop(await _scenario.Export(), "checkout");
    }

    // Attempts 13
    [Fact]
    public async Task APathOfTheApprovedRevisionThatIsNotUtf8StopsBeforeTheBuild()
    {
        await _scenario.Work.Stage(@"docs/a\377b", "docs");
        var approved = await _scenario.Export();
        await _scenario.Work.Git(_scenario.Work.Judge, "fetch", "--quiet", _scenario.Work.Agent, approved);
        await _scenario.Work.Git(_scenario.Work.Judge, "update-ref", "refs/heads/main", approved);
        await _scenario.Work.Git(_scenario.Work.Judge, "read-tree", "HEAD");
        // A Mac cannot have the file, so this says that it is not missing.
        await _scenario.Work.SkipInJudge(@"docs/a\377b");
        await _scenario.Work.AdoptJudge();
        _scenario.Tools = _scenario.Tools with { Revision = approved };

        await RequireStop(await _scenario.AllowedCandidate(), "checkout");

        Assert.Contains(@"docs/a\xffb", _scenario.Work.Output);
        Assert.Equal(["--version"], _scenario.Calls);
    }

    // NuGet tool 29: the message of this tool has the path, so "attempt" gives it.
    [Theory]
    [InlineData("verify")]
    [InlineData("recheck")]
    public async Task ATargetThatIsNotUtf8IsNamed(string step)
    {
        const string Link = "ln -s \"$(printf 'a\\377b')\" docs";
        await _scenario.Work.WithApproved("docs/notes.md", "notes");
        if (step == "verify")
        {
            var made = await ChildProcess.RunAsync("sh", ["-c", Link + "/link"], _scenario.Work.Judge, TimeSpan.FromSeconds(30));
            Assert.Equal(0, made.ExitCode);
            await _scenario.Work.WithApproved("docs/more.md", "more");
        }
        else
        {
            // Git sees no change, so only reading the code again finds it.
            _scenario.During("check", $"git update-index --skip-worktree docs/notes.md; rm -r docs; {Link}; mkdir -p .git/info; echo /docs >> .git/info/exclude");
        }

        _scenario.Tools = _scenario.Tools with { Revision = _scenario.Work.Approved };

        await RequireStop(await _scenario.AllowedCandidate(), step);

        Assert.Contains(step == "verify" ? "'docs/link'" : "'docs'", _scenario.Work.Output);
        Assert.Contains("UTF-8", _scenario.Work.Output);
    }

    // Attempts 14
    [Fact]
    public async Task WhatACommandPrintsStaysInItsLog()
    {
        var candidate = await _scenario.AllowedCandidate();
        foreach (var command in new[] { "check", "test", "build", "restore" })
        {
            _scenario.During(command, "echo INJECTED; echo INJECTED >&2; exit 1");
            Assert.NotEqual(0, await _scenario.Run(candidate));

            var log = _scenario.Record.Steps.Last(step => step.Log is not null).Log!.Path;
            Assert.Contains(log, _scenario.Work.Output);
            Assert.DoesNotContain("INJECTED", _scenario.Work.Output + _scenario.Work.Error);
            Assert.DoesNotContain(_scenario.Record.Reasons, reason => reason.Contains("INJECTED", StringComparison.Ordinal));
            Assert.Contains(Directory.GetFiles(_scenario.Folder, "*.log", SearchOption.AllDirectories),
                file => File.ReadAllText(file).Contains("INJECTED\nINJECTED", StringComparison.Ordinal));
            TestFolder.Delete(_scenario.Folder);
        }
    }

    // Attempts 16
    [Fact]
    public async Task TheJudgeKeepsTheSameFiles()
    {
        var candidate = await _scenario.AllowedCandidate();
        var before = Snapshot(_scenario.Work.Judge);

        Assert.Equal(0, await _scenario.Run(candidate));

        Assert.Equal(before, Snapshot(_scenario.Work.Judge));
    }

    private async Task RequireStop(string candidate, string step)
    {
        Assert.Equal(3, await _scenario.Run(candidate));
        Assert.Equal(AttemptOutcome.Stopped, _scenario.Record.Outcome);
        Assert.Equal([$"attempt-stopped:{step}"], _scenario.Record.Reasons);
        Assert.Equal(step, Names()[^1]);
        Assert.Contains("Problem:", _scenario.Work.Output);
    }

    private string[] Names() => [.. _scenario.Record.Steps.Select(step => step.Name)];

    private static string[] Snapshot(string folder) =>
    [
        .. Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(file => $"{file} {AttemptScenario.Hash(file)}"),
    ];

    // Reviews 12 has the same rule for a review: what ran in the checkout can leave a link where the record is written.
    [Fact]
    public async Task ALinkBesideTheRecordIsNotFollowed()
    {
        _scenario.During("check", "echo kept > \"$here/victim\"; ln -s \"$here/victim\" ../attempt.json.new");

        Assert.Equal(0, await _scenario.Run(await _scenario.AllowedCandidate()));

        Assert.Equal("kept\n", File.ReadAllText(_scenario.Work.PathOf("victim")));
        Assert.Null(new FileInfo(Path.Combine(_scenario.Folder, "attempt.json")).LinkTarget);
        Assert.Equal(AttemptOutcome.ReadyForReview, _scenario.Record.Outcome);
    }
}
