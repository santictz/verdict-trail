using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using VerdictTrail.Core;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// Run review 19 to 22, as the list shows them
public class RunListViewTests : BunitContext
{
    public RunListViewTests() => JSInterop.SetupVoid(BrowserCalls.MoveFocus, _ => true).SetVoidResult();

    private readonly List<RunQuery> queries = [];

    // bUnit forgets the reference of an element when its component renders again.
    private static string? Reference(IElement element) => element.GetAttribute("blazor:elementReference");

    private IRenderedComponent<RunListView> Show(
        IReadOnlyList<RunSummary> runs, IReadOnlyList<UnreadableRun>? unreadable = null, RunQuery? query = null) =>
        Render<RunListView>(p => p
            .Add(v => v.State, new ViewState<RunListPage>.Ready(RunListing.Show(runs, unreadable ?? [], query ?? new())))
            .Add(v => v.Query, query ?? new()).Add(v => v.OnQuery, queries.Add));

    // Run review 19a
    [Fact]
    public void ThirteenUnreadableFilesTakeOneClosedLine()
    {
        var view = Show(RunListExamples.Runs, RunListExamples.Unreadable);
        var disclosure = Assert.Single(view.FindAll("details"));
        Assert.False(disclosure.HasAttribute("open"));
        Assert.Contains("13 unreadable files", disclosure.QuerySelector("summary")!.TextContent);
        Assert.Equal(13, disclosure.QuerySelectorAll("li").Length);
        Assert.All(RunListExamples.Unreadable, issue => Assert.Contains(issue.Path, disclosure.TextContent));
        Assert.Contains("Unsupported schemaVersion 1.", disclosure.TextContent);
        Assert.EndsWith("1 unreadable file", Show(RunListExamples.Runs, RunListExamples.Unreadable.Take(1).ToArray())
            .Find("summary").TextContent.TrimEnd(), StringComparison.Ordinal);
        Assert.Empty(Show(RunListExamples.Runs).FindAll("details"));
    }

    // Run review 19c, NuGet tool 21
    [Fact]
    public void EachEmptyListSaysWhy()
    {
        const string verify = "dotnet verdict-trail verify --criteria <path> --links <path>";
        var nothing = Show([]);
        Assert.Contains("No runs yet", nothing.Markup);
        Assert.Equal(verify, nothing.Find(".empty code").TextContent);
        Assert.DoesNotContain("demo", nothing.Markup);

        var unreadable = Show([], RunListExamples.Unreadable);
        Assert.Contains("No readable runs", unreadable.Markup);
        Assert.Contains("13 unreadable files", unreadable.Markup);
        Assert.DoesNotContain("dotnet", unreadable.Markup);

        // With no readable runs there is nothing to filter.
        Assert.All((IRenderedComponent<RunListView>[])[nothing, unreadable],
            view => Assert.Empty(view.FindAll("input, select, .filter, .total")));

        var none = Show(RunListExamples.Runs, query: new(VerdictFilter.Blocked, Search: "nothing", Page: 1));
        Assert.Contains("No matching runs", none.Markup);
        Assert.DoesNotContain("dotnet", none.Markup);
        none.Find(".clear").Click();
        Assert.Equal(new RunQuery(), Assert.Single(queries));
    }

    // Run review 20f: the button disappears, so focus goes to the search instead of the page body.
    [Fact]
    public void ClearFiltersMovesFocusToTheSearch()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = Show(RunListExamples.Runs, query: new(Search: "nothing"));
        JSInterop.VerifyNotInvoke(BrowserCalls.MoveFocus);
        var search = Reference(view.Find("input"));
        view.Find(".clear").Click();
        Assert.Equal(search, ((ElementReference)JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0]!).Id);
    }

    // Run review 23b and 23c
    [Fact]
    public void EachFocusRequestMovesFocusOnceAndWaitsForTheRuns()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var key = RunListExamples.Runs[3].Key;
        var ready = new ViewState<RunListPage>.Ready(RunListing.Show(RunListExamples.Runs, [], new()));
        var row = new ListFocus(key);
        var view = Render<RunListView>(p => p.Add(v => v.State, new ViewState<RunListPage>.Loading()).Add(v => v.Focus, row));
        JSInterop.VerifyNotInvoke(BrowserCalls.MoveFocus);
        var heading = Reference(view.Find("h1"));

        view.Render(p => p.Add(v => v.State, ready));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find($"a[href='/runs/{key}']"));
        view.Render(p => p.Add(v => v.State, ready).Add(v => v.Focus, row));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);

        view.Render(p => p.Add(v => v.Focus, new ListFocus(null)));
        Assert.Equal(heading, ((ElementReference)JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2)[1].Arguments[0]!).Id);
    }

    // Run review 23b
    [Fact]
    public void OpeningARowTellsThePageWhichOne()
    {
        var opened = new List<string>();
        var view = Show(RunListExamples.Runs);
        view.Render(p => p.Add(v => v.OnOpen, opened.Add));
        view.FindAll("a.run")[2].Click();
        Assert.Equal([RunListExamples.Runs[2].Key], opened);
    }

    [Fact]
    public void TheFiltersAreHiddenWhileLoadingAndAfterAFailure()
    {
        var view = Show(RunListExamples.Runs);
        foreach (var state in (ViewState<RunListPage>[])[new ViewState<RunListPage>.Loading(), new ViewState<RunListPage>.Failed("Git unavailable")])
        {
            view.Render(p => p.Add(v => v.State, state));
            Assert.Empty(view.FindAll("input, select, button"));
        }

        Assert.Contains("Git unavailable", view.Find("[role=alert]").TextContent);
    }

    // Run review 20a, 20c and 20f
    [Fact]
    public void TheCountsRangeAndPagesAreVisible()
    {
        var view = Show(RunListExamples.Runs);
        Assert.Equal(["All 69", "Blocked 66", "Ready 3"], view.FindAll(".filter").Select(button => button.TextContent));
        Assert.Equal(["true", "false", "false"], view.FindAll(".filter").Select(button => button.GetAttribute("aria-pressed")));
        Assert.Equal("1–12 of 69 runs · Newest first · UTC", view.Find("[role=status]").TextContent);
        Assert.Contains("Page 1 of 6", view.Find(".pages").TextContent);
        Assert.Equal([true, false], view.FindAll(".pages button").Select(button => button.HasAttribute("disabled")));

        var last = Show(RunListExamples.Runs, query: new(Page: 6));
        Assert.StartsWith("61–69 of 69 runs", last.Find("[role=status]").TextContent, StringComparison.Ordinal);
        Assert.Equal([false, true], last.FindAll(".pages button").Select(button => button.HasAttribute("disabled")));
        Assert.Empty(Show(RunListExamples.Runs.Take(3).ToArray()).FindAll(".pages"));
    }

    [Fact]
    public void EachControlSendsTheWholeQuery()
    {
        var query = new RunQuery(VerdictFilter.Blocked, Reasons.Stale, "run", 2);
        var view = Show(RunListExamples.Runs, query: query);
        Assert.Equal("run", view.Find("input").GetAttribute("value"));

        view.FindAll(".filter")[2].Click();
        view.Find("input").Input("links 14:32");
        view.Find("select").Change(RunListExamples.Failed);
        view.Find("select").Change("");
        view.FindAll(".pages button")[0].Click();

        Assert.Equal([query with { Verdict = VerdictFilter.Ready }, query with { Search = "links 14:32" },
            query with { Reason = RunListExamples.Failed }, query with { Reason = null }, query with { Page = 1 }], queries);
    }

    // Run review 21c, 21e, 22a
    [Fact]
    public void ARowIsOneLinkWithEverythingNeededToChoose()
    {
        var view = Show(RunListExamples.Runs);
        var rows = view.FindAll("a.run");
        Assert.Equal(12, rows.Count);
        Assert.Equal(RunListExamples.Runs.Take(12).Select(run => $"/runs/{run.Key}"), rows.Select(row => row.GetAttribute("href")));
        Assert.All(rows, row => Assert.Empty(row.QuerySelectorAll("a, button, [tabindex]")));

        foreach (var text in (string[])["demo-fault:inclusive-end · 14:32:07", "2026-12-21 UTC · Generated",
            "run-100 · specs/reservations/links.json", "Blocked", "AC-01 failed", "+2 more", "4/5 passed", "Open run"])
            Assert.Contains(text, rows[0].TextContent);
        Assert.Contains("Imported report · ", rows[4].TextContent);
        Assert.Contains("Imported", rows[4].QuerySelector("small")!.TextContent);
        Assert.Contains("bad", rows[5].QuerySelector(".badge")!.ClassList);
    }

    // Run review 21f
    [Fact]
    public void ARowSaysNothingAboutApprovalUntilTheDecisionsAreKnown()
    {
        var row = Show(RunListExamples.Runs).FindAll("a.run")[2].TextContent;
        Assert.Contains("Ready for review", row);
        Assert.DoesNotContain("pprov", row);
        Assert.DoesNotContain("ending", row);
        Assert.DoesNotContain("more", row);
    }

    // Run review 21d
    [Fact]
    public void FilesThatLookTheSameShowTheirKeyAndLinkToTheFullOne()
    {
        var twins = new[] { RunListExamples.Make(1, RunListExamples.Ready, id: "same"), RunListExamples.Make(2, RunListExamples.Ready, id: "same") };
        var rows = Show(twins).FindAll("a.run");
        Assert.Equal(["Evidence 00000001…", "Evidence 00000002…"], rows.Select(row => row.QuerySelector(".key")!.TextContent));
        Assert.Equal(twins.Select(run => $"/runs/{run.Key}"), rows.Select(row => row.GetAttribute("href")));
    }

    [Fact]
    public void ABlockedRunWithoutReasonsSaysSo() =>
        Assert.Contains("No reason supplied", Show([RunListExamples.Make(1, RunListExamples.Blocked())]).Find("a.run").TextContent);
}
