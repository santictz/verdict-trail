using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>The limit of specs/agent-workflow/corrections.md in <c>attempt</c>. A script stands in for the SDK.</summary>
public sealed class CorrectionLimitTests : IAsyncLifetime
{
    private AttemptScenario _scenario = null!;

    public async ValueTask InitializeAsync() => _scenario = await AttemptScenario.CreateAsync();

    public ValueTask DisposeAsync()
    {
        _scenario?.Dispose();
        return ValueTask.CompletedTask;
    }

    // Corrections 1 and 5
    [Fact]
    public async Task TheThirdBlockedAttemptIsForAPersonAndAFourthDoesNotStart()
    {
        Assert.Equal(1, await _scenario.RunNew("one"));
        Assert.Contains("Corrections left: 2", _scenario.Work.Output);
        Assert.Equal(1, await _scenario.RunNew("two"));
        Assert.Contains("Corrections left: 1", _scenario.Work.Output);
        Assert.Equal(4, await _scenario.RunNew("three"));
        Assert.Contains("Corrections left: 0", _scenario.Work.Output);
        Assert.DoesNotContain("The agent may correct it", _scenario.Work.Output);
        Assert.Equal(3, _scenario.Records.Count(record => record.Outcome == AttemptOutcome.Blocked));

        await RequireNotStarted("four");
    }

    // Corrections 1 and 5
    [Fact]
    public async Task TheSecondCorrectionCanBeReady()
    {
        Assert.Equal(1, await _scenario.RunNew("one"));
        Assert.Equal(1, await _scenario.RunNew("two"));
        Assert.Equal(0, await _scenario.RunNew("three", ready: true));
        Assert.Contains("Corrections left: 0", _scenario.Work.Output);

        await RequireNotStarted("four");
    }

    // Corrections 2
    [Fact]
    public async Task AReadyAttemptCountsAndSoDoesTheSameCommit()
    {
        Assert.Equal(0, await _scenario.RunNew("one", ready: true));
        Assert.Contains("Corrections left: 2", _scenario.Work.Output);
        _scenario.Report("faulty.trx", exitCode: 2);
        var candidate = await _scenario.AllowedCandidate("two");
        Assert.Equal(1, await _scenario.Run(candidate));
        Assert.Equal(4, await _scenario.Run(candidate));

        await RequireNotStarted("three");
    }

    // Corrections 3
    [Fact]
    public async Task OnlyTheVerdictsOfTheSameApprovalCount()
    {
        Assert.Equal(1, await _scenario.RunNew("one"));
        Assert.Equal(1, await _scenario.RunNew("two"));

        // Neither a stop, nor an interruption, nor a change outside the scope.
        _scenario.During("restore", "exit 1");
        Assert.Equal(3, await _scenario.RunNew("three"));
        Assert.DoesNotContain("Corrections left", _scenario.Work.Output);
        _scenario.During("restore", "");
        var stopped = _scenario.Records[^1];
        AddRecord(stopped with
        {
            AttemptId = "20200101T000000Z-00000000", FinishedAtUtc = null, Outcome = AttemptOutcome.Incomplete, Reasons = [], Steps = [],
        });
        await _scenario.Work.Stage("scripts/check.sh");
        Assert.Equal(4, await _scenario.Run(await _scenario.Export()));
        Assert.DoesNotContain("Corrections left", _scenario.Work.Output);
        await _scenario.Work.Git(_scenario.Work.Agent, "reset", "--quiet", "--hard", "HEAD^");

        // The same content in another file is the same approval.
        _scenario.Approval = _scenario.Work.PathOf("copied.json");
        TestFiles.Copy(_scenario.Work.Approval, _scenario.Approval);
        Assert.Equal(4, await _scenario.RunNew("four"));
        await RequireNotStarted("five");

        _scenario.Approval = null;
        _scenario.Work.Approve(GuardScenario.Allowed, "samples/Other/");
        Assert.Equal(1, await _scenario.RunNew("six"));
        Assert.Contains("Corrections left: 2", _scenario.Work.Output);
    }

    // Corrections 4
    [Theory]
    [InlineData("00000000T000000Z-00000000", "")]
    [InlineData("00000000T000000Z-00000000", "{\"INJECTED\": 1}")]
    [InlineData("99999999T999999Z-ffffffff", "{}")]
    public async Task ARecordThatCannotBeReadStops(string id, string content)
    {
        Assert.Equal(0, await _scenario.RunNew("one", ready: true));
        var folder = Directory.CreateDirectory(Path.Combine(_scenario.Attempts, id)).FullName;
        await File.WriteAllTextAsync(Path.Combine(folder, "attempt.json"), content, TestContext.Current.CancellationToken);

        Assert.Equal(3, await _scenario.RunNew("two"));

        Assert.Contains(id, _scenario.Work.Error);
        Assert.DoesNotContain("INJECTED", _scenario.Work.Error);
        Assert.Equal(2, Directory.GetDirectories(_scenario.Attempts).Length);
    }

    // Corrections 4
    [Fact]
    public async Task ARecordInTheFolderOfAnotherAttemptStops()
    {
        Assert.Equal(1, await _scenario.RunNew("one"));
        const string id = "20200101T000000Z-00000000";
        var original = Path.Combine(_scenario.Folder, "attempt.json");
        Directory.CreateDirectory(Path.Combine(_scenario.Attempts, id));
        TestFiles.Copy(original, Path.Combine(_scenario.Attempts, id, "attempt.json"));

        Assert.Equal(3, await _scenario.RunNew("two"));
        Assert.Contains(id, _scenario.Work.Error);
    }

    // Corrections 4
    [Fact]
    public async Task ARecordThatIsAFolderStops()
    {
        Directory.CreateDirectory(Path.Combine(_scenario.Attempts, "20200101T000000Z-00000000", "attempt.json"));

        Assert.Equal(3, await _scenario.RunNew("one"));
    }

    // Corrections 4
    [Fact]
    public async Task FoldersThatAreNotAttemptsWithARecordChangeNothing()
    {
        Directory.CreateDirectory(Path.Combine(_scenario.Attempts, "20200101T000000Z-00000000"));
        var other = Directory.CreateDirectory(Path.Combine(_scenario.Attempts, "notes")).FullName;
        await File.WriteAllTextAsync(Path.Combine(other, "attempt.json"), "{", TestContext.Current.CancellationToken);

        Assert.Equal(1, await _scenario.RunNew("one"));
        Assert.Contains("Corrections left: 2", _scenario.Work.Output);
    }

    private void AddRecord(AttemptRecord record)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_scenario.Attempts, record.AttemptId)).FullName;
        File.WriteAllText(Path.Combine(folder, "attempt.json"), record.ToJson());
    }

    private async Task RequireNotStarted(string content)
    {
        var (folders, calls) = (Directory.GetDirectories(_scenario.Attempts).Length, _scenario.Calls.Length);
        Assert.Equal(4, await _scenario.RunNew(content));
        Assert.Contains("NOT STARTED", _scenario.Work.Output);
        Assert.Equal(folders, Directory.GetDirectories(_scenario.Attempts).Length);
        Assert.Equal(calls, _scenario.Calls.Length);
    }
}
