using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Core;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Run review 20e to 20h: the list state that belongs to the visit.
public class RunBrowserTests : BunitContext
{
    private readonly CountingReader reader = new();

    public RunBrowserTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<ReviewSession>();
        Services.AddSingleton<RunReader>(reader);
        // There are no decisions here: the folder does not exist. Adding one fails, because the clock is null.
        Services.AddSingleton(new HumanReview(reader, new DecisionStore(new Repository("/repository"), null!)));
    }

    private static string Total(IRenderedComponent<RunBrowser> view) => view.Find(".total").TextContent;
    private static string Pressed(IRenderedComponent<RunBrowser> view) => view.Find(".filter[aria-pressed=true]").TextContent;

    // Run review 20e, 20f and 20g
    [Fact]
    public void FilteringAndPagingReadNothing()
    {
        var view = Render<RunBrowser>();
        view.FindAll(".pages button")[1].Click();
        Assert.StartsWith("13–24 of 69", Total(view), StringComparison.Ordinal);

        view.Find("input").Input("production");
        Assert.StartsWith("1–12 of", Total(view), StringComparison.Ordinal);

        view.FindAll(".filter")[2].Click();
        Assert.StartsWith("1–3 of 3 runs", Total(view), StringComparison.Ordinal);

        view.Find("select").Change(Reasons.Stale);
        Assert.Equal("All 69", Pressed(view));
        view.FindAll(".filter")[1].Click();
        Assert.Equal("", view.Find("select").GetAttribute("value") ?? "");
        Assert.Equal(1, reader.Loads);
    }

    // Run review 20h and 19b
    [Fact]
    public async Task RefreshAndRetryKeepTheFilters()
    {
        var view = Render<RunBrowser>();
        view.Find("select").Change(Reasons.Stale);
        view.Find("input").Input("production");
        var before = Total(view);

        reader.Failure = new ToolException("private", failure: ToolFailure.GitUnavailable);
        await view.Find(".refresh").ClickAsync();
        Assert.Empty(view.FindAll("input"));
        reader.Failure = null;
        await view.Find(".refresh").ClickAsync();

        Assert.Equal(before, Total(view));
        Assert.Equal("production", view.Find("input").GetAttribute("value"));

        // No run has the chosen reason any more: it stays chosen.
        reader.Runs = [.. RunListExamples.Runs.Where(run => !run.Current.Reasons.Contains(Reasons.Stale))];
        await view.Find(".refresh").ClickAsync();
        Assert.Contains("No matching runs", view.Markup);
        Assert.Contains(view.FindAll("option"), option => option.GetAttribute("value") == Reasons.Stale);
        view.Find(".clear").Click();
        Assert.StartsWith("1–12 of", Total(view), StringComparison.Ordinal);
    }

    // Run review 20h
    [Fact]
    public async Task FewerPagesShowTheLastOne()
    {
        var view = Render<RunBrowser>();
        for (var i = 0; i < 5; i++) view.FindAll(".pages button")[1].Click();
        Assert.StartsWith("61–69", Total(view), StringComparison.Ordinal);

        reader.Runs = [.. RunListExamples.Runs.Take(30)];
        await view.Find(".refresh").ClickAsync();
        Assert.StartsWith("25–30 of 30", Total(view), StringComparison.Ordinal);
    }

    private IElement Row(IRenderedComponent<RunBrowser> view, string key) => view.Find($"a.run[href='/runs/{key}']");

    // Run review 23b
    [Fact]
    public async Task ReturningShowsThePageOfTheRowLastOpenedAndFocusesItOnce()
    {
        var session = Services.GetRequiredService<ReviewSession>();
        foreach (var filtered in (bool[])[false, true])
        {
            session.LastOpened = null;
            session.Query = new(filtered ? VerdictFilter.Blocked : VerdictFilter.All);
            var key = RunListExamples.Row41.Key;
            var view = Render<RunBrowser>();
            for (var i = 0; i < 3; i++) view.FindAll(".pages button")[1].Click();
            Row(view, key).Click();

            // Another page is where the list would open without the return.
            session.Query = session.Query with { Page = 1 };
            var focused = JSInterop.Invocations.Count;
            var back = Render<RunBrowser>();
            Assert.Contains("Page 4 of 6", back.Find(".pages").TextContent);
            Assert.Equal(focused + 1, JSInterop.Invocations.Count);
            JSInterop.Invocations.Last().Arguments[0].ShouldBeElementReferenceTo(Row(back, key));
            Assert.Equal(filtered ? "Blocked 66" : "All 69", Pressed(back));

            // Refresh keeps focus on its button and the page where it was used.
            back.FindAll(".pages button")[1].Click();
            focused = JSInterop.Invocations.Count;
            await back.Find(".refresh").ClickAsync();
            Assert.Contains("Page 5 of 6", back.Find(".pages").TextContent);
            Assert.Equal(focused, JSInterop.Invocations.Count);
        }
    }

    // Run review 23c
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARowThatIsNotThereAnyMoreLeavesFocusOnTheHeading(bool deleted)
    {
        var session = Services.GetRequiredService<ReviewSession>();
        session.LastOpened = RunListExamples.Row41.Key;
        session.Query = new(Search: deleted ? "production" : "nothing-has-this", Page: 2);
        if (deleted) reader.Runs = [.. RunListExamples.Runs.Where(run => run.Key != session.LastOpened)];

        var view = Render<RunBrowser>();
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));
        Assert.Equal(session.Query.Search, view.Find("input").GetAttribute("value"));
    }

    // Run review 23e: a return that could not be used does not take the focus from Retry.
    [Fact]
    public async Task RetryNeverMovesFocusToTheRow()
    {
        Services.GetRequiredService<ReviewSession>().LastOpened = RunListExamples.Row41.Key;
        reader.Failure = new ToolException("private", failure: ToolFailure.GitUnavailable);
        var view = Render<RunBrowser>();
        var focused = JSInterop.Invocations.Count;
        reader.Failure = null;
        await view.Find(".refresh").ClickAsync();
        Assert.NotEmpty(view.FindAll("a.run"));
        Assert.Equal(focused, JSInterop.Invocations.Count);
    }

    // Run review 20f
    [Fact]
    public void ChangingPageFocusesItsFirstRowAndFilteringLeavesFocusAlone()
    {
        var view = Render<RunBrowser>();
        view.Find("input").Input("production");
        view.FindAll(".filter")[1].Click();
        Assert.Empty(JSInterop.Invocations);

        view.FindAll(".pages button")[1].Click();
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.FindAll("a.run")[0]);
        view.FindAll(".pages button")[0].Click();
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2);
        JSInterop.Invocations.Last().Arguments[0].ShouldBeElementReferenceTo(view.FindAll("a.run")[0]);
    }

    private const string Arrive = "verdictTrail.arrive";

    private IRenderedComponent<RunBrowser> OpenAt(string address, string? criterion = null)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(address);
        return Render<RunBrowser>(p => p.Add(v => v.RunKey, RunListExamples.Runs[0].Key).Add(v => v.SelectedCriterion, criterion));
    }

    // Run review 23a
    [Theory]
    [InlineData("#human-decision")]
    [InlineData("#criteria")]
    [InlineData("?criterion=nothing#criteria", "nothing")]
    public async Task ASectionInTheUrlTakesTheFocusOnceTheRunIsLoaded(string end, string? criterion = null)
    {
        var view = OpenAt($"/runs/{RunListExamples.Runs[0].Key}{end}", criterion);
        JSInterop.VerifyInvoke(Arrive);
        Assert.Single(JSInterop.Invocations);
        Assert.Empty(view.FindAll("#selected-criterion"));

        await view.Find(".refresh").ClickAsync();
        Assert.Single(JSInterop.Invocations);
    }

    // Run review 23a
    [Theory]
    [InlineData("")]
    [InlineData("#other")]
    public void WithoutAKnownSectionTheTitleTakesTheFocus(string end)
    {
        var view = OpenAt($"/runs/{RunListExamples.Runs[0].Key}{end}");
        JSInterop.VerifyNotInvoke(Arrive);
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));
    }

    // Run review 23a and 23e
    [Fact]
    public async Task ASectionThatCouldNotLoadGivesWayToTheErrorAndRetryKeepsTheFocus()
    {
        reader.Failure = new ToolException("private", failure: ToolFailure.GitUnavailable);
        var view = OpenAt($"/runs/{RunListExamples.Runs[0].Key}#criteria");
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));
        reader.Failure = null;
        await view.Find(".refresh").ClickAsync();
        Assert.NotNull(view.Find("#criteria"));
        Assert.Single(JSInterop.Invocations);
    }

    // Run review 23d
    [Fact]
    public void LoadingFilteringAndPagingNeverChangeTheUrl()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        var list = navigation.Uri;
        var view = Render<RunBrowser>();
        view.Find("input").Input("production");
        view.FindAll(".pages button")[1].Click();
        Assert.Equal(list, navigation.Uri);

        var run = OpenAt($"/runs/{RunListExamples.Runs[0].Key}");
        Assert.EndsWith($"/runs/{RunListExamples.Runs[0].Key}", navigation.Uri, StringComparison.Ordinal);
        Assert.Empty(run.FindAll("#selected-criterion, .criterion[aria-current]"));
    }

    // Run review 23e: pressing Refresh before the first load ends means that focus is already on it.
    [Theory]
    [InlineData("")]
    [InlineData("#criteria")]
    public async Task RefreshDuringTheFirstLoadKeepsTheFocus(string end)
    {
        reader.Gate = new();
        var view = OpenAt($"/runs/{RunListExamples.Runs[0].Key}{end}");
        var refresh = view.Find(".refresh").ClickAsync();
        reader.Gate.SetResult();
        await refresh;
        view.WaitForElement(".meta");
        Assert.Empty(JSInterop.Invocations);
    }

    // The query belongs to the visit, so a screen that was left must not change it.
    [Fact]
    public async Task ALoadThatEndsAfterLeavingTheListChangesNothing()
    {
        var session = Services.GetRequiredService<ReviewSession>();
        session.LastOpened = RunListExamples.Row41.Key;
        reader.Gate = new();
        Render<RunBrowser>();
        var load = reader.Last!;
        await DisposeComponentsAsync();
        session.Query = new(Page: 3);
        reader.Gate.SetResult();
        await load;
        await Renderer.Dispatcher.InvokeAsync(() => { });
        Assert.Equal(new RunQuery(Page: 3), session.Query);
    }

    // Run review 21a
    [Fact]
    public void TheListAndTheDetailGiveARunTheSameTitle()
    {
        foreach (var index in (int[])[0, 4, 8])
        {
            var run = RunListExamples.Runs[index];
            var listed = Render<RunBrowser>().Find($"a[href='/runs/{run.Key}'] strong").TextContent;
            Assert.Equal(listed, Render<RunBrowser>(p => p.Add(v => v.RunKey, run.Key)).Find("h1").TextContent);
        }
    }

    private sealed class CountingReader() : RunReader(new Repository("/repository"))
    {
        public int Loads { get; private set; }
        public Exception? Failure { get; set; }
        public IReadOnlyList<RunSummary> Runs { get; set; } = RunListExamples.Runs;

        /// <summary>When set, every load waits for it.</summary>
        public TaskCompletionSource? Gate { get; set; }
        public Task<RunSnapshot>? Last { get; private set; }

        public override Task<RunSnapshot> LoadAsync()
        {
            Loads++;
            return Last = Gate is null ? Load() : Wait(Gate.Task);
        }

        private async Task<RunSnapshot> Wait(Task gate)
        {
            await gate;
            return await Load();
        }

        private Task<RunSnapshot> Load() => Failure is null
            ? Task.FromResult(RunListExamples.Snapshot(Runs, RunListExamples.Unreadable))
            : Task.FromException<RunSnapshot>(Failure);
    }
}
