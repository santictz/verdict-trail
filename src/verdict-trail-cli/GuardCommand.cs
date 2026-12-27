using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// Compares an agent's commit with the revision that a person approved. Runs from a separate checkout of that
/// revision, and only reads the commit from a bundle: the agent's repository is never opened.
/// </summary>
internal static class GuardCommand
{
    public static async Task<int> RunAsync(string[] args, Repository judge, TextWriter output, AttemptTools tools)
    {
        var git = new GitRunner(tools.Git);
        var approved = await ApprovedWork.ReadAsync(new Options(args, "--approval", "--bundle", "--revision"), judge, git, attempt: false);
        approved.RequirePortableVerifier(tools);

        using var candidate = await CandidateRepository.OpenAsync(
            git, approved.Bundle, approved.Scope.ApprovedRevision, approved.Candidate);
        var problems = approved.Scope.FindProblems(await candidate.CompareAsync());

        await output.WriteLineAsync($"  Approved:  {approved.Scope.ApprovedRevision}");
        await output.WriteLineAsync($"  Candidate: {approved.Candidate}");
        await output.WriteLineAsync(problems.Count == 0
            ? "  Scope:     RESPECTED. The candidate can be verified."
            : "  Scope:     EXCEEDED. A person has to review these changes:");
        foreach (var problem in problems)
        {
            await output.WriteLineAsync($"    - {problem}");
        }

        return problems.Count == 0 ? ExitCodes.ReadyForReview : ExitCodes.Blocked;
    }
}
