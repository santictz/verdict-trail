using System.Globalization;
using VerdictTrail.Core;

namespace VerdictTrail.Web.Runs;

/// <summary>Filters and pages one snapshot. It reads no file and no human decision.</summary>
public static class RunListing
{
    public const int PageSize = 12;

    /// <summary>Applies the rules between filters to what the person asked for.</summary>
    public static RunQuery Correct(RunQuery current, RunQuery next)
    {
        if (next.Verdict != current.Verdict) next = next with { Reason = null };
        else if (next.Reason != current.Reason && next.Reason is not null && next.Verdict == VerdictFilter.Ready)
            next = next with { Verdict = VerdictFilter.All };

        return next with { Page = 1 } == current with { Page = 1 } ? next : next with { Page = 1 };
    }

    /// <param name="runs">The whole snapshot, newest first.</param>
    public static RunListPage Show(
        IReadOnlyList<RunSummary> runs, IReadOnlyList<UnreadableRun> unreadable, RunQuery query)
    {
        var labels = RunLabels.For(runs);
        var matches = Filter(runs, labels, query);
        var pageCount = Math.Max(1, (matches.Count + PageSize - 1) / PageSize);
        var page = Math.Clamp(query.Page, 1, pageCount);
        var ready = runs.Count(IsReady);
        var codes = runs.SelectMany(run => run.Current.Reasons);

        return new([.. matches.Skip((page - 1) * PageSize).Take(PageSize).Select(run => Row(run, labels[run.Key]))],
            matches.Count, page, pageCount, runs.Count, runs.Count - ready, ready,
            RunCauses.Options(query.Reason is null ? codes : codes.Append(query.Reason)), unreadable);
    }

    /// <returns>The page with that run, or null when it is gone or the filters leave it out.</returns>
    public static int? PageOf(IReadOnlyList<RunSummary> runs, RunQuery query, string key)
    {
        var index = Filter(runs, RunLabels.For(runs), query).FindIndex(run => run.Key == key);
        return index < 0 ? null : index / PageSize + 1;
    }

    private static bool IsReady(RunSummary run) => run.Current.Status == DecisionStatus.ReadyForReview;

    private static RunRow Row(RunSummary run, RunLabel label)
    {
        var causes = RunCauses.For(run.Current);
        return new(run, label, causes.Count > 0 ? causes[0] : null, Math.Max(0, causes.Count - 1));
    }

    private static List<RunSummary> Filter(
        IReadOnlyList<RunSummary> runs, IReadOnlyDictionary<string, RunLabel> labels, RunQuery query)
    {
        var terms = query.Search.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return [.. runs.Where(run =>
            (query.Verdict == VerdictFilter.All || IsReady(run) == (query.Verdict == VerdictFilter.Ready))
            && (query.Reason is null || run.Current.Reasons.Contains(query.Reason))
            && terms.All(term => Fields(run, labels[run.Key]).Any(field => field.Contains(term, StringComparison.OrdinalIgnoreCase))))];
    }

    private static string[] Fields(RunSummary run, RunLabel label) =>
        [label.Title, run.RunId, run.LinksPath,
            run.CreatedAtUtc.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            run.CreatedAtUtc.UtcDateTime.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
            run.Source.ToString(), run.Variant ?? "", label.KeyPrefix ?? ""];
}
