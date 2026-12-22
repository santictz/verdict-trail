using Bunit;
using VerdictTrail.Core;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// DESIGN, Color: text that needs attention takes a tone.
public class AttentionTests : BunitContext
{
    public AttentionTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    private IRenderedComponent<DecisionPanel> Panel(DecisionHistory history, SubmitState? submit = null) =>
        Render<DecisionPanel>(p => p.Add(v => v.State, new ViewState<DecisionHistory>.Ready(history))
            .Add(v => v.Submit, submit ?? new SubmitState.Idle()));

    private IRenderedComponent<RunDetailView> Detail(RunDetail? run, string? criterion = null) =>
        Render<RunDetailView>(p => p.Add(v => v.State, new ViewState<RunDetail?>.Ready(run)).Add(v => v.SelectedCriterion, criterion));

    [Fact]
    public void ThePanelWarnsAboutWhatIsUnavailableOrPending()
    {
        Assert.Contains("warn", Panel(DecisionExamples.MissingLink).Find("#approval-blocked").ClassList);
        Assert.Contains(Panel(DecisionExamples.Ready).FindAll(".warn"), item => item.TextContent.Contains("Human approval pending"));
        // Every run says it, so it stays neutral.
        Assert.Equal("independent", Panel(DecisionExamples.Ready).Find(".independent").ClassName);
    }

    [Theory]
    [InlineData("criterion-failed:AC-01", "bad")]
    [InlineData(Reasons.Stale, "warn")]
    public void TheCauseInTheListHasTheToneOfItsBadge(string reason, string tone)
    {
        var run = RunListExamples.Make(1, RunListExamples.Blocked(reason));
        var view = Render<RunListView>(p => p.Add(v => v.State,
            new ViewState<RunListPage>.Ready(RunListing.Show([run], [], new()))));
        Assert.Contains(tone, view.Find(".badge").ClassList);
        Assert.Contains(tone, view.Find(".why").ClassList);
    }

    [Fact]
    public void TheDetailWarnsAboutMissingOrUncertainData()
    {
        var run = Examples.Details[4];
        var view = Detail(run with
        {
            TrxPath = null,
            Summary = run.Summary with { Commit = new string('a', 40), WorkingTreeDirty = true, TestCount = null },
            Criteria = [.. run.Criteria.Select(item => item with { Text = null })],
        }, run.Criteria[0].Id);
        var warnings = view.FindAll(".warn").Select(item => item.TextContent.Trim()).ToArray();
        foreach (var text in (string[])["Uncommitted changes", "Tests · unknown", "Report unavailable"])
            Assert.Contains(text, warnings);
        Assert.Contains(warnings, text => text.StartsWith("Criterion text unavailable. The original", StringComparison.Ordinal));

        Assert.Contains("No commit", Detail(run with { Summary = run.Summary with { Commit = null } })
            .FindAll(".meta .warn").Select(item => item.TextContent.Trim()));
        Assert.Empty(Detail(run with { Summary = run.Summary with { Commit = new string('a', 40), WorkingTreeDirty = false, TestCount = 6 } })
            .FindAll(".meta .warn"));
        Assert.Contains("No evidence file has this key", Detail(null).Find(".banner.warn").TextContent);
    }

    [Fact]
    public void TheComparisonReasonsHaveTheToneOfTheirBadge()
    {
        var before = RunListExamples.Make(1, RunListExamples.Blocked("criterion-failed:AC-01"));
        var after = RunListExamples.Make(2, RunListExamples.Blocked(Reasons.Stale));
        var view = Render<CompareView>(p => p.Add(v => v.State,
            new ViewState<RunComparison>.Ready(ComparisonExamples.FixedDefect with { Before = before, After = after })));
        Assert.Equal(["bad", "warn"], view.FindAll(".blocker").Select(item => item.ClassList.Single(name => name != "blocker")));

        var missing = Render<CompareChoiceView>(p => p.Add(v => v.State, new ViewState<ComparisonChoices?>.Ready(null)));
        Assert.Contains("Run not found", missing.Find(".banner.warn").TextContent);
        var same = Render<CompareView>(p => p.Add(v => v.State,
            new ViewState<RunComparison>.Ready(ComparisonExamples.FixedDefect with { Before = before, After = before })));
        Assert.Contains("the same evidence", same.Find(".banner.warn").TextContent);
    }
    [Fact]
    public void AFailedTestHasTheFailureToneInTheDetailAndTheComparison()
    {
        Assert.Contains("Failed", Detail(Examples.Details[4], "AC-01").Find(".detail h3 .bad").TextContent);
        var comparison = Render<CompareView>(p => p.Add(v => v.State, new ViewState<RunComparison>.Ready(ComparisonExamples.FixedDefect)));
        Assert.Equal("Failed", comparison.Find(".test .bad").TextContent);
        Assert.Equal("Passed", comparison.Find(".test .ok").TextContent);
    }
}
