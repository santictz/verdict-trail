namespace VerdictTrail.Core;

public enum DecisionStatus
{
    Blocked,
    ReadyForReview,
}

/// <summary>Where the test results came from: a run made by this tool, or a report it was handed.</summary>
public enum EvidenceSource
{
    Generated,
    Imported,
}

public sealed record Decision(DecisionStatus Status, IReadOnlyList<string> Reasons);

public static class DecisionPolicy
{
    /// <summary>Blocks on any doubt and keeps every reason, not only the first one.</summary>
    public static Decision Decide(
        IReadOnlyList<CriterionResult> criteria,
        int testCount,
        int? testExitCode,
        EvidenceSource source,
        bool timedOut = false)
    {
        var reasons = new List<string>();

        foreach (var criterion in criteria)
        {
            switch (criterion.Status)
            {
                case CriterionStatus.Failed:
                    reasons.Add($"criterion-failed:{criterion.CriterionId}");
                    break;
                case CriterionStatus.Unverified:
                    reasons.Add($"criterion-unverified:{criterion.CriterionId}");
                    break;
            }

            if (criterion.UnlistedCases.Count > 0)
            {
                reasons.Add($"criterion-ambiguous:{criterion.CriterionId}");
            }
        }

        if (testCount == 0)
        {
            reasons.Add("no-tests-discovered");
        }

        if (testExitCode is null)
        {
            reasons.Add("test-exit-code-unknown");
        }
        else if (testExitCode != 0)
        {
            reasons.Add($"test-process-exit-code:{testExitCode}");
        }

        if (source == EvidenceSource.Imported)
        {
            reasons.Add(Reasons.NotBoundToCode);
        }

        if (timedOut)
        {
            reasons.Add(Reasons.ToolTimeout);
        }

        return From(reasons);
    }

    /// <summary>Adds what the approved checks say to the decision of the current run. Nothing they accept removes a reason.</summary>
    /// <param name="approvedReasons">Those of the run with the approved tests alone.</param>
    public static Decision WithApprovedChecks(
        Decision current, IEnumerable<CheckDifference> differences, IEnumerable<string> approvedReasons) => From(
        [
            .. current.Reasons,
            .. differences.Where(difference => difference.Blocks).Select(difference => $"{Reasons.ChecksChanged}:{difference.Path}"),
            .. approvedReasons.Select(reason => $"{Reasons.ApprovedChecks}:{reason}"),
        ]);

    private static Decision From(IReadOnlyList<string> reasons) =>
        new(reasons.Count == 0 ? DecisionStatus.ReadyForReview : DecisionStatus.Blocked, reasons);
}
