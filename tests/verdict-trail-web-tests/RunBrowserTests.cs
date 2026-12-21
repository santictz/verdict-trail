using Bunit;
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
        // Any use of this store fails: the folder does not exist and the clock is null.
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

        public override Task<RunSnapshot> LoadAsync()
        {
            Loads++;
            return Failure is null ? Task.FromResult(RunListExamples.Snapshot(Runs, RunListExamples.Unreadable))
                : Task.FromException<RunSnapshot>(Failure);
        }
    }
}
