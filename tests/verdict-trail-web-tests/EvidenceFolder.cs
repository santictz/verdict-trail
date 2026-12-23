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

    public void Dispose() => Directory.Delete(root, true);

    // Without maintenance, which "git commit" can leave running while the test deletes the folder.
    private void Git(params string[] arguments)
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
        Git("init", "--quiet");
        Git("-c", "user.email=test@example.invalid", "-c", "user.name=Test", "-c", "commit.gpgsign=false",
            "commit", "--allow-empty", "--quiet", "-m", "empty");
    }

    protected static Evidence Make(SourceFile criteria, SourceFile links, SourceFile report,
        SourceFile? observations = null, string variant = "Corrected", int exitCode = 0)
    {
        var results = TrxReader.Read(new MemoryStream(report.Content));
        var spec = Specification.Parse(criteria.Text, links.Text);
        var items = CriterionEvaluator.Evaluate(spec, results, ObservationsReader.Read(observations?.Text ?? ""));
        return new("same-id", DateTimeOffset.UnixEpoch, EvidenceSource.Generated,
            new("abc123", false, Convert.ToHexStringLower(SHA256.HashData(Array.Empty<byte>())), variant),
            new(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "10", "1", "demo", null),
            new(spec.SpecVersion, criteria.RelativePath, criteria.Sha256, links.RelativePath, links.Sha256,
                report.RelativePath, report.Sha256, observations?.RelativePath, observations?.Sha256, exitCode), items,
            DecisionPolicy.Decide(items, results.Count, exitCode, EvidenceSource.Generated, false));
    }
}
