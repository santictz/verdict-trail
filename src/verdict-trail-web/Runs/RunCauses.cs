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

    // A cause goes before its effect: a timeout or an empty report leaves the criteria unverified.
    private static (int Rank, string Text) Describe(string code)
    {
        // Codes with a detail need text after the colon. Without it they are unknown, like any other.
        var colon = code.IndexOf(':');
        var (name, detail) = colon > 0 && !string.IsNullOrWhiteSpace(code[(colon + 1)..]) ? (code[..(colon + 1)], code[(colon + 1)..]) : (code, "");
        return name switch
        {
            Reasons.TamperedOrCorrupt => (1, "Evidence does not match its inputs"),
            "criterion-failed:" when detail != "" => (2, $"{detail} failed"),
            "tool-timeout" => (3, "The run timed out"),
            "no-tests-discovered" => (4, "No tests were discovered"),
            "criterion-unverified:" when detail != "" => (5, $"{detail} unverified"),
            "criterion-ambiguous:" when detail != "" => (6, $"{detail} has unlisted test cases"),
            "test-exit-code-unknown" => (7, "The test process exit code is unknown"),
            "test-process-exit-code:" when detail != "" => (8, $"The test process exited with code {detail}"),
            Reasons.NotBoundToCode => (9, "The report is not bound to this code"),
            Reasons.Stale => (10, "Code or specification inputs changed after the run"),
            _ => (11, code),
        };
    }
}
