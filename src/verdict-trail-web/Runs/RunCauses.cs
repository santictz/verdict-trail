using VerdictTrail.Core;

namespace VerdictTrail.Web.Runs;

/// <summary>Order and wording of the reasons on screen. It changes no decision and no code.</summary>
public static class RunCauses
{
    /// <returns>Every reason, with the one that explains the most first. Equal ranks keep their order.</returns>
    public static IReadOnlyList<RunCause> For(Decision decision) => Sort(decision.Reasons);

    /// <returns>Distinct causes, by rank and then by code.</returns>
    public static IReadOnlyList<RunCause> Options(IEnumerable<string> codes) =>
        Sort(codes.Distinct().Order(StringComparer.Ordinal));

    private static RunCause[] Sort(IEnumerable<string> codes) =>
        [.. codes.Select(code => (Code: code, Known: Describe(code))).OrderBy(item => item.Known.Rank)
            .Select(item => new RunCause(item.Code, item.Known.Text))];

    private const int CriterionFailed = 2;
    private const int Unknown = 14;

    // A cause goes before its effect: a timeout or an empty report leaves the criteria unverified.
    private static (int Rank, string Text) Describe(string code)
    {
        // Codes with a detail need text after the colon. Without it they are unknown, like any other.
        var colon = code.IndexOf(':');
        var (name, detail) = colon > 0 && !string.IsNullOrWhiteSpace(code[(colon + 1)..]) ? (code[..(colon + 1)], code[(colon + 1)..]) : (code, "");
        return name switch
        {
            // Only one level. The reasons of the approved run never come from another approved run.
            $"{Reasons.ApprovedChecks}:" when detail != "" && !detail.StartsWith($"{Reasons.ApprovedChecks}:", StringComparison.Ordinal) =>
                DescribeApproved(code, detail),
            $"{Reasons.ChecksChanged}:" when detail != "" => (5, $"{detail} is not as approved"),
            Reasons.TamperedOrCorrupt => (1, "Evidence does not match its inputs"),
            "criterion-failed:" when detail != "" => (CriterionFailed, $"{detail} failed"),
            "tool-timeout" => (6, "The run timed out"),
            "no-tests-discovered" => (7, "No tests were discovered"),
            "criterion-unverified:" when detail != "" => (8, $"{detail} unverified"),
            "criterion-ambiguous:" when detail != "" => (9, $"{detail} has unlisted test cases"),
            "test-exit-code-unknown" => (10, "The test process exit code is unknown"),
            "test-process-exit-code:" when detail != "" => (11, $"The test process exited with code {detail}"),
            Reasons.NotBoundToCode => (12, "The report is not bound to this code"),
            Reasons.Stale => (13, "Code or specification changed, or the run is from an earlier version"),
            _ => (Unknown, code),
        };
    }

    private static (int Rank, string Text) DescribeApproved(string code, string reason)
    {
        if (reason == Reasons.BuildFailed) return (4, "The code does not compile with the approved tests");
        var (rank, text) = Describe(reason);
        return rank == Unknown ? (Unknown, code) : (rank == CriterionFailed ? 3 : rank, $"{text} with the approved tests");
    }
}
