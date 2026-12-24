using VerdictTrail.Core;

namespace VerdictTrail.Workspace;

/// <summary>Tells whether saved evidence still describes the code and files on disk.</summary>
public sealed class EvidenceChecker
{
    /// <summary>The decision that stands now: what the run reported plus any problem found since.</summary>
    /// <exception cref="InvalidInputException">A file the evidence names cannot be read.</exception>
    /// <exception cref="ToolException">The state of the code could not be read.</exception>
    public static async Task<Decision> CheckAsync(Repository repository, Evidence evidence) =>
        (await CaptureAsync(repository)).Check(evidence).Decision;

    /// <param name="environment">Variables to set or remove for Git.</param>
    internal static async Task<Decision> CheckAsync(
        Repository repository, Evidence evidence, IReadOnlyDictionary<string, string?> environment) =>
        new EvidenceChecker(repository, await CodeState.ReadAsync(repository, environment: environment)).Check(evidence).Decision;

    private readonly Repository repository;
    private readonly string tree;

    private EvidenceChecker(Repository repository, CodeState snapshot)
    {
        this.repository = repository;
        tree = snapshot.TreeSha256;
    }

    /// <summary>Reuse a single tree snapshot for the evidence files in one dashboard load.</summary>
    public static async Task<EvidenceChecker> CaptureAsync(Repository repository) =>
        new(repository, await CodeState.ReadAsync(repository));

    public CheckedEvidence Check(Evidence evidence)
    {
        var inputs = evidence.Inputs;
        var criteria = repository.ReadIfExists(inputs.CriteriaPath);
        var links = repository.ReadIfExists(inputs.LinksPath);
        var trx = inputs.TrxPath is null ? null : repository.ReadIfExists(inputs.TrxPath);
        var observations = inputs.ObservationsPath is null ? null : repository.ReadIfExists(inputs.ObservationsPath);

        var problems = EvidenceCheck.FindProblems(
            evidence,
            new CurrentState(tree, criteria?.Sha256, links?.Sha256, trx?.Sha256, observations?.Sha256));

        // Evidence that is stale or imported can also be rewritten. Only its own inputs are needed to tell.
        if (criteria is not null && links is not null
            && criteria.Sha256 == inputs.CriteriaSha256
            && links.Sha256 == inputs.LinksSha256
            && trx?.Sha256 == inputs.TrxSha256
            && observations?.Sha256 == inputs.ObservationsSha256
            && !FollowsFromItsInputs(evidence, criteria, links, trx, observations))
        {
            problems = [.. problems, Reasons.TamperedOrCorrupt];
        }

        // Problems are added to what the run already reported: a blocked run never becomes acceptable.
        string[] reasons = [.. evidence.Decision.Reasons.Union(problems)];
        var decision = new Decision(reasons.Length == 0 ? evidence.Decision.Status : DecisionStatus.Blocked, reasons);
        return new CheckedEvidence(decision,
            criteria?.Sha256 == inputs.CriteriaSha256 ? criteria : null,
            trx?.Sha256 == inputs.TrxSha256 ? trx : null);
    }

    // The files are the ones that were evaluated, so evaluating them again must give the same evidence.
    internal static bool FollowsFromItsInputs(
        Evidence evidence, SourceFile criteria, SourceFile links, SourceFile? trx, SourceFile? observations)
    {
        var exitCode = evidence.Inputs.TestExitCode;
        var recomputed = EvidenceComposer.Compose(
            evidence.RunId,
            evidence.CreatedAtUtc,
            evidence.Subject,
            evidence.Execution,
            new SpecificationFiles(Specification.Parse(criteria.Text, links.Text), criteria, links),
            // An import may lack the exit code. Only a run made by this tool lacks it because of a timeout.
            new TestReport(trx, observations, exitCode, TimedOut: exitCode is null && evidence.Source == EvidenceSource.Generated));
        return recomputed.ToJson() == evidence.ToJson();
    }
}

/// <summary>Only files matching the evidence may supply text and test counts.</summary>
public sealed record CheckedEvidence(Decision Decision, SourceFile? Criteria, SourceFile? Report);
