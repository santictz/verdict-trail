using VerdictTrail.Core;

namespace VerdictTrail.Web.Runs;

/// <summary>Compares two runs of one snapshot. It reads no file and adds no verdict of its own.</summary>
public static class RunComparer
{
    /// <returns>Null when no run has that key.</returns>
    public static ComparisonChoices? Choices(RunSnapshot snapshot, string key, ChoiceQuery query)
    {
        if (Find(snapshot, key)?.Summary is not { } from) return null;

        // The snapshot is already newest first and the sort keeps that order.
        var labels = RunLabels.For([.. snapshot.Runs.Select(run => run.Summary)]);
        // With so few there is no search field, so nobody could see or remove the search.
        var all = snapshot.Runs.Count - 1;
        var search = all > RunListing.PageSize ? query.Search : "";
        var matches = snapshot.Runs.Select(run => run.Summary)
            .Where(run => run.Key != key && RunListing.Finds(search, run, labels[run.Key]))
            .Select(run => new ComparisonChoice(run, SharesReport(run), Link(run)))
            .OrderByDescending(choice => choice.SameReport).ToArray();
        var (page, pageCount) = RunListing.Pages(matches.Length, query.Page);
        return new(from, [.. RunListing.OnPage(matches, page)], all, matches.Length, page, pageCount);

        bool SharesReport(RunSummary run)
        {
            var (mine, other) = (snapshot.Inputs[key], snapshot.Inputs[run.Key]);
            return Compare(mine.ReportSha256, other.ReportSha256) == Likeness.Same && mine.LinksSha256 != other.LinksSha256;
        }

        // The older run goes before. With the same time, the one the reader came from does.
        string Link(RunSummary run) => run.CreatedAtUtc < from.CreatedAtUtc
            ? $"/compare/{run.Key}/{key}"
            : $"/compare/{key}/{run.Key}";
    }

    public static RunComparison Compare(RunSnapshot snapshot, string before, string after)
    {
        var (left, right) = (Find(snapshot, before), Find(snapshot, after));
        if (left is null || right is null) return new(left?.Summary, right?.Summary, null, []);

        var (mine, other) = (snapshot.Inputs[before], snapshot.Inputs[after]);
        return new(left.Summary, right.Summary,
            new(Compare(mine.TreeSha256, other.TreeSha256),
                Compare(left.Summary.Variant, right.Summary.Variant),
                Compare(mine.CriteriaSha256, other.CriteriaSha256),
                Compare(mine.LinksSha256, other.LinksSha256),
                Compare(mine.ReportSha256, other.ReportSha256)),
            // Edited evidence can repeat an ID, so take the first match, as the detail does.
            [.. right.Criteria.Select(item => Pair(left.Criteria.FirstOrDefault(old => old.Id == item.Id), item)),
                .. left.Criteria.Where(old => right.Criteria.All(item => item.Id != old.Id)).Select(old => Pair(old, null))]);
    }

    private static RunDetail? Find(RunSnapshot snapshot, string key) =>
        snapshot.Runs.FirstOrDefault(run => run.Summary.Key == key);

    private static Likeness Compare(string? before, string? after) =>
        before is null || after is null ? Likeness.Unknown : before == after ? Likeness.Same : Likeness.Different;

    private static CriterionComparison Pair(CriterionView? before, CriterionView? after) =>
        new((after ?? before)!.Id, before, after, (before, after) switch
        {
            (null, _) => CriterionChange.OnlyAfter,
            (_, null) => CriterionChange.OnlyBefore,
            _ => before.Status == after.Status && Tests(before).SequenceEqual(Tests(after))
                && before.UnlistedCases.Order(StringComparer.Ordinal).SequenceEqual(after.UnlistedCases.Order(StringComparer.Ordinal))
                ? CriterionChange.Same : CriterionChange.Changed,
        });

    // The message can carry timings, and the order only says how the mapping was written.
    private static IEnumerable<LinkedTest> Tests(CriterionView view) => view.Tests
        .Select(test => test with { Message = null })
        .OrderBy(test => test.TestId, StringComparer.Ordinal).ThenBy(test => test.Outcome)
        .ThenBy(test => test.Expected, StringComparer.Ordinal).ThenBy(test => test.Observed, StringComparer.Ordinal);
}
