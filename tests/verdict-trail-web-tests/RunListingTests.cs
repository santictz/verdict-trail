using VerdictTrail.Core;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// Run review 20, and the rows of 21 and 22
public class RunListingTests
{
    private static readonly IReadOnlyList<RunSummary> Runs = RunListExamples.Runs;

    private static RunListPage Show(RunQuery query) => RunListing.Show(Runs, RunListExamples.Unreadable, query);

    [Fact]
    public void TheExampleHasTheShapeThatTheSpecDescribes()
    {
        Assert.Equal(17, Runs.GroupBy(run => run.RunId).Count(group => group.Count() == 2));
        Assert.Equal(69, Runs.Select(run => run.Key).Distinct().Count());
        Assert.Equal(Runs, Runs.OrderByDescending(run => run.CreatedAtUtc).ThenBy(run => run.Key, StringComparer.Ordinal));
    }

    // Run review 20a and 20c
    [Fact]
    public void SixtyNineRunsTakeSixPagesOfTwelve()
    {
        var pages = Enumerable.Range(1, 6).Select(number => Show(new(Page: number))).ToArray();
        Assert.Equal([12, 12, 12, 12, 12, 9], pages.Select(page => page.Rows.Count));
        Assert.Equal(Runs, pages.SelectMany(page => page.Rows).Select(row => row.Run));
        Assert.All(pages, page => Assert.Equal((69, 6, 69, 66, 3),
            (page.Matches, page.PageCount, page.All, page.Blocked, page.Ready)));
        Assert.Equal(13, pages[0].Unreadable.Count);
    }

    // Run review 20h
    [Theory]
    [InlineData(99, 6)]
    [InlineData(0, 1)]
    public void APageThatDoesNotExistBecomesTheNearest(int asked, int shown) =>
        Assert.Equal(shown, Show(new(Page: asked)).Page);

    // Run review 20b
    [Fact]
    public void SearchCoversTheWholeSnapshotBeforePaging()
    {
        var page = Show(new(Search: RunListExamples.Row41.RunId));
        Assert.Contains(RunListExamples.Row41, page.Rows.Select(row => row.Run));
        Assert.Equal((1, 1), (page.Page, page.PageCount));
        Assert.Equal((69, 66, 3), (page.All, page.Blocked, page.Ready));
    }

    [Theory]
    [InlineData("INCLUSIVE-end 14:32", "run-100")]
    [InlineData("  imported \t report ", "run-096")]
    [InlineData("generated production 12:58:07", "run-098")]
    [InlineData("2026-12-21 reservations/links.json run-099", "run-099")]
    public void EveryTermMustAppearSomewhere(string search, string id)
    {
        var page = Show(new(Search: search));
        Assert.Equal(id, Assert.Single(page.Rows).Run.RunId);
        Assert.Empty(Show(new(Search: search + " nothing-has-this")).Rows);
    }

    [Fact]
    public void SearchFindsTheMappingInTheTitleAndTheVisibleKeyPrefix()
    {
        Assert.Equal(17, Show(new(Search: "links-missing-ac01")).Matches);

        var twins = new[] { RunListExamples.Make(1, RunListExamples.Ready, id: "same"), RunListExamples.Make(2, RunListExamples.Ready, id: "same") };
        Assert.Equal(twins[1], Assert.Single(RunListing.Show(twins, [], new(Search: twins[1].Key[..8])).Rows).Run);
        // A key that is not on screen is not a search field.
        Assert.Empty(RunListing.Show(twins[..1], [], new(Search: twins[0].Key[..8])).Rows);
    }

    // Run review 20c
    [Fact]
    public void ARunRecordedAsReadyAndNowStaleCountsAsBlocked()
    {
        var stale = RunListExamples.Make(1, RunListExamples.Blocked(Reasons.Stale), recorded: RunListExamples.Ready);
        Assert.Equal((1, 0), (RunListing.Show([stale], [], new()).Blocked, RunListing.Show([stale], [], new()).Ready));
        Assert.Empty(RunListing.Show([stale], [], new(VerdictFilter.Ready)).Rows);
        Assert.Single(RunListing.Show([stale], [], new(VerdictFilter.Blocked)).Rows);
    }

    // Run review 20d
    [Fact]
    public void AReasonFindsARunThatHasItAsASecondaryCause()
    {
        var page = Show(new(Reason: Reasons.Stale));
        Assert.Contains(page.Rows, row => row.Run == Runs[0] && row.Primary!.Code == RunListExamples.Failed);
        Assert.Equal(Runs.Count(run => run.Current.Reasons.Contains(Reasons.Stale)), page.Matches);
    }

    // Run review 20h
    [Fact]
    public void AReasonThatNoRunHasStaysChosenAndMatchesNothing()
    {
        var page = Show(new(Reason: "tool-timeout"));
        Assert.Equal((0, 1, 1), (page.Matches, page.Page, page.PageCount));
        Assert.Contains(page.ReasonOptions, option => option.Code == "tool-timeout");
        Assert.DoesNotContain(Show(new()).ReasonOptions, option => option.Code == "tool-timeout");
    }

    // Run review 20e and 20f
    [Fact]
    public void FiltersCorrectEachOtherAndReturnToTheFirstPage()
    {
        var current = new RunQuery(VerdictFilter.Blocked, Reasons.Stale, "links", 3);
        Assert.Equal(current with { Page = 4 }, RunListing.Correct(current, current with { Page = 4 }));
        Assert.Equal(current with { Search = "x", Page = 1 }, RunListing.Correct(current, current with { Search = "x" }));
        Assert.Equal(new(VerdictFilter.Ready, null, "links"),
            RunListing.Correct(current, current with { Verdict = VerdictFilter.Ready }));

        var ready = new RunQuery(VerdictFilter.Ready, Page: 2);
        Assert.Equal(new(VerdictFilter.All, Reasons.Stale), RunListing.Correct(ready, ready with { Reason = Reasons.Stale }));
        Assert.Equal(new(), RunListing.Correct(current, new()));
    }

    // Run review 23b and 23c
    [Fact]
    public void ARunIsFoundOnThePageWhereTheFiltersPutIt()
    {
        var key = RunListExamples.Row41.Key;
        Assert.Equal(4, RunListing.PageOf(Runs, new(), key));
        var blocked = new RunQuery(VerdictFilter.Blocked);
        Assert.Contains(RunListExamples.Row41,
            Show(blocked with { Page = RunListing.PageOf(Runs, blocked, key)!.Value }).Rows.Select(row => row.Run));
        Assert.Null(RunListing.PageOf(Runs, new(VerdictFilter.Ready), key));
        Assert.Null(RunListing.PageOf(Runs, new(), "gone"));
    }

    // Run review 21a and 22a, and the synthetic cases
    [Fact]
    public void ARowHasTheLabelOfTheSnapshotAndItsMainCause()
    {
        var rows = Show(new()).Rows;
        Assert.Equal(new("demo-fault:inclusive-end · 14:32:07", null), rows[0].Label);
        Assert.Equal((new RunCause(RunListExamples.Failed, "AC-01 failed"), 2), (rows[0].Primary, rows[0].MoreCauses));
        Assert.Equal(("Evidence does not match its inputs", 1), (rows[5].Primary!.Text, rows[5].MoreCauses));
        Assert.Equal((null, 0), (rows[2].Primary, rows[2].MoreCauses));

        // A filter that hides the other mapping does not change the title.
        var pair = Assert.Single(Show(new(Search: "links-missing-ac01 " + Runs[8].RunId)).Rows);
        Assert.EndsWith(" · links-missing-ac01", pair.Label.Title, StringComparison.Ordinal);
    }

    [Fact]
    public void ABlockedRunWithoutReasonsHasNoCause()
    {
        var row = Assert.Single(RunListing.Show([RunListExamples.Make(1, RunListExamples.Blocked())], [], new()).Rows);
        Assert.Equal((null, 0), (row.Primary, row.MoreCauses));
    }

    [Fact]
    public void AnEmptyListHasOnePageAndNoOptions()
    {
        var page = RunListing.Show([], RunListExamples.Unreadable, new());
        Assert.Equal((0, 0, 1, 1), (page.All, page.Matches, page.Page, page.PageCount));
        Assert.Empty(page.ReasonOptions);
    }
}
