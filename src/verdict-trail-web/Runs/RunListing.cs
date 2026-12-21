namespace VerdictTrail.Web.Runs;

/// <summary>Filters and pages one snapshot. It reads no file and no human decision.</summary>
public static class RunListing
{
    public const int PageSize = 12;

    /// <summary>Applies the rules between filters to what the person asked for.</summary>
    public static RunQuery Correct(RunQuery current, RunQuery next) => throw new NotImplementedException();

    /// <param name="runs">The whole snapshot, newest first.</param>
    public static RunListPage Show(
        IReadOnlyList<RunSummary> runs, IReadOnlyList<UnreadableRun> unreadable, RunQuery query) =>
        throw new NotImplementedException();

    /// <returns>The page with that run, or null when it is gone or the filters leave it out.</returns>
    public static int? PageOf(IReadOnlyList<RunSummary> runs, RunQuery query, string key) =>
        throw new NotImplementedException();
}
