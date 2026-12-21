using Bunit;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Core;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Run review 2–6, 8 and 11. The reader has separate file-based coverage.
public class RunViewTests : BunitContext
{
    public RunViewTests() => Services.AddScoped<ReviewSession>();

    // Run review 12 and visual checks
    [Theory]
    [InlineData(Reasons.Stale)]
    [InlineData(Reasons.NotBoundToCode)]
    public void CorruptionTakesPrecedenceOverWarnings(string warning)
    {
        var run = Examples.Make('e', "Mixed reasons", 24,
            new Decision(DecisionStatus.Blocked, [warning, Reasons.TamperedOrCorrupt]));
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(run)));
        Assert.Contains("bad", view.Find(".summary .badge").ClassList);
        Assert.Contains("bad", view.Find(".reason").ClassList);
    }

    [Fact]
    public void ListStatesAndRetry()
    {
        var retries = 0;
        var view = Render<RunListView>(p => p.Add(v => v.State, new ViewState<RunList>.Loading()));
        Assert.Contains("Checking runs", view.Markup);
        view.Render(p => p.Add(v => v.State, new ViewState<RunList>.Failed("Git unavailable"))
            .Add(v => v.OnRefresh, () => { retries++; }));
        Assert.Contains("Git unavailable", view.Markup);
        view.Find("button").Click();
        Assert.Equal(1, retries);
        view.Render(p => p.Add(v => v.State, new ViewState<RunList>.Ready(new([], []))));
        Assert.Contains("dotnet run --project src/verdict-trail-cli -- demo", view.Markup);
        var list = Examples.List with { Unreadable = [new("old.json", "unsupported schemaVersion 1")] };
        view.Render(p => p.Add(v => v.State, new ViewState<RunList>.Ready(list)));
        Assert.Contains("old.json", view.Markup);
        Assert.Contains("unsupported schemaVersion 1", view.Markup);
        Assert.All(view.FindAll("a"), link => Assert.Contains("Open run", link.TextContent));
        Assert.Equal(5, view.FindAll("a").Select(a => a.GetAttribute("href")).Distinct().Count());
    }

    [Theory]
    [InlineData(0, "evidence-stale", "Recorded", "Ready for review")]
    [InlineData(1, "Imported", "evidence-not-bound-to-code", "Blocked")]
    [InlineData(2, "Unverified", "No linked test", "Blocked")]
    [InlineData(3, "5 of 5 passed", "Ready for review")]
    [InlineData(4, "criterion-failed:AC-01", "Expected 201, observed 409", "Faulty")]
    public void SelectedCriterion(int index, params string[] expected)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var run = Examples.Details[index];
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(run))
            .Add(v => v.SelectedCriterion, "AC-01"));
        foreach (var text in expected) Assert.Contains(text, view.Markup);
        Assert.Equal($"/runs/{run.Summary.Key}?criterion=AC-01#criteria",
            view.Find(".jump").GetAttribute("href"));
        Assert.Contains("View criterion", view.Find("a.criterion:not([aria-current])").TextContent);
        Assert.Contains(run.TrxPath!, view.Markup);
        Assert.Contains("Independent review: none recorded", view.Markup);
        if (index == 4)
        {
            Assert.Contains(">201<", view.Markup);
            Assert.Contains(">409<", view.Markup);
            Assert.Contains("AdjacentBookingIsAccepted", view.Markup);
        }
    }

    // Run review 13. FocusOnNavigate focuses the loading heading, which the result then replaces.
    [Fact]
    public void MovesFocusToTheFinalHeadingOnceForEachRun()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var loading = new ViewState<RunDetail?>.Loading();
        var view = Render<RunDetailView>(p => p.Add(v => v.State, loading));
        JSInterop.VerifyNotInvoke("Blazor._internal.domWrapper.focus");

        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[4])));
        JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));

        // Refresh reloads the same run and must leave focus on the button.
        view.Render(p => p.Add(v => v.State, loading));
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[4])));
        JSInterop.VerifyFocusAsyncInvoke(1);

        view.Render(p => p.Add(v => v.State, loading));
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[3])));
        JSInterop.VerifyFocusAsyncInvoke(2);
    }

    // Run review 13
    [Fact]
    public void RefreshKeepsFocusWhenACriterionIsSelected()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var loading = new ViewState<RunDetail?>.Loading();
        var first = new ViewState<RunDetail?>.Ready(Examples.Details[4]);
        var view = Render<RunDetailView>(p => p.Add(v => v.State, first).Add(v => v.SelectedCriterion, "AC-01"));
        JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(view.Find("h2"));

        foreach (var state in new ViewState<RunDetail?>[] { loading, first, loading, new ViewState<RunDetail?>.Failed("Git unavailable"), loading, first })
        {
            view.Render(p => p.Add(v => v.State, state));
            JSInterop.VerifyFocusAsyncInvoke(1);
        }

        // Another criterion, or the same one in another run, is a new destination.
        view.Render(p => p.Add(v => v.SelectedCriterion, "AC-02"));
        JSInterop.VerifyFocusAsyncInvoke(2);
        view.Render(p => p.Add(v => v.State, loading));
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[3])));
        JSInterop.VerifyFocusAsyncInvoke(3);
    }

    // Run review 11 and 13
    [Fact]
    public void DetailLoadingAndFailedStates()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var retries = 0;
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Loading())
            .Add(v => v.OnRefresh, () => { retries++; }));
        Assert.Contains("Checking runs", view.Find("[role=status]").TextContent);
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Failed("Git unavailable")));
        Assert.Contains("Git unavailable", view.Find("[role=alert]").TextContent);
        JSInterop.VerifyFocusAsyncInvoke().Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));
        view.Find("button").Click();
        Assert.Equal(1, retries);
    }

    // Run review 13
    [Fact]
    public void TheListKeepsItsRefreshButtonInEveryState()
    {
        var view = Render<RunListView>(p => p.Add(v => v.State, new ViewState<RunList>.Ready(Examples.List)));
        foreach (var state in new ViewState<RunList>[]
            { new ViewState<RunList>.Loading(), new ViewState<RunList>.Failed("Git unavailable"), new ViewState<RunList>.Ready(Examples.List) })
        {
            view.Render(p => p.Add(v => v.State, state));
            Assert.Equal(state is ViewState<RunList>.Failed ? "Retry" : "↻ Refresh",
                Assert.Single(view.FindAll("h1 + button")).TextContent);
        }
    }

    // Run review 14. Each route renders its own workspace.
    [Fact]
    public void ThemeSurvivesAChangeOfScreen()
    {
        Render<RunWorkspace>().Find(".theme").Click();
        Assert.Contains("dark", Render<RunWorkspace>().Find(".shell").ClassList);
    }

    // Comparison, Components: one plain link, only where there is a run to compare.
    [Fact]
    public void ARunLinksToItsComparisonChoices()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[4])));
        Assert.Equal("Compare", view.Find($"a[href='/runs/{Examples.Details[4].Summary.Key}/compare']").TextContent);
        // Focus lands on the title, so the next Tab must reach the link.
        var stops = view.FindAll("h1, a, button").ToList();
        Assert.Equal("Compare", stops[stops.FindIndex(item => item.TagName == "H1") + 1].TextContent);
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(null)));
        Assert.Empty(view.FindAll("a[href$='/compare']"));
    }

    // The first response arrives last and must not replace the newer one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ALateResponseIsDiscarded(bool fails)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var reader = new ControlledReader();
        Services.AddSingleton<RunReader>(reader);
        Services.AddSingleton(new HumanReview(reader, new DecisionStore(new Repository("/repository"), TimeProvider.System)));
        var (first, second) = (Examples.Details[3], Examples.Details[4]);
        var view = Render<RunBrowser>(p => p.Add(v => v.RunKey, first.Summary.Key));
        view.Render(p => p.Add(v => v.RunKey, second.Summary.Key));
        Assert.Equal(2, reader.Requests.Count);

        await view.InvokeAsync(() => reader.Requests[1].SetResult(Examples.Snapshot with { Runs = [second] }));
        view.WaitForAssertion(() => Assert.Equal(second.Summary.RunId, view.Find("h1").TextContent));
        await view.InvokeAsync(() =>
        {
            if (fails) reader.Requests[0].SetException(new ToolException("late failure"));
            else reader.Requests[0].SetResult(Examples.Snapshot with { Runs = [first] });
        });

        Assert.Equal(second.Summary.RunId, view.Find("h1").TextContent);
    }

    private sealed class ControlledReader() : RunReader(new Repository("/repository"))
    {
        public List<TaskCompletionSource<RunSnapshot>> Requests { get; } = [];

        public override Task<RunSnapshot> LoadAsync()
        {
            Requests.Add(new());
            return Requests[^1].Task;
        }
    }

    [Theory]
    [InlineData(CriterionStatus.Passed, "ok")]
    [InlineData(CriterionStatus.Failed, "bad")]
    [InlineData(CriterionStatus.Unverified, "warn")]
    public void CriterionTones(CriterionStatus status, string tone) =>
        Assert.Contains(tone, Render<RunStatus>(p => p.Add(v => v.Criterion, status)).Find(".badge").ClassList);

    [Theory]
    [InlineData("ok")]
    [InlineData("bad", "criterion-failed:AC-01")]
    [InlineData("warn", "criterion-unverified:AC-01")]
    public void DecisionTones(string tone, params string[] reasons)
    {
        var decision = new Decision(reasons.Length == 0 ? DecisionStatus.ReadyForReview : DecisionStatus.Blocked, reasons);
        Assert.Contains(tone, Render<RunStatus>(p => p.Add(v => v.Decision, decision)).Find(".badge").ClassList);
    }

    [Fact]
    public void MissingAndUnavailable()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(null)));
        Assert.Contains("Run not found", view.Markup);
        Assert.Equal("/", view.Find("a").GetAttribute("href"));
        var run = Examples.Details[0];
        var state = new ViewState<RunDetail?>.Ready(run with { Criteria = [run.Criteria[0] with { Text = null }] });
        view.Render(p => p.Add(v => v.State, state).Add(v => v.SelectedCriterion, "unknown"));
        Assert.Contains("Select a criterion", view.Markup);
        Assert.Equal($"/runs/{run.Summary.Key}#criteria", view.Find(".jump").GetAttribute("href"));
        view.Render(p => p.Add(v => v.State, state).Add(v => v.SelectedCriterion, "AC-01"));
        Assert.Contains("original specification", view.Markup);
        Assert.DoesNotContain("Adjacent booking is accepted", view.Markup);
    }
}
