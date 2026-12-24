using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>An attempt that is ready, and what a person does to have it reviewed.</summary>
internal sealed class ReviewScenario : IDisposable
{
    private ReviewScenario(AttemptScenario attempts) => Attempts = attempts;

    public AttemptScenario Attempts { get; }

    public GuardScenario Work => Attempts.Work;

    /// <summary>The attempt under review, by its full path.</summary>
    public string Folder { get; private set; } = "";

    public string Id => Path.GetFileName(Folder);

    public string Packet => Path.Combine(Folder, "review-packet.md");

    public string Review => Path.Combine(Folder, "review.json");

    public string SavedAnswer => Path.Combine(Folder, "review.md");

    public string Answer => Work.PathOf("answer.md");

    public AttemptRecord Attempt => AttemptScenario.ReadRecord(Folder);

    public static async Task<ReviewScenario> CreateAsync(string? rules = "Look for defects.\n")
    {
        var scenario = new ReviewScenario(await AttemptScenario.CreateAsync(rules is null ? [] : [("REVIEW.md", rules)]));
        try
        {
            await scenario.Work.Stage(AttemptScenario.Program, "changed\n");
            await scenario.NewAttempt();
            return scenario;
        }
        catch
        {
            scenario.Dispose();
            throw;
        }
    }

    /// <summary>Verifies what is staged, and makes that attempt the one under review.</summary>
    public async Task NewAttempt(int exitCode = 0)
    {
        Attempts.Report(exitCode == 0 ? "correct.trx" : "faulty.trx", exitCode == 0 ? 0 : 2);
        var before = Directory.GetDirectories(Attempts.Attempts);
        Assert.Equal(exitCode, await Attempts.Run(await Attempts.Export()));
        Folder = Assert.Single(Directory.GetDirectories(Attempts.Attempts).Except(before));
    }

    public Task<int> WritePacket(string? id = null) => Work.InJudge(Attempts.Tools, "review-packet",
        "--approval", Work.Approval, "--attempts", Attempts.Attempts, "--attempt", id ?? Id);

    public Task<int> Record(string? answer = null, string? reviewer = null) =>
        Work.InJudge(Attempts.Tools, ["review-record", .. RecordOptions(answer ?? Answer, reviewer ?? "Neon")]);

    /// <summary>Records the usual answer, which the command can only read with this function.</summary>
    public Task<int> RecordWith(Func<string, TimeSpan, Task<byte[]>> readAnswer) => ReviewRecordCommand.RunAsync(
        RecordOptions(Answer, "Neon"), new Repository(Work.Judge), TextWriter.Null, Attempts.Tools, readAnswer);

    private string[] RecordOptions(string answer, string reviewer) =>
    [
        "--approval", Work.Approval, "--attempts", Attempts.Attempts, "--attempt", Id, "--reviewer", reviewer, "--answer", answer,
    ];

    public async Task<int> RecordText(string text)
    {
        await File.WriteAllTextAsync(Answer, text);
        return await Record();
    }

    public string Ending(string verdict) => $"VERDICT: {verdict}\nHEAD: {Attempt.CandidateRevision}\n";

    public string PacketText => File.ReadAllText(Packet);

    /// <summary>Changes the evidence and its hash in the record, as code that ran in the checkout could do.</summary>
    public void ForgeEvidence(Func<Evidence, Evidence> change)
    {
        var record = Attempt;
        var path = Path.Combine(Folder, record.Evidence!.Path);
        File.WriteAllText(path, change(Evidence.Parse(File.ReadAllText(path))).ToJson());
        Save(record with { Evidence = record.Evidence with { Sha256 = AttemptScenario.Hash(path) } });
    }

    public void Save(AttemptRecord record) => File.WriteAllText(Path.Combine(Folder, "attempt.json"), record.ToJson());

    /// <summary>A Git that first runs these shell commands when its arguments contain the given text.</summary>
    public void DuringGit(string arguments, string shell) => Attempts.Tools = Attempts.Tools with
    {
        Git = Attempts.Script("git-stand-in", $"#!/bin/sh\ncase \"$*\" in\n  *'{arguments}'*) {shell};;\nesac\nexec git \"$@\""),
    };

    /// <summary>Runs shell commands in the attempt's folder.</summary>
    public async Task Shell(string commands)
    {
        var result = await ChildProcess.RunAsync("sh", ["-c", commands], Folder, TimeSpan.FromSeconds(30));
        Assert.True(result.ExitCode == 0, Encoding.UTF8.GetString(result.Error));
    }

    /// <summary>The files of the attempt's folder, without those inside its checkout.</summary>
    public string[] Files => [.. Directory.GetFiles(Folder).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];

    public static string Quote(string text) => new StringBuilder("| ").Append(text).Append('\n').ToString();

    public void Dispose() => Attempts.Dispose();
}
