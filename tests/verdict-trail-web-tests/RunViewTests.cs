using Bunit;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// Run review 2–6, 8 and 11. The reader has separate file-based coverage.
public class RunViewTests : BunitContext
{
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
    [InlineData(3, "5 of 5 passed", "Human approval pending", "Ready for review")]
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
