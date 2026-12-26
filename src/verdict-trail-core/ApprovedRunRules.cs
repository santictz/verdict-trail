using System.Text.RegularExpressions;

namespace VerdictTrail.Core;

/// <summary>Refuses evidence with an approval that the command could not have written, before anybody trusts a part of it.</summary>
internal static partial class ApprovedRunRules
{
    /// <exception cref="InvalidInputException">It contradicts itself.</exception>
    public static void Require(Evidence evidence)
    {
        var approved = evidence.Approved!;
        Require(evidence.Source == EvidenceSource.Generated, "imported evidence cannot have it");
        Require(AgentScope.IsRevision(approved.Revision), "the revision must be a full commit SHA in lowercase");
        Require(Sha256().IsMatch(approved.ApprovalSha256), "the hash of the approval must be a SHA-256 in lowercase");
        AgentScope.RequireFolders(approved.AllowedPaths, "evidence: approved");
        foreach (var suite in new[] { approved.SuitePath, evidence.Execution!.SuitePath })
        {
            ApprovedChecks.RequireClosed(approved.AllowedPaths, evidence.Inputs.CriteriaPath, evidence.Inputs.LinksPath, suite);
        }

        Require(
            evidence.Criteria.Concat(approved.Criteria).All(item => item is not null && item.Tests.All(test => test is not null)),
            "a criterion or a test is null");
        RequireInputs(evidence.RunId, approved);
        RequireDifferences(evidence, approved);
        Require(FollowsDecision(evidence, approved), "the decision does not follow from the rest");
    }

    private static void RequireInputs(string runId, ApprovedRun approved)
    {
        var inputs = approved.Inputs;
        var folder = $"artifacts/runs/{runId}/approved/";
        Require(
            inputs.CriteriaPath == $"{folder}criteria.json" && inputs.LinksPath == $"{folder}links.json"
                && inputs.TrxPath is null == inputs.TrxSha256 is null
                && inputs.ObservationsPath is null == inputs.ObservationsSha256 is null
                && (inputs.TrxPath is null || inputs.TrxPath == $"{folder}results.trx")
                && (inputs.ObservationsPath is null || inputs.ObservationsPath == $"{folder}observations.jsonl"),
            "its files must be in the folder of the run");
        Require(
            approved.BuildFailed
                ? inputs is { TrxPath: null, ObservationsPath: null, TestExitCode: null } && approved.Criteria.Count == 0
                : approved.Criteria.Count > 0 && (inputs.TrxPath is not null || inputs.TestExitCode is null),
            "a build that failed has no results, and one that did not has them");
    }

    private static void RequireDifferences(Evidence evidence, ApprovedRun approved)
    {
        var suite = ApprovedChecks.FolderOf(approved.SuitePath);
        byte[]? previous = null;
        foreach (var difference in approved.Differences)
        {
            var path = difference is null ? null : PrintedPath.Read(difference.Path);
            Require(path is { Length: > 0 }, "a difference has a path that this tool does not print");
            Require(previous is null || PrintedPath.ByBytes.Compare(previous, path) < 0, "the differences are repeated or out of order");
            previous = path;
            Require(
                difference!.Kind switch
                {
                    DifferenceKind.NewTest => ApprovedChecks.IsNewTest(
                        new TreeChange(TreeChange.AbsentMode, TreeChange.RegularFileMode, path!), suite),
                    DifferenceKind.Specification =>
                        difference.Path == evidence.Inputs.CriteriaPath || difference.Path == evidence.Inputs.LinksPath,
                    _ => true,
                },
                $"'{difference.Path}' cannot be of that kind");
        }
    }

    private static bool FollowsDecision(Evidence evidence, ApprovedRun approved)
    {
        IEnumerable<IReadOnlyList<string>> alone = approved.BuildFailed
            ? [[Reasons.BuildFailed]]
            : PossibleDecisions(approved.Criteria, approved.Inputs.TestExitCode).Select(decision => decision.Reasons);
        return PossibleDecisions(evidence.Criteria, evidence.Inputs.TestExitCode).Any(current => alone.Any(reasons =>
        {
            var expected = DecisionPolicy.WithApprovedChecks(current, approved.Differences, reasons);
            return expected.Status == evidence.Decision.Status && expected.Reasons.SequenceEqual(evidence.Decision.Reasons);
        }));
    }

    // Only the report has the number of tests. It can be none when no linked test was in it.
    private static IEnumerable<Decision> PossibleDecisions(IReadOnlyList<CriterionResult> criteria, int? exitCode)
    {
        int[] counts = criteria.All(item => item.Tests.All(test => test.Outcome == TestOutcome.Missing)) ? [0, 1] : [1];
        return counts.Select(count => DecisionPolicy.Decide(criteria, count, exitCode, EvidenceSource.Generated, timedOut: exitCode is null));
    }

    private static void Require(bool condition, string problem)
    {
        if (!condition)
        {
            throw new InvalidInputException($"evidence: approved: {problem}.");
        }
    }

    [GeneratedRegex(@"\A[0-9a-f]{64}\z")]
    private static partial Regex Sha256();
}
