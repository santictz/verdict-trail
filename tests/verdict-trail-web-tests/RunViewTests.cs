using System.Globalization;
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
        var view = Show(run);
        Assert.Contains("bad", view.Find(".summary .badge").ClassList);
        Assert.Contains("bad", view.Find(".causes").ClassList);
    }

    // Approved checks 19
    [Theory]
    [InlineData("approved-checks:criterion-failed:AC-01")]
    [InlineData("approved-checks:build-failed")]
    [InlineData("checks-changed:tests/A.cs")]
    public void WhatTheApprovedChecksFindTakesPrecedenceOverStaleEvidence(string reason)
    {
        var view = Show(Examples.Make('e', "Approved checks", 24, new Decision(DecisionStatus.Blocked, [Reasons.Stale, reason])));

        Assert.Contains("bad", view.Find(".summary .badge").ClassList);
        Assert.Contains("bad", view.Find(".causes").ClassList);
        Assert.Contains(reason, view.Find(".cause").TextContent);
    }

    // Approved checks 19
    [Fact]
    public void TheDetailSaysWhetherTheChecksWereCompared()
    {
        const string notCompared = "Approved checks: not compared";
        var revision = new string('a', 40);
        var generated = Examples.Details[3];
        var compared = Show(generated with { Summary = generated.Summary with { ApprovedRevision = revision } }).Find(".meta").TextContent;
        Assert.Contains($"Compared with approved revision {revision}", compared);
        Assert.DoesNotContain(notCompared, compared);
        Assert.Contains(notCompared, Show(generated).Find(".meta").TextContent);
        Assert.DoesNotContain("pproved", Show(Examples.Details[1]).Find(".meta").TextContent);
    }

    /// <summary>The page supplies the label and the causes. The view only shows them.</summary>
    private IRenderedComponent<RunDetailView> Show(RunDetail run, string? criterion = null)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        return Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(run))
            .Add(v => v.Label, RunLabels.For([run.Summary])[run.Summary.Key])
            .Add(v => v.Causes, RunCauses.For(run.Summary.Current)).Add(v => v.SelectedCriterion, criterion));
    }

    [Theory]
    [InlineData(0, "evidence-stale", "Recorded", "Ready for review")]
    [InlineData(1, "Imported report · 09:21:00", "No commit", "evidence-not-bound-to-code", "Blocked")]
    [InlineData(2, "Unverified", "No linked test", "Blocked")]
    [InlineData(3, "5 of 5 passed", "Ready for review")]
    [InlineData(4, "criterion-failed:AC-01", "Expected 201, observed 409", "Faulty")]
    public void SelectedCriterion(int index, params string[] expected)
    {
        var run = Examples.Details[index];
        var view = Show(run, "AC-01");
        foreach (var text in expected) Assert.Contains(text, view.Markup);
        // Both jumps after the title and again beside the criterion. They keep the criterion.
        foreach (var place in (string[])["title", "criterion"])
            Assert.Equal([$"/runs/{run.Summary.Key}?criterion=AC-01#human-decision", $"/runs/{run.Summary.Key}?criterion=AC-01#criteria"],
                view.FindAll($"a.jump[data-place={place}]").Select(link => link.GetAttribute("href")!));
        Assert.Contains("View criterion", view.Find("a.criterion:not([aria-current])").TextContent);
        Assert.Contains(run.TrxPath!, view.Markup);
        if (index == 4)
        {
            Assert.Contains(">201<", view.Markup);
            Assert.Contains(">409<", view.Markup);
            Assert.Contains("AdjacentBookingIsAccepted", view.Markup);
        }
    }

    // Visual checks: one track per criterion, and only one that passed gets to the end.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void EachCriterionHasATrackThatEndsWhereItsEvidenceDoes(int index)
    {
        var run = Examples.Details[index];
        var tracks = Show(run).Find("#criteria svg.tracks");
        Assert.Equal("true", tracks.GetAttribute("aria-hidden"));
        Assert.Equal(run.Criteria.Select(item => item.Status.ToString()),
            tracks.QuerySelectorAll("g.track").Select(track => track.ClassList.Single(name => name != "track")));
        Assert.All(tracks.QuerySelectorAll("g.track"), track =>
        {
            Assert.Equal(track.ClassList.Contains("Passed"), track.QuerySelector(".whole") is not null);
            Assert.Equal(track.ClassList.Contains("Failed"), track.QuerySelector(".block") is not null);
            Assert.Equal(track.ClassList.Contains("Unverified"), track.QuerySelector(".open") is not null);
        });
    }

    // Only what needs attention gets a fill.
    [Theory]
    [InlineData(CriterionStatus.Passed, true)]
    [InlineData(CriterionStatus.Failed, false)]
    [InlineData(CriterionStatus.Unverified, false)]
    public void APassedCriterionHasNoFill(CriterionStatus status, bool quiet)
    {
        var badge = Render<RunStatus>(p => p.Add(v => v.Criterion, status)).Find(".badge");
        Assert.Equal(quiet, badge.ClassList.Contains("quiet"));
        Assert.Equal(status.ToString(), badge.TextContent.Trim());
    }

    [Fact]
    public void NoCriteriaDrawNoTracks() =>
        Assert.Empty(Render<CriteriaTracks>(p => p.Add(v => v.Criteria, [])).FindAll("svg"));

    // A long specification keeps the drawing short.
    [Fact]
    public void ManyCriteriaDoNotMakeTheDrawingTaller()
    {
        static double Height(string box) => double.Parse(box.Split(' ')[3], CultureInfo.InvariantCulture);
        var view = Render<CriteriaTracks>(p => p.Add(v => v.Criteria, [.. Enumerable.Repeat(CriterionStatus.Passed, 60)]));
        Assert.Equal(60, view.FindAll("g.track").Count);
        Assert.InRange(Height(view.Find("svg").GetAttribute("viewBox")!), 1, 170);
    }

    // However thin, a track without evidence stays an outline.
    [Theory]
    [InlineData(5)]
    [InlineData(29)]
    [InlineData(60)]
    public void AnUnverifiedTrackIsAnOutlineWithManyCriteria(int count)
    {
        static double Width(AngleSharp.Dom.IElement line) => double.Parse(line.GetAttribute("stroke-width")!, CultureInfo.InvariantCulture);
        var view = Render<CriteriaTracks>(p => p.Add(v => v.Criteria, [.. Enumerable.Repeat(CriterionStatus.Unverified, count)]));
        var whole = Width(view.Find("svg"));
        Assert.Equal(count, view.FindAll(".inside").Count);
        Assert.All(view.FindAll(".inside"), inside => Assert.InRange(Width(inside), whole * 0.3, whole * 0.9));
    }

    // Run review 13. FocusTitle focuses the loading heading, which the result then replaces.
    [Fact]
    public void MovesFocusToTheFinalHeadingOnceForEachRun()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var loading = new ViewState<RunDetail?>.Loading();
        var view = Render<RunDetailView>(p => p.Add(v => v.State, loading));
        JSInterop.VerifyNotInvoke(BrowserCalls.MoveFocus);

        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[4])));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));

        // Refresh reloads the same run and must leave focus on the button.
        view.Render(p => p.Add(v => v.State, loading));
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[4])));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);

        view.Render(p => p.Add(v => v.State, loading));
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[3])));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2);
    }

    // Run review 13
    [Fact]
    public void RefreshKeepsFocusWhenACriterionIsSelected()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var loading = new ViewState<RunDetail?>.Loading();
        var first = new ViewState<RunDetail?>.Ready(Examples.Details[4]);
        var view = Render<RunDetailView>(p => p.Add(v => v.State, first).Add(v => v.SelectedCriterion, "AC-01"));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find("h2"));

        foreach (var state in new ViewState<RunDetail?>[] { loading, first, loading, new ViewState<RunDetail?>.Failed("Git unavailable"), loading, first })
        {
            view.Render(p => p.Add(v => v.State, state));
            JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);
        }

        // Another criterion, or the same one in another run, is a new destination.
        view.Render(p => p.Add(v => v.SelectedCriterion, "AC-02"));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2);
        view.Render(p => p.Add(v => v.State, loading));
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[3])));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 3);
    }

    // Run review 23a: Back over a choice of criterion, to the run without one.
    [Fact]
    public void LeavingACriterionFocusesTheTitle()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Loading()));
        var run = new ViewState<RunDetail?>.Ready(Examples.Details[4]);
        view.Render(p => p.Add(v => v.State, run));
        var title = JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0];
        view.Render(p => p.Add(v => v.SelectedCriterion, "AC-01"));
        view.Render(p => p.Add(v => v.SelectedCriterion, null));
        Assert.Equal(title, JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 3)[2].Arguments[0]);
    }

    // The heading keeps its role while the run loads.
    [Fact]
    public void TheLoadingHeadingAnnouncesItselfFromInside()
    {
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Loading()));
        Assert.False(view.Find("h1").HasAttribute("role"));
        Assert.NotNull(view.Find("h1 [role=status]"));
    }

    // Run review 23a: two handlers never compete.
    [Theory]
    [InlineData(null)]
    [InlineData("AC-01")]
    public void AKnownSectionLeavesTheFocusToThePage(string? criterion)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var run = new ViewState<RunDetail?>.Ready(Examples.Details[4]);
        var view = Render<RunDetailView>(p => p.Add(v => v.State, run)
            .Add(v => v.SelectedCriterion, criterion).Add(v => v.Anchor, RunAnchor.HumanDecision));
        JSInterop.VerifyNotInvoke(BrowserCalls.MoveFocus);

        // Without the run there is no section, so its heading explains why.
        view.Render(p => p.Add(v => v.Anchor, null).Add(v => v.SelectedCriterion, "AC-02"));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);
        Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(null)).Add(v => v.Anchor, RunAnchor.Criteria));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2);
    }

    // Run review 11 and 13
    [Fact]
    public void DetailLoadingAndFailedStates()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Loading()));
        Assert.Contains("Checking runs", view.Find("[role=status]").TextContent);
        view.Render(p => p.Add(v => v.State, new ViewState<RunDetail?>.Failed("Git unavailable")));
        Assert.Contains("Git unavailable", view.Find("[role=alert]").TextContent);
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));
        Assert.Empty(view.FindAll("button"));
    }

    // Run review 23e
    [Fact]
    public void TheHeaderHasTheOnlyRefreshAndItSaysRetryAfterAFailure()
    {
        var clicks = 0;
        var view = Render<RunWorkspace>(p => p.Add(v => v.OnRefresh, () => { clicks++; }));
        Assert.Equal("Refresh", view.Find("header .refresh").TextContent.Trim());
        view.Render(p => p.Add(v => v.Failed, true));
        Assert.Equal("Retry", Assert.Single(view.FindAll(".refresh")).TextContent.Trim());
        view.Find(".refresh").Click();
        Assert.Equal(1, clicks);
    }

    // Keyboard 4: the script compares it with the last press, to drop a move of the focus that was sent before it.
    [Fact]
    public void RefreshShowsHowManyPressesTheServerHasHandled()
    {
        var refreshes = 0;
        var view = Render<RunWorkspace>(p => p.Add(v => v.OnRefresh, () => { refreshes++; }));
        Assert.Equal("0", Handled());
        view.Find(".refresh").Click();
        view.Render(p => p.Add(v => v.Failed, true));
        Assert.Equal("1", Handled());

        // It does not wait for the check. A save can end during it, and its result takes the focus.
        var check = new TaskCompletionSource();
        view.Render(p => p.Add(v => v.OnRefresh, () => { refreshes++; return check.Task; }));
        view.Find(".refresh").Click();
        Assert.Equal("2", Handled());
        Assert.Equal(2, refreshes);
        check.SetResult();

        string? Handled() => view.Find(".refresh").GetAttribute("data-handled");
    }

    // The rail is gone. The logo and one link lead to the list.
    [Fact]
    public void ARunHasOneAllRunsLinkAboveItsTitle()
    {
        var view = Show(Examples.Details[4]);
        Assert.Equal("← All runs", Assert.Single(view.FindAll("a[href='/']")).TextContent);
        var stops = view.FindAll("h1, a").Select(item => item.TextContent.Trim()).ToArray();
        // Run review, URL and focus: the order of the Tab stops around the title.
        Assert.Equal(["← All runs", "Faulty · 09:10:00", "Human decision ↓", "View criteria ↓", "Compare"], stops[..5]);
        Assert.Empty(Render<RunWorkspace>().FindAll("aside"));
    }

    // Decisions, On the run page: columns come from CSS, so the order of the source is the order of reading.
    [Theory]
    [InlineData(null)]
    [InlineData("AC-01")]
    public void TheSourceOrderIsEvidenceDecisionCriteriaAndFiles(string? criterion)
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        var view = Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(Examples.Details[4]))
            .Add(v => v.SelectedCriterion, criterion).Add(v => v.Decisions, "<p id='slot'></p>"));
        var order = view.FindAll("#selected-criterion, #slot, #criteria, .files h2").Select(item => string.IsNullOrEmpty(item.Id) ? "files" : item.Id).ToArray();
        Assert.Equal(criterion is null ? ["slot", "criteria", "files"] : ["selected-criterion", "slot", "criteria", "files"], order);
    }

    // Run review 22c
    [Fact]
    public void ARunShowsEveryCauseWithItsCodeAndWhatWasRecorded()
    {
        var run = Examples.Details[4] with { Summary = RunListExamples.Runs[0] };
        var view = Show(run);
        Assert.Equal(["AC-01 failed", "The test process exited with code 1", "Code or specification changed, or the run is from an earlier version"],
            view.FindAll(".cause strong").Select(item => item.TextContent));
        Assert.Equal(["criterion-failed:AC-01", "test-process-exit-code:1", "evidence-stale"],
            view.FindAll(".cause code").Select(item => item.TextContent));
        Assert.Equal(["criterion-failed:AC-01", "test-process-exit-code:1"],
            view.FindAll(".recorded code").Select(item => item.TextContent));

        view = Show(run with { Summary = run.Summary with { Current = RunListExamples.Blocked(), Recorded = RunListExamples.Blocked() } });
        Assert.Contains("No reason supplied", view.Find(".causes").TextContent);
        Assert.Empty(view.FindAll(".recorded"));
    }

    // Run review 22d
    [Fact]
    public void OnlyTheOpenedCriterionSaysThatItHasNoLinkedTest()
    {
        Assert.DoesNotContain("No linked test", Show(Examples.Details[2]).Markup);
        Assert.DoesNotContain("No linked test", Show(Examples.Details[2], "AC-02").Markup);
        Assert.Contains("No linked test", Show(Examples.Details[2], "AC-01").Find(".detail").TextContent);
    }

    // With one result its values lead. With several, each pair stays with its test.
    [Fact]
    public void EachPairOfValuesBelongsToItsTest()
    {
        Assert.NotNull(Show(Examples.Details[4], "AC-01").Find(".detail > .compare"));
        var run = Examples.Details[4];
        var two = run.Criteria[0] with { Tests = [run.Criteria[0].Tests[0], run.Criteria[0].Tests[0] with { TestId = "Other", Observed = "500" }] };
        var view = Show(run with { Criteria = [two] }, "AC-01");
        Assert.Empty(view.FindAll(".detail > .compare"));
        Assert.Contains("500", view.FindAll(".section").Single(section => section.TextContent.Contains("Other", StringComparison.Ordinal)).TextContent);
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
        var view = Show(Examples.Details[4]);
        Assert.Equal("Compare", view.Find($"a[href='/runs/{Examples.Details[4].Summary.Key}/compare']").TextContent);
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
        view.WaitForAssertion(() => Assert.StartsWith("Faulty", view.Find("h1").TextContent, StringComparison.Ordinal));
        await view.InvokeAsync(() =>
        {
            if (fails) reader.Requests[0].SetException(new ToolException("late failure"));
            else reader.Requests[0].SetResult(Examples.Snapshot with { Runs = [first] });
        });

        Assert.StartsWith("Faulty", view.Find("h1").TextContent, StringComparison.Ordinal);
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

    // Blocked has one color for every cause, and no criterion takes it.
    [Fact]
    public void BlockedHasItsOwnMark()
    {
        bool Marked(DecisionStatus? decision, CriterionStatus? criterion, params string[] reasons) =>
            Render<RunStatus>(p => p.Add(v => v.Decision, decision is { } status ? new Decision(status, reasons) : null)
                .Add(v => v.Criterion, criterion)).Find(".badge").ClassList.Contains("blocked");
        Assert.True(Marked(DecisionStatus.Blocked, null, "criterion-failed:AC-01"));
        Assert.True(Marked(DecisionStatus.Blocked, null, Reasons.Stale));
        Assert.False(Marked(DecisionStatus.ReadyForReview, null));
        Assert.All(Enum.GetValues<CriterionStatus>(), status => Assert.False(Marked(null, status)));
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
        Assert.Empty(view.FindAll("#selected-criterion, .criterion[aria-current]"));
        Assert.Equal([$"/runs/{run.Summary.Key}#human-decision", $"/runs/{run.Summary.Key}#criteria"],
            view.FindAll(".jump").Select(link => link.GetAttribute("href")!));
        view.Render(p => p.Add(v => v.State, state).Add(v => v.SelectedCriterion, "AC-01"));
        Assert.Contains("original specification", view.Markup);
        Assert.DoesNotContain("Adjacent booking is accepted", view.Markup);
    }
}
