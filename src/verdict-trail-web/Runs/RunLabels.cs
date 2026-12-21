namespace VerdictTrail.Web.Runs;

/// <summary>Names runs. It needs the whole snapshot, so a filter or a page never changes a name.</summary>
public static class RunLabels
{
    /// <returns>One label for each evidence key.</returns>
    public static IReadOnlyDictionary<string, RunLabel> For(IReadOnlyList<RunSummary> runs) =>
        throw new NotImplementedException();
}
