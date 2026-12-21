namespace VerdictTrail.Web.Runs;

/// <summary>Compares two runs of one snapshot. It reads no file and adds no verdict of its own.</summary>
public static class RunComparer
{
    public static ComparisonChoices? Choices(RunSnapshot snapshot, string key) => null;

    public static RunComparison Compare(RunSnapshot snapshot, string before, string after) => new(null, null, null, []);
}
