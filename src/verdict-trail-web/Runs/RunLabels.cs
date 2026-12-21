using System.Globalization;
using VerdictTrail.Core;

namespace VerdictTrail.Web.Runs;

/// <summary>Names runs. It needs the whole snapshot, so a filter or a page never changes a name.</summary>
public static class RunLabels
{
    private const int ShortestPrefix = 8;

    /// <returns>One label for each evidence key.</returns>
    public static IReadOnlyDictionary<string, RunLabel> For(IReadOnlyList<RunSummary> runs)
    {
        var titles = runs
            .GroupBy(run => (Base: Base(run), run.CreatedAtUtc.UtcDateTime.Date))
            .SelectMany(group =>
            {
                var severalMappings = group.Select(run => run.LinksPath).Distinct().Count() > 1;
                return group.Select(run => (Run: run, Title: severalMappings
                    ? $"{group.Key.Base} · {Path.GetFileNameWithoutExtension(run.LinksPath)}" : group.Key.Base));
            });

        return titles
            .GroupBy(item => (item.Title, item.Run.CreatedAtUtc.UtcDateTime.Date, item.Run.Source, item.Run.RunId, item.Run.LinksPath))
            .SelectMany(twins =>
            {
                var length = twins.Count() > 1 ? DistinctLength([.. twins.Select(item => item.Run.Key)]) : 0;
                return twins.Select(item => (item.Run.Key, Label: new RunLabel(item.Title, length > 0 ? item.Run.Key[..length] : null)));
            })
            .ToDictionary(item => item.Key, item => item.Label);
    }

    // The variant is shown as recorded.
    private static string Base(RunSummary run)
    {
        var name = run.Source == EvidenceSource.Imported ? "Imported report"
            : string.IsNullOrWhiteSpace(run.Variant) ? "Unknown variant" : run.Variant;
        return string.Create(CultureInfo.InvariantCulture, $"{name} · {run.CreatedAtUtc.UtcDateTime:HH:mm:ss}");
    }

    private static int DistinctLength(IReadOnlyList<string> keys)
    {
        var length = ShortestPrefix;
        while (keys.Select(key => key[..length]).Distinct().Count() < keys.Count) length++;
        return length;
    }
}
