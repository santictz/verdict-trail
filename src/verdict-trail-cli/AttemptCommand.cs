using System.Reflection;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>The programs and limits of an attempt. Tests stand in for them.</summary>
/// <param name="Revision">The commit that this verifier was built from, or null when the build did not record it.</param>
internal sealed record AttemptTools(
    string? Revision, string Git, string Dotnet, string Bash, TimeSpan CommandTimeout, TimeSpan SharedChecksTimeout)
{
    public static AttemptTools Installed { get; } = new(
        RevisionIn(typeof(AttemptTools).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion),
        "git", "dotnet", "bash", TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15));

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
        var approved = await ApprovedWork.ReadAsync(options, judge, git);
        var files = ReadSpecification(judge, approved.Scope, options);
        var folder = AttemptsFolder.Find(judge, options);
        if (tools.Revision != approved.Scope.ApprovedRevision)
        {
            throw new ToolException("This verifier was not built from the approved revision. Build the judge checkout again.");
        }

        var attempt = await Attempt.StartAsync(folder, judge, approved, files, git, tools);
        var record = await attempt.RunAsync();

        await output.WriteLineAsync($"  Attempt:   {record.AttemptId}");
        await output.WriteLineAsync($"  Candidate: {record.CandidateRevision}");
        await output.WriteLineAsync($"  Outcome:   {ToText(record.Outcome)}");
        foreach (var reason in record.Reasons)
        {
            await output.WriteLineAsync($"    - {SummaryPrinter.Clean(reason)}");
        }

        if (attempt.Problem is { } problem)
        {
            await output.WriteLineAsync($"  Problem:   {problem}");
        }

        if (record.Steps.LastOrDefault(step => step.Result != AttemptStepResult.Passed)?.Log is { } log)
        {
            await output.WriteLineAsync($"  Log:       {attempt.PathOf(log.Path)}");
        }

        await output.WriteLineAsync($"  Saved to:  {attempt.PathOf(Attempt.RecordName)}");
        return ExitCodes.For(record.Outcome);
    }

    // What decides the verdict has to exist before anything is created, where the agent may not change it.
    private static SpecificationFiles ReadSpecification(Repository judge, AgentScope scope, Options options)
    {
        var criteria = options.Required("--criteria");
        var links = options.Required("--links");
        var files = SpecificationFiles.Read(judge, criteria, links);
        var suite = files.Specification.Suite;
        if (!File.Exists(judge.Resolve(suite)))
        {
            throw new InvalidInputException($"Suite '{suite}' does not exist.");
        }

        foreach (var path in new[] { criteria, links, suite })
        {
            if (scope.Opens(judge.ToRelative(Path.Combine(judge.Root, path))) || scope.Opens(judge.ToRelative(judge.Resolve(path))))
            {
                throw new InvalidInputException($"'{path}' is in a folder that the agent may change.");
            }
        }

        return files;
    }

    private static string ToText(AttemptOutcome outcome) => outcome switch
    {
        AttemptOutcome.ReadyForReview => "READY FOR REVIEW",
        AttemptOutcome.Blocked => "BLOCKED. The agent may correct it.",
        AttemptOutcome.NeedsPerson => "NEEDS A PERSON. The candidate changes something outside the approved scope.",
        _ => "STOPPED. The attempt could not be completed, so a person has to look at it.",
    };
}
