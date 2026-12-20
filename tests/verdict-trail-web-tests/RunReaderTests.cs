using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Run review 1–10. Only artifacts exist alongside an empty commit.
public sealed class RunReaderTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("verdict-trail-").FullName;
    private const string Folder = "artifacts/runs/test";
    private const string Report = Folder + "/results.trx";

    public void Dispose() => Directory.Delete(root, true);

    private void Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = root };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private SourceFile Write(string path, string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, path))!);
        File.WriteAllText(Path.Combine(root, path), value);
        return new Repository(root).Read(path);
    }

    private SourceFile Copy(string path) =>
        Write("artifacts/" + path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path)));

    private void CommitNothing()
    {
        Git("init", "--quiet");
        Git("-c", "user.email=test@example.invalid", "-c", "user.name=Test", "-c", "commit.gpgsign=false",
            "commit", "--allow-empty", "--quiet", "-m", "empty");
    }

    private static Evidence Make(SourceFile criteria, SourceFile links, SourceFile report)
    {
        var results = TrxReader.Read(new MemoryStream(report.Content));
        var spec = Specification.Parse(criteria.Text, links.Text);
        var items = CriterionEvaluator.Evaluate(spec, results, ObservationsReader.Read(""));
        return new("same-id", DateTimeOffset.UnixEpoch, EvidenceSource.Generated,
            new("abc123", false, Convert.ToHexStringLower(SHA256.HashData(Array.Empty<byte>())), "Corrected"),
            new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "10", "1", "demo", null),
            new(spec.SpecVersion, criteria.RelativePath, criteria.Sha256, links.RelativePath, links.Sha256,
                Report, report.Sha256, null, null, 0), items,
            DecisionPolicy.Decide(items, results.Count, 0, EvidenceSource.Generated, false));
    }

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
