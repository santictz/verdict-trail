namespace VerdictTrail.Core;

/// <summary>Hashes of what is on disk now. A file that no longer exists is null.</summary>
public sealed record CurrentState(
    string TreeSha256, string? CriteriaSha256, string? LinksSha256, string? TrxSha256, string? ObservationsSha256);

public static class EvidenceCheck
{
    /// <summary>Why recorded evidence does not describe the current state. Empty when it does.</summary>
    public static IReadOnlyList<string> FindProblems(Evidence evidence, CurrentState current)
    {
        var inputs = evidence.Inputs;
        var problems = new List<string>();

        if (evidence.Subject is null)
        {
            problems.Add(Reasons.NotBoundToCode);
        }
        else if (evidence.Subject.TreeSha256 != current.TreeSha256
            || inputs.CriteriaSha256 != current.CriteriaSha256
            || inputs.LinksSha256 != current.LinksSha256)
        {
            problems.Add(Reasons.Stale);
        }

        if (inputs.TrxSha256 != current.TrxSha256 || inputs.ObservationsSha256 != current.ObservationsSha256)
        {
            problems.Add(Reasons.TamperedOrCorrupt);
        }

        return problems;
    }
}
