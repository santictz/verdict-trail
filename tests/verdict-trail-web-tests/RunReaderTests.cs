using VerdictTrail.Core;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Run review 1–10.
public sealed class RunReaderTests : EvidenceFolder
{
    [Fact]
    public async Task SharedRunIdDifferentMappingsAndIndependentDamage()
    {
        CommitNothing();
        var reader = new RunReader(new Repository(root));
        var criteria = Copy("specs/reservations/criteria.json");
        var report = Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx")));
        var results = TrxReader.Read(new MemoryStream(report.Content));

        var correct = Make(criteria, Copy("specs/reservations/links.json"), report);
        var key = Write(Folder + "/evidence.json", correct.ToJson()).Sha256;
        Write(Folder + "/evidence-other.json", Make(criteria, Copy("fixtures/demo/links-missing-ac01.json"), report).ToJson());
        Write(Folder + "/evidence-bad.json", """{"schemaVersion":1}""");
        var broken = correct with { Decision = new Decision(DecisionStatus.Blocked, [null!]) };
        Write(Folder + "/evidence-null.json", broken.ToJson());
        Write(Folder + "/nested/evidence.json", "not discoverable");
        var first = await reader.LoadAsync();
        Assert.Equal(2, first.Runs.Count);
        Assert.Equal(2, first.Unreadable.Count);
        Assert.Equal(2, first.Runs.Select(x => x.Summary.Key).Distinct().Count());
        var run = first.Runs.Single(x => x.Summary.Key == key);
        Assert.Equal(DecisionStatus.ReadyForReview, run.Summary.Current.Status);
        Assert.Equal(results.Count, run.Summary.TestCount);
        Assert.NotNull(run.Criteria[0].Text);
        Assert.Equal(CriterionStatus.Unverified, first.Runs.Single(x => x.Summary.Key != key).Criteria[0].Status);

        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        var stale = (await reader.LoadAsync()).Runs.Single(x => x.Summary.Key == key);
        Assert.Contains(Reasons.Stale, stale.Summary.Current.Reasons);
        Assert.Equal(DecisionStatus.ReadyForReview, stale.Summary.Recorded.Status);
        Write(criteria.RelativePath, "new criteria");
        Write(Report, "changed");
        var damaged = (await reader.LoadAsync()).Runs.Single(x => x.Summary.Key == key);
        Assert.Null(damaged.Summary.TestCount);
        Assert.Null(damaged.Criteria[0].Text);
        Assert.Contains(Reasons.TamperedOrCorrupt, damaged.Summary.Current.Reasons);
    }

    // Approved checks 15 and 19
    [Fact]
    public async Task ReadsTheApprovedRunFromTheDisk()
    {
        CommitNothing();
        var evidence = MakeApproved("faulty.trx", 2);
        Write(Folder + "/evidence.json", evidence.ToJson());

        var read = await LoadAsync();
        Assert.Equal(new string('a', 40), read.ApprovedRevision);
        Assert.Equal(["approved-checks:criterion-failed:AC-01", "approved-checks:test-process-exit-code:2"], read.Current.Reasons);

        Write(evidence.Inputs.CriteriaPath, "new criteria");
        Assert.Equal([.. read.Recorded.Reasons, Reasons.Stale], (await LoadAsync()).Current.Reasons);

        // What the approved tests found is taken out, and the file that says it stays.
        var clean = MakeApproved("correct.trx", 0);
        Write(Folder + "/approved/results.trx", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/faulty.trx")));
        Write(Folder + "/evidence.json", (clean with
        {
            Approved = clean.Approved! with { Inputs = clean.Approved.Inputs with { TrxSha256 = evidence.Approved!.Inputs.TrxSha256 } },
        }).ToJson());
        Write(evidence.Inputs.CriteriaPath, "new criteria");
        Assert.Equal([Reasons.Stale, Reasons.TamperedOrCorrupt], (await LoadAsync()).Current.Reasons);

        async Task<RunSummary> LoadAsync() =>
            Assert.Single((await new RunReader(new Repository(root)).LoadAsync()).Runs).Summary;
    }

    // Run review 17, with the failure of a real repository.
    [Fact]
    public async Task ARepositoryWithoutCommitsAsksForTheFirstOne()
    {
        StartRepository();

        var error = await Assert.ThrowsAsync<ToolException>(() => new RunReader(new Repository(root)).LoadAsync());

        Assert.Equal("The repository has no commits. Make a first commit, then retry.", LoadFailure.Describe(error));
    }

    [Fact]
    public async Task ListsTheNewestRunFirst()
    {
        CommitNothing();
        var evidence = Make(Copy("specs/reservations/criteria.json"), Copy("specs/reservations/links.json"),
            Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx"))));
        foreach (var (file, day) in new[] { ("a", 1), ("b", 3), ("c", 0), ("d", 2) })
        {
            Write($"{Folder}/evidence-{file}.json",
                (evidence with { RunId = $"day {day}", CreatedAtUtc = DateTimeOffset.UnixEpoch.AddDays(day) }).ToJson());
        }

        var snapshot = await new RunReader(new Repository(root)).LoadAsync();

        Assert.Equal(["day 3", "day 2", "day 1", "day 0"], snapshot.Runs.Select(run => run.Summary.RunId));
    }

    // Run review 9
    [Fact]
    public async Task HidesPersonalPathsInEveryValueOfALinkedTest()
    {
        CommitNothing();
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var evidence = Make(Copy("specs/reservations/criteria.json"), Copy("specs/reservations/links.json"),
            Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx"))));
        var test = new LinkedTest($"Reads(path: \"{home}/a\")", TestOutcome.Failed, $"at {root}/b", $"{root}/c", $"{home}/d");
        Write(Folder + "/evidence.json", (evidence with
        {
            Criteria = [evidence.Criteria[0] with { Tests = [test], UnlistedCases = [$"Case({home}/e)"] }],
        }).ToJson());

        var shown = Assert.Single((await new RunReader(new Repository(root)).LoadAsync()).Runs).Criteria[0];

        Assert.Equal(new LinkedTest("Reads(path: \"~/a\")", TestOutcome.Failed, "at ./b", "./c", "~/d"), Assert.Single(shown.Tests));
        Assert.Equal("Case(~/e)", Assert.Single(shown.UnlistedCases));
    }

    // Run review 9. The report reader cuts messages at 500 characters before anyone shortens their paths.
    [Fact]
    public void HidesAHomeFolderCutInHalfByTheLimit()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var parent = Path.GetDirectoryName(home)!;
        for (var kept = parent.Length + 2; kept <= home.Length; kept++)
        {
            var message = new string('x', 500 - kept) + home[..kept];
            Assert.Equal(new string('x', 500 - kept) + "~", RunReader.Excerpt(message, root));
        }
    }

    // Run review 9. The home folder is also the start of the repository path.
    [Fact]
    public void HidesARepositoryUnderTheHomeFolderCutInHalfByTheLimit()
    {
        var parent = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "/Code";
        var repository = parent + "/private-project";
        for (var kept = parent.Length + 2; kept <= repository.Length; kept++)
        {
            var message = new string('x', 500 - kept) + repository[..kept];
            Assert.Equal(new string('x', 500 - kept) + ".", RunReader.Excerpt(message, repository));
        }
    }

    [Fact]
    public void KeepsLineBreaksInExcerpts() =>
        Assert.Equal("Values differ\nExpected: Created", RunReader.Excerpt("Values differ\nExpected: Created", root));

    [Fact]
    public void SanitizesExcerptsAndKeepsTheHostIndependent()
    {
        var clean = RunReader.Excerpt(root + "/file\t" + Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
            + "/more\r" + new string('x', 520), root);
        Assert.StartsWith("./file\\u0009~/more\\u000D", clean);
        Assert.Equal(500, clean.Length);
        Assert.DoesNotContain(typeof(RunReader).Assembly.GetReferencedAssemblies(),
            name => name.Name is "verdict-trail" || name.Name!.Contains("Reservations"));
    }
}
