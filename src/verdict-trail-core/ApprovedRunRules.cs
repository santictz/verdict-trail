using System.Text;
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
        Require(
            evidence.Criteria.Concat(approved.Criteria).All(
                item => item.Status == CriterionEvaluator.ToStatus(item.Tests, item.UnlistedCases)),
            "the status of a criterion does not follow from its tests");
        RequireInputs(evidence, approved);
        RequireDifferences(evidence, approved);
        Require(FollowsDecision(evidence, approved), "the decision does not follow from the rest");
    }

    private static void RequireInputs(Evidence evidence, ApprovedRun approved)
    {
        var folder = $"artifacts/runs/{evidence.RunId}/";
        RequireFiles(evidence.Inputs, folder);
        RequireFiles(approved.Inputs, $"{folder}approved/");
        Require(
            approved.Inputs.CriteriaPath == $"{folder}approved/criteria.json" && approved.Inputs.LinksPath == $"{folder}approved/links.json",
            "its specification must be in the folder of the run");
        Require(HasResults(evidence.Criteria, evidence.Inputs), "the current run has no results");
        Require(
            approved.BuildFailed
                ? approved.Inputs is { TrxPath: null, ObservationsPath: null, TestExitCode: null } && approved.Criteria.Count == 0
                : HasResults(approved.Criteria, approved.Inputs),
            "a build that failed has no results, and one that did not has them");
    }

    private static void RequireFiles(EvidenceInputs inputs, string folder)
    {
        Require(
            inputs.TrxPath is null == inputs.TrxSha256 is null
                && inputs.ObservationsPath is null == inputs.ObservationsSha256 is null
                && (inputs.TrxPath is null || inputs.TrxPath == $"{folder}results.trx")
                && (inputs.ObservationsPath is null || inputs.ObservationsPath == $"{folder}observations.jsonl"),
            "the results must be in the folder of the run");
        Require(
            new[] { inputs.CriteriaSha256, inputs.LinksSha256, inputs.TrxSha256, inputs.ObservationsSha256 }.All(
                hash => hash is null || Sha256().IsMatch(hash)),
            "the hash of each file must be a SHA-256 in lowercase");
    }

    // Only a suite that ran out of time leaves no report, and then it is as if no test had run.
    private static bool HasResults(IReadOnlyList<CriterionResult> criteria, EvidenceInputs inputs) =>
        criteria.Count > 0 && (inputs.TrxPath is not null || (inputs.TestExitCode is null && FoundNoTest(criteria)));

    private static bool FoundNoTest(IReadOnlyList<CriterionResult> criteria) => criteria.All(
        item => item.UnlistedCases.Count == 0 && item.Tests.All(test => test.Outcome == TestOutcome.Missing));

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
                    DifferenceKind.Specification => IsOneOf(
                        AgentScope.ReadOrdinaryPath(new TreeChange(TreeChange.RegularFileMode, TreeChange.RegularFileMode, path!)),
                        evidence.Inputs.CriteriaPath, evidence.Inputs.LinksPath),
                    // The run needs these in the approved revision.
                    DifferenceKind.New => !IsOneOf(
                        difference.Path,
                        [.. new[] { evidence.Inputs.CriteriaPath, evidence.Inputs.LinksPath, approved.SuitePath }.Select(
                            needed => PrintedPath.Of(Encoding.UTF8.GetBytes(needed)))]),
                    _ => true,
                },
                $"'{difference.Path}' cannot be of that kind");
        }

        static bool IsOneOf(string? path, params string[] others) => others.Contains(path);
    }

    private static bool FollowsDecision(Evidence evidence, ApprovedRun approved)
    {
        IEnumerable<IReadOnlyList<string>> alone = approved.BuildFailed
            ? [[Reasons.BuildFailed]]
            : PossibleDecisions(approved.Criteria, approved.Inputs).Select(decision => decision.Reasons);
        return PossibleDecisions(evidence.Criteria, evidence.Inputs).Any(current => alone.Any(reasons =>
        {
            var expected = DecisionPolicy.WithApprovedChecks(current, approved.Differences, reasons);
            return expected.Status == evidence.Decision.Status && expected.Reasons.SequenceEqual(evidence.Decision.Reasons);
        }));
    }

    // Only the report has the number of tests. It can be none when no linked test was in it.
    private static IEnumerable<Decision> PossibleDecisions(IReadOnlyList<CriterionResult> criteria, EvidenceInputs inputs)
    {
        int[] counts = inputs.TrxPath is null ? [0] : FoundNoTest(criteria) ? [0, 1] : [1];
        return counts.Select(count => DecisionPolicy.Decide(
            criteria, count, inputs.TestExitCode, EvidenceSource.Generated, timedOut: inputs.TestExitCode is null));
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
