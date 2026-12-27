using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>The programs and limits of an attempt. Tests stand in for them.</summary>
/// <param name="CopyTimeout">For each file that the agent's code can replace, such as a bundle.</param>
/// <param name="Revision">The commit that this verifier was built from, or null when the build did not record it.</param>
internal sealed record AttemptTools(
    string? Revision, string Git, string Dotnet, string Bash, TimeSpan CommandTimeout, TimeSpan SharedChecksTimeout,
    TimeSpan CopyTimeout)
{
    public TimeSpan MutationTimeout { get; init; } = TimeSpan.FromMinutes(30);

    public static AttemptTools Installed { get; } = new(
        RevisionIn(ToolVersion.Full),
        "git", "dotnet", "bash", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(1));

    /// <summary>The SDK writes the version as "0.2.0+(commit)".</summary>
    public static string? RevisionIn(string? version) =>
        version?.Split('+') is [_, var revision] && AgentScope.IsRevision(revision) ? revision : null;
}

/// <summary>
/// Compares a candidate as <c>guard</c> does, verifies that same commit in its own checkout with this verifier, and
/// leaves a record. Runs from the judge checkout. See specs/agent-workflow/attempts.md.
/// </summary>
internal static class AttemptCommand
{
    public static async Task<int> RunAsync(string[] args, Repository judge, TextWriter output, AttemptTools tools)
    {
        var options = new Options(args, "--criteria", "--links", "--approval", "--bundle", "--revision", "--attempts");
        var git = new GitRunner(tools.Git);
        var approved = await ApprovedWork.ReadAsync(options, judge, git, attempt: true);
        var setup = approved.Portable is { } portable
            ? new AttemptSetup(portable.Files, AttemptsFolder.Find(judge, options))
            : AttemptSetup.Read(judge, approved.Scope, options, tools);
        if (approved.Portable is { } external)
        {
            await external.RequireReadyAsync(judge, tools.Git);
            approved.RequirePortableVerifier(tools);
        }

        if (OperatingSystem.IsWindows() && tools.Bash == AttemptTools.Installed.Bash)
        {
            tools = tools with { Bash = await GitBash.FindAsync(git, judge.Root) };
        }

        var records = await AttemptsFolder.ReadRecordsAsync(setup.Folder, approved.ApprovalSha256, approved.Portable is null ? 1 : 2);
        var limit = new CorrectionLimit(records, approved.ApprovalSha256);
        if (limit.AttemptsLeft == 0)
        {
            await output.WriteLineAsync($"  Candidate: {approved.Candidate}");
            await output.WriteLineAsync("  Outcome:   NOT STARTED. This approval has no corrections left, so a person continues.");
            return ExitCodes.NeedsPerson;
        }

        var attempt = await Attempt.StartAsync(setup.Folder, judge, approved, setup.Files, git, tools);
        var record = await attempt.RunAsync();
        limit = limit.With(record);

        await output.WriteLineAsync($"  Attempt:   {record.AttemptId}");
        await output.WriteLineAsync($"  Candidate: {record.CandidateRevision}");
        await output.WriteLineAsync($"  Outcome:   {ToText(record.Outcome, limit)}");
        foreach (var reason in record.Reasons)
        {
            await output.WriteLineAsync($"    - {SummaryPrinter.Clean(reason)}");
        }

        if (attempt.Problem is { } problem)
        {
            await output.WriteLineAsync($"  Problem:   {problem}");
        }

        if (attempt.FailedLog is { } log)
        {
            await output.WriteLineAsync($"  Log:       {log}");
        }

        if (CorrectionLimit.IsVerdict(record.Outcome))
        {
            await output.WriteLineAsync($"  Corrections left: {limit.AttemptsLeft}");
        }

        await output.WriteLineAsync($"  Saved to:  {attempt.PathOf(Attempt.RecordName)}");
        return record.Outcome == AttemptOutcome.Blocked && limit.AttemptsLeft == 0
            ? ExitCodes.NeedsPerson
            : ExitCodes.For(record.Outcome);
    }

    private static string ToText(AttemptOutcome outcome, CorrectionLimit limit) => outcome switch
    {
        AttemptOutcome.ReadyForReview => "READY FOR REVIEW",
        AttemptOutcome.Blocked when limit.AttemptsLeft == 0 => "BLOCKED. No corrections are left, so a person continues.",
        AttemptOutcome.Blocked => "BLOCKED. The agent may correct it.",
        AttemptOutcome.NeedsPerson => "NEEDS A PERSON. The candidate changes something outside the approved scope.",
        _ => "STOPPED. The attempt could not be completed, so a person has to look at it.",
    };
}
