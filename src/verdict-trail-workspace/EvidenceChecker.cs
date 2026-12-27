using System.Security.Cryptography;
using System.Text;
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
        var files = Read(inputs);
        var (criteria, links, trx, observations) = files;

        var problems = EvidenceCheck.FindProblems(
            evidence,
            new CurrentState(tree, criteria?.Sha256, links?.Sha256, trx?.Sha256, observations?.Sha256));

        // Nobody edits the files of the approved run while working, so a change there is never stale evidence.
        var approved = evidence.Approved is null ? null : Read(evidence.Approved.Inputs);
        if (approved is not null && !approved.Match(evidence.Approved!.Inputs))
        {
            problems = [.. problems, Reasons.TamperedOrCorrupt];
        }
        // Evidence that is stale or imported can also be rewritten. Only its own inputs are needed to tell.
        else if ((files.Match(inputs) && !FollowsFromItsInputs(evidence, criteria!, links!, trx, observations))
            || (approved is not null && !ApprovedRunFollows(evidence, approved, files)))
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

    // The files are the ones that were evaluated, so evaluating them again must give the same evidence. Of evidence with an
    // approval, only what the current run found.
    internal static bool FollowsFromItsInputs(
        Evidence evidence, SourceFile criteria, SourceFile links, SourceFile? trx, SourceFile? observations)
    {
        var exitCode = evidence.Inputs.TestExitCode;
        var files = new SpecificationFiles(Specification.Parse(criteria.Text, links.Text), criteria, links);
        var recomputed = EvidenceComposer.Compose(
            evidence.RunId,
            evidence.CreatedAtUtc,
            evidence.Subject,
            evidence.Execution,
            files,
            // An import may lack the exit code. Only a run made by this tool lacks it because of a timeout.
            new TestReport(trx, observations, exitCode, TimedOut: exitCode is null && evidence.Source == EvidenceSource.Generated));
        return (recomputed with { Approved = evidence.Approved, Decision = evidence.Approved is null ? recomputed.Decision : evidence.Decision })
            .ToJson() == evidence.ToJson();
    }

    // Apart from the current run, because the current criteria and links can change later and these files cannot.
    private static bool ApprovedRunFollows(Evidence evidence, InputFiles approvedFiles, InputFiles currentFiles)
    {
        var approved = evidence.Approved!;
        var specification = Specification.Parse(approvedFiles.Criteria!.Text, approvedFiles.Links!.Text);
        if (!IsKindPossible(approved, evidence.Inputs.CriteriaPath, evidence.Inputs.CriteriaSha256, approvedFiles.Criteria)
            || !IsKindPossible(approved, evidence.Inputs.LinksPath, evidence.Inputs.LinksSha256, approvedFiles.Links)
            || (currentFiles.Match(evidence.Inputs)
                && approved.Differences.Any(difference => difference.Kind == DifferenceKind.Specification)
                && !ApprovedChecks.OnlyGrew(specification, Specification.Parse(currentFiles.Criteria!.Text, currentFiles.Links!.Text))))
        {
            return false;
        }

        // A current report that changed is already a reason, whatever its number of tests is.
        var testCount = currentFiles.Trx is { } trx && trx.Sha256 == evidence.Inputs.TrxSha256
            ? TrxReader.Read(new MemoryStream(trx.Content)).Count
            : 0;
        var exitCode = evidence.Inputs.TestExitCode;
        var current = evidence with
        {
            Decision = DecisionPolicy.Decide(evidence.Criteria, testCount, exitCode, evidence.Source, timedOut: exitCode is null),
        };
        var approvedExitCode = approved.Inputs.TestExitCode;
        var recomputed = EvidenceComposer.WithApproved(
            current,
            new ApprovedComparison(approved.Revision, approved.ApprovalSha256, approved.AllowedPaths, approved.Differences),
            new SpecificationFiles(specification, approvedFiles.Criteria, approvedFiles.Links),
            approved.BuildFailed
                ? null
                : new TestReport(approvedFiles.Trx, approvedFiles.Observations, approvedExitCode, TimedOut: approvedExitCode is null));
        return recomputed.ToJson() == evidence.ToJson();
    }

    // What the evidence says about the criteria or the links, next to their two versions. The mode is not kept, so a file with
    // the same bytes can still be a change.
    private static bool IsKindPossible(ApprovedRun approved, string path, string currentSha256, SourceFile approvedFile)
    {
        var isSame = currentSha256 == approvedFile.Sha256;
        return approved.Differences.FirstOrDefault(difference => difference.Path == PrintedPath.Of(Encoding.UTF8.GetBytes(path)))?.Kind switch
        {
            null => isSame || (ConvertedText.Of(approvedFile.Content) is { } converted
                && currentSha256 == Convert.ToHexStringLower(SHA256.HashData(converted))),
            DifferenceKind.Specification => !isSame,
            _ => true,
        };
    }

    private InputFiles Read(EvidenceInputs inputs) => new(
        repository.ReadIfExists(inputs.CriteriaPath),
        repository.ReadIfExists(inputs.LinksPath),
        inputs.TrxPath is null ? null : repository.ReadIfExists(inputs.TrxPath),
        inputs.ObservationsPath is null ? null : repository.ReadIfExists(inputs.ObservationsPath));
}

/// <summary>What is on disk now for each file that the evidence names. Null when it is not there.</summary>
internal sealed record InputFiles(SourceFile? Criteria, SourceFile? Links, SourceFile? Trx, SourceFile? Observations)
{
    public bool Match(EvidenceInputs inputs) =>
        Criteria is not null && Links is not null
        && Criteria.Sha256 == inputs.CriteriaSha256
        && Links.Sha256 == inputs.LinksSha256
        && Trx?.Sha256 == inputs.TrxSha256
        && Observations?.Sha256 == inputs.ObservationsSha256;
}

/// <summary>Only files matching the evidence may supply text and test counts.</summary>
public sealed record CheckedEvidence(Decision Decision, SourceFile? Criteria, SourceFile? Report);
