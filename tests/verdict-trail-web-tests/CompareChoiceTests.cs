using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Web.Components.Pages;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Comparison 12 to 15: choosing among many runs, on the page that a person uses.
public class CompareChoiceTests : BunitContext
{
    // Two runs far down the list share the report of the selected one, with another mapping.
    private static readonly string From = RunListExamples.Runs[5].Key;
    private static readonly string[] SameReport = [RunListExamples.Runs[40].Key, RunListExamples.Runs[60].Key];
    private readonly ManyRuns reader = new();

    public CompareChoiceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<ReviewSession>();
        Services.AddSingleton<RunReader>(reader);
    }

    private static RunSnapshot Snapshot(int count)
    {
        var runs = RunListExamples.Runs.Take(count).ToArray();
        return RunListExamples.Snapshot(runs) with
        {
            Inputs = runs.ToDictionary(run => run.Key, run => new RunInputs("tree", "criteria",
                SameReport.Contains(run.Key) ? "links without AC-01" : "links",
                run.Key == From || SameReport.Contains(run.Key) ? "shared" : run.Key)),
        };
    }

    private IRenderedComponent<CompareChoicePage> Open(string? key = null) =>
        Render<CompareChoicePage>(p => p.Add(v => v.Key, key ?? From));

    private static string Total(IRenderedComponent<CompareChoicePage> page) => page.Find("[role=status]").TextContent;

    private static string[] Titles(IRenderedComponent<CompareChoicePage> page) =>
        [.. page.FindAll("a.choice strong").Select(title => title.TextContent)];

    // Comparison 12
    [Fact]
    public void EveryOtherRunIsOnOnePageAndTheSameReportIsFirst()
    {
        var pages = Enumerable.Range(1, 6)
            .Select(page => RunComparer.Choices(Snapshot(69), From, new(Page: page))!).ToArray();

        Assert.All(pages, page => Assert.Equal((68, 68, 6), (page.All, page.Matches, page.PageCount)));
        Assert.Equal([12, 12, 12, 12, 12, 8], pages.Select(page => page.Others.Count));
        Assert.Equal([.. SameReport, .. RunListExamples.Runs.Select(run => run.Key).Where(key => key != From && !SameReport.Contains(key))],
            pages.SelectMany(page => page.Others).Select(choice => choice.Run.Key));
    }

    // Comparison 12
    [Theory]
    [InlineData("production", 0)]
    [InlineData("demo-fault:inclusive-end", 1)]
    public void TheSameReportIsFirstAlsoWhenASearchLeavesOthersOut(string search, int expected)
    {
        var found = RunComparer.Choices(Snapshot(69), From, new(search))!;
        Assert.InRange(found.Matches, 13, 67);
        Assert.Equal([true, false], found.Others.Take(2).Select(choice => choice.SameReport));
        Assert.Equal(SameReport[expected], found.Others[0].Run.Key);
        Assert.Contains(found.Others, choice => choice.Run.CreatedAtUtc > found.Others[0].Run.CreatedAtUtc);
    }

    // Comparison 13
    [Theory]
    [InlineData("links-missing-ac01")]
    [InlineData("PRODUCTION 2026-12-20")]
    [InlineData("imported")]
    [InlineData("nothing like this")]
    public void TheSearchFindsWhatTheListFinds(string search)
    {
        var list = RunListing.Show(RunListExamples.Runs, [], new(Search: search));
        var fromList = Enumerable.Range(1, list.PageCount)
            .SelectMany(page => RunListing.Show(RunListExamples.Runs, [], new(Search: search, Page: page)).Rows)
            .Select(row => row.Run.Key).Where(key => key != From).Order().ToArray();

        var choices = RunComparer.Choices(Snapshot(69), From, new(search))!;
        var found = Enumerable.Range(1, choices.PageCount)
            .SelectMany(page => RunComparer.Choices(Snapshot(69), From, new(search, page))!.Others)
            .Select(choice => choice.Run.Key).Order();

        Assert.Equal(fromList, found);
        Assert.Equal((68, fromList.Length), (choices.All, choices.Matches));
    }

    // Comparison 12
    [Fact]
    public void ThePageShowsTwelveAndTheTotal()
    {
        var page = Open();
        Assert.Equal(12, page.FindAll("a.choice").Count);
        Assert.Equal("1–12 of 68 runs · Same report first, then newest · UTC", Total(page));
        Assert.Contains("Page 1 of 6", page.Find(".pages").TextContent);

        page.Find("input[type=search]").Input("links-missing-ac01 2026-12-20");
        Assert.StartsWith("1–", Total(page), StringComparison.Ordinal);
        Assert.All(page.FindAll("a.choice"), link => Assert.Contains("links-missing-ac01", link.TextContent));

        page.Find("input[type=search]").Input("nothing like this");
        Assert.Equal("0 runs", Total(page));
        Assert.Contains("No matching runs", page.Markup);
        Assert.Empty(page.FindAll("a.choice, .pages"));
    }

    // Comparison 13
    [Fact]
    public async Task TheSearchAndThePageLastForTheVisitAndBelongToTheSelectedRun()
    {
        var page = Open();
        page.Find("input[type=search]").Input("production");
        page.FindAll(".pages button")[1].Click();
        var shown = Titles(page);
        Assert.Contains("Page 2", page.Find(".pages").TextContent);

        // Back from a comparison is a new page of the same visit.
        await DisposeComponentsAsync();
        page = Open();
        Assert.Equal("production", page.Find("input[type=search]").GetAttribute("value"));
        Assert.Equal(shown, Titles(page));

        await page.Find(".refresh").ClickAsync();
        Assert.Equal(shown, Titles(page));

        reader.Failure = new ToolException("no git", failure: ToolFailure.GitUnavailable);
        await page.Find(".refresh").ClickAsync();
        Assert.Empty(page.FindAll("input, .pages"));
        reader.Failure = null;
        await page.Find(".refresh").ClickAsync();
        Assert.Equal(shown, Titles(page));

        page.Render(p => p.Add(v => v.Key, RunListExamples.Runs[7].Key));
        Assert.Equal("", page.Find("input[type=search]").GetAttribute("value") ?? "");
        Assert.Contains("Page 1 of 6", page.Find(".pages").TextContent);
    }

    // Comparison 13: typing goes to the first page, and a page that is gone shows the last one.
    [Fact]
    public async Task ThePageFollowsTheRunsThatThereAre()
    {
        var page = Open();
        for (var i = 0; i < 5; i++) page.FindAll(".pages button")[1].Click();
        Assert.StartsWith("61–68 of 68 runs", Total(page), StringComparison.Ordinal);

        reader.Count = 30;
        await page.Find(".refresh").ClickAsync();
        Assert.StartsWith("25–29 of 29 runs", Total(page), StringComparison.Ordinal);
        page.FindAll(".pages button")[0].Click();
        Assert.StartsWith("13–24 of 29 runs", Total(page), StringComparison.Ordinal);

        page.Find("input[type=search]").Input("run");
        Assert.StartsWith("1–12 of", Total(page), StringComparison.Ordinal);
    }

    // Comparison 13: a page that was replaced by the last one is forgotten.
    [Fact]
    public async Task ThePageOnScreenStaysWhenThereAreMoreRunsAgain()
    {
        var page = Open();
        for (var i = 0; i < 5; i++) page.FindAll(".pages button")[1].Click();
        reader.Count = 30;
        await page.Find(".refresh").ClickAsync();
        reader.Count = 69;
        await page.Find(".refresh").ClickAsync();
        Assert.Contains("Page 3 of 6", page.Find(".pages").TextContent);
    }

    // Comparison 13: opening another run is enough to start over.
    [Fact]
    public void LookingAtTheChoicesOfAnotherRunDropsTheSearch()
    {
        var page = Open();
        page.Find("input[type=search]").Input("production");
        page.Render(p => p.Add(v => v.Key, RunListExamples.Runs[7].Key));
        page.Render(p => p.Add(v => v.Key, From));
        Assert.Equal("", page.Find("input[type=search]").GetAttribute("value") ?? "");
        Assert.StartsWith("1–12 of 68 runs", Total(page), StringComparison.Ordinal);
    }

    // Comparison 13: it also starts over when the choices of the other run never came.
    [Theory]
    [InlineData("missing")]
    [InlineData("not checked")]
    [InlineData("interrupted")]
    public void LookingForARunWithoutChoicesDropsTheSearch(string other)
    {
        var page = Open();
        page.Find("input[type=search]").Input("production");
        if (other == "not checked") reader.Failure = new ToolException("no git", failure: ToolFailure.GitUnavailable);
        if (other == "interrupted") reader.Gate = new();
        page.Render(p => p.Add(v => v.Key, other == "missing" ? "no such run" : RunListExamples.Runs[7].Key));
        Assert.Empty(page.FindAll("a.choice"));

        reader.Failure = null;
        reader.Gate = null;
        page.Render(p => p.Add(v => v.Key, From));
        Assert.Equal("", page.Find("input[type=search]").GetAttribute("value") ?? "");
        Assert.StartsWith("1–12 of 68 runs", Total(page), StringComparison.Ordinal);
    }

    // Comparison 14: without the field, nobody could see or remove the search. With 13 runs there are 12 others.
    [Theory]
    [InlineData("production", 11)]
    [InlineData("production", 13)]
    [InlineData("nothing like this", 13)]
    public async Task ASearchIsDroppedWhenItsFieldGoesAway(string search, int count)
    {
        var page = Open();
        page.Find("input[type=search]").Input(search);
        reader.Count = count;
        await page.Find(".refresh").ClickAsync();
        Assert.Equal(count - 1, page.FindAll("a.choice").Count);
        Assert.Empty(page.FindAll("input[type=search], .total, .pages, .clear"));

        reader.Count = 69;
        await page.Find(".refresh").ClickAsync();
        Assert.StartsWith("1–12 of 68 runs", Total(page), StringComparison.Ordinal);
    }

    // Comparison 13
    [Fact]
    public async Task TheSearchIsHiddenAndKeptWhileLoadingAndNothingMovesTheFocus()
    {
        var page = Open();
        page.Find("input[type=search]").Input("production");
        reader.Gate = new();
        var refresh = page.Find(".refresh").ClickAsync();
        Assert.Contains("Checking runs", page.Markup);
        Assert.Empty(page.FindAll("input, .pages"));
        reader.Gate.SetResult();
        await refresh;
        Assert.Equal("production", page.Find("input[type=search]").GetAttribute("value"));

        reader.Failure = new ToolException("no git", failure: ToolFailure.GitUnavailable);
        await page.Find(".refresh").ClickAsync();
        reader.Failure = null;
        await page.Find(".refresh").ClickAsync();
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);
    }

    // Comparison 14
    [Theory]
    [InlineData(13, 0)]
    [InlineData(14, 1)]
    public void TheControlsAppearOnlyWithMoreThanTwelveOtherRuns(int runs, int controls)
    {
        reader.Count = runs;
        var page = Open();
        Assert.Equal(12, page.FindAll("a.choice").Count);
        Assert.Equal(controls, page.FindAll("input[type=search]").Count);
        Assert.Equal(controls, page.FindAll(".total").Count);
        Assert.Equal(controls, page.FindAll(".pages").Count);
    }

    // Comparison 15
    [Fact]
    public void ChangingThePageFocusesItsFirstChoiceAndClearingFocusesTheSearch()
    {
        var page = Open();
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);
        // bUnit forgets the reference of an element when its component renders again.
        var search = page.Find("input[type=search]").GetAttribute("blazor:elementReference");
        page.FindAll(".pages button")[1].Click();
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2)[1].Arguments[0].ShouldBeElementReferenceTo(page.FindAll("a.choice")[0]);

        page.FindAll(".pages button")[0].Click();
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 3)[2].Arguments[0].ShouldBeElementReferenceTo(page.FindAll("a.choice")[0]);

        // Typing leaves the focus in the search.
        page.Find("input[type=search]").Input("nothing like this");
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 3);
        page.Find(".clear").Click();
        Assert.Equal(search, ((ElementReference)JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 4)[3].Arguments[0]!).Id);
        Assert.Contains("Page 1 of 6", page.Find(".pages").TextContent);
    }

    private sealed class ManyRuns() : RunReader(new Repository("/repository"))
    {
        public int Count { get; set; } = 69;
        public Exception? Failure { get; set; }

        /// <summary>A load waits for it.</summary>
        public TaskCompletionSource? Gate { get; set; }

        public override async Task<RunSnapshot> LoadAsync()
        {
            if (Gate is not null) await Gate.Task;
            return Failure is null ? Snapshot(Count) : throw Failure;
        }
    }
}
