using VerdictTrail.Core;

namespace VerdictTrail.Workspace;

/// <summary>Tells whether saved evidence still describes the code and files on disk.</summary>
public static class EvidenceChecker
{
    /// <summary>The decision that stands now: what the run reported plus any problem found since.</summary>
    /// <exception cref="InvalidInputException">A file the evidence names cannot be read.</exception>
    /// <exception cref="ToolException">The state of the code could not be read.</exception>
    public static async Task<Decision> CheckAsync(Repository repository, Evidence evidence)
    {
        var inputs = evidence.Inputs;
        var criteria = repository.ReadIfExists(inputs.CriteriaPath);
        var links = repository.ReadIfExists(inputs.LinksPath);
        var trx = inputs.TrxPath is null ? null : repository.ReadIfExists(inputs.TrxPath);
        var observations = inputs.ObservationsPath is null ? null : repository.ReadIfExists(inputs.ObservationsPath);
        var code = await CodeState.ReadAsync(repository);

        var problems = EvidenceCheck.FindProblems(
            evidence,
            new CurrentState(code.TreeSha256, criteria?.Sha256, links?.Sha256, trx?.Sha256, observations?.Sha256));
        if (problems.Count == 0 && !FollowsFromItsInputs(evidence, criteria!, links!, trx, observations))
        {
            problems = [Reasons.TamperedOrCorrupt];
        }

        // Problems are added to what the run already reported: a blocked run never becomes acceptable.
        string[] reasons = [.. evidence.Decision.Reasons.Union(problems)];
        return new Decision(reasons.Length == 0 ? evidence.Decision.Status : DecisionStatus.Blocked, reasons);
    }

    // The files are the ones that were evaluated, so evaluating them again must give the same evidence.
    private static bool FollowsFromItsInputs(
        Evidence evidence, SourceFile criteria, SourceFile links, SourceFile? trx, SourceFile? observations)
    {
        var exitCode = evidence.Inputs.TestExitCode;
        var recomputed = EvidenceComposer.Compose(
            evidence.RunId,
            evidence.CreatedAtUtc,
            evidence.Subject,
            evidence.Execution,
            new SpecificationFiles(Specification.Parse(criteria.Text, links.Text), criteria, links),
            new TestReport(trx, observations, exitCode, TimedOut: exitCode is null));
        return recomputed.ToJson() == evidence.ToJson();
    }
}
