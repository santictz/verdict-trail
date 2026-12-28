using System.Diagnostics;
using System.Security.Cryptography;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

/// <summary>A disposable repository where only artifacts exist alongside an empty commit.</summary>
public abstract class EvidenceFolder : IDisposable
{
    protected readonly string root = Directory.CreateTempSubdirectory("verdict-trail-").FullName;
    protected const string Folder = "artifacts/runs/test";
    protected const string Report = Folder + "/results.trx";

    public void Dispose() => TestFolder.Delete(root);

    // Without maintenance, which "git commit" can leave running while the test deletes the folder.
    protected void Git(params string[] arguments)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = root };
        foreach (var argument in (string[])["-c", "maintenance.auto=false", .. arguments]) start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    protected SourceFile Write(string path, string value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, path))!);
        File.WriteAllText(Path.Combine(root, path), value);
        return new Repository(root).Read(path);
    }

    protected SourceFile Copy(string path) =>
        Write("artifacts/" + path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path)));

    protected void CommitNothing()
    {
        StartRepository();
        Directory.CreateDirectory(Path.Combine(root, ".git/info"));
        File.WriteAllText(Path.Combine(root, ".git/info/exclude"), "/artifacts/\nbin/\nobj/\n");
        Git("-c", "user.email=test@example.invalid", "-c", "user.name=Test", "-c", "commit.gpgsign=false",
            "commit", "--allow-empty", "--quiet", "-m", "empty");
    }

    protected void StartRepository() => Git("init", "--quiet");

    /// <summary>Evidence of a run whose own tests passed, compared with an approved revision.</summary>
    /// <param name="approvedReport">The report that the approved tests gave.</param>
    protected Evidence MakeApproved(string approvedReport, int approvedExitCode, params CheckDifference[] differences)
    {
        const string criteria = "specs/reservations/criteria.json", links = "specs/reservations/links.json";
        var current = Make(Copy(criteria), Copy(links), Write(Report, Shared("fixtures/trx/correct.trx")));
        var approved = Make(
            Write($"{Folder}/approved/criteria.json", Shared(criteria)), Write($"{Folder}/approved/links.json", Shared(links)),
            Write($"{Folder}/approved/results.trx", Shared($"fixtures/trx/{approvedReport}")), exitCode: approvedExitCode);
        var suite = Specification.Parse(Shared(criteria), Shared(links)).Suite;
        return current with
        {
            RunId = "test",
            Subject = current.Subject! with { Commit = new string('c', 40), Variant = EvidenceSubject.RealCode },
            Execution = current.Execution! with { SuitePath = suite },
            Approved = new ApprovedRun(new string('a', 40), new string('b', 64), ["samples/Reservations.Api/"], differences,
                suite, approved.Inputs, BuildFailed: false, approved.Criteria),
            Decision = DecisionPolicy.WithApprovedChecks(current.Decision, differences, approved.Decision.Reasons),
        };

        static string Shared(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path));
    }

    protected static Evidence Make(SourceFile criteria, SourceFile links, SourceFile report,
        SourceFile? observations = null, string variant = "Corrected", int exitCode = 0)
    {
        var results = TrxReader.Read(new MemoryStream(report.Content));
        var spec = Specification.Parse(criteria.Text, links.Text);
        var items = CriterionEvaluator.Evaluate(spec, results, ObservationsReader.Read(observations?.Text ?? ""));
        return new("same-id", DateTimeOffset.UnixEpoch, EvidenceSource.Generated,
            new("abc123", false, // A tree without files: only the version of the format, as the README says.
                Convert.ToHexStringLower(SHA256.HashData("verdict-trail-tree\u00002\n"u8)), variant),
            new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "10", "1", "demo", null),
            new(spec.SpecVersion, criteria.RelativePath, criteria.Sha256, links.RelativePath, links.Sha256,
                report.RelativePath, report.Sha256, observations?.RelativePath, observations?.Sha256, exitCode), items,
            DecisionPolicy.Decide(items, results.Count, exitCode, EvidenceSource.Generated, false));
    }
}
