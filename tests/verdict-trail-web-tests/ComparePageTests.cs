using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Core;
using VerdictTrail.Web.Components.Pages;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Comparison 5, 8 and 9: what the pages load, when they load again and what survives a failure.
public class ComparePageTests : BunitContext
{
    private static readonly string Corrected = Examples.Details[3].Summary.Key;
    private static readonly string Faulty = Examples.Details[4].Summary.Key;
    private readonly CountingReader reader = new();

    public ComparePageTests()
    {
        Services.AddScoped<ReviewSession>();
        Services.AddSingleton<RunReader>(reader);
    }

    private IRenderedComponent<ComparePage> Compare(string before, string after) =>
        Render<ComparePage>(p => p.Add(v => v.Before, before).Add(v => v.After, after));

    // Comparison 8
    [Fact]
    public void OneComparisonReadsTheRepositoryOnceAndSwapReadsItAgain()
    {
        var page = Compare(Faulty, Corrected);
        Assert.Equal(1, reader.Loads);
        Assert.Contains("Faulty", page.Find("[data-side=before]").TextContent);
        Assert.Equal(Examples.Details.Length, page.FindAll("a.history").Count);

        Assert.Equal($"/compare/{Corrected}/{Faulty}", page.Find("a.swap").GetAttribute("href"));
        page.Render(p => p.Add(v => v.Before, Corrected).Add(v => v.After, Faulty));

        Assert.Equal(2, reader.Loads);
        Assert.Contains("Faulty", page.Find("[data-side=after]").TextContent);
    }

    [Fact]
    public void ChoicesLoadOnceForEachRun()
    {
        var page = Render<CompareChoicePage>(p => p.Add(v => v.Key, Corrected));
        Assert.Equal(1, reader.Loads);
        Assert.Contains("Corrected", page.Find(".source-run").TextContent);
        Assert.Equal(Examples.Details.Length - 1, page.FindAll("a.choice").Count);
        page.Render(p => p.Add(v => v.Key, Faulty));
        Assert.Equal(2, reader.Loads);
        Assert.Contains("Faulty", page.Find(".source-run").TextContent);
    }

    // Comparison 5
    [Fact]
    public void UnknownKeysSayWhatIsMissing()
    {
        var page = Compare("unknown", Corrected);
        Assert.Contains("Run before not found", page.Markup);
        Assert.DoesNotContain("Run after not found", page.Markup);
        Assert.Contains("Run not found", Render<CompareChoicePage>(p => p.Add(v => v.Key, "unknown")).Markup);
    }

    // Keyboard: Refresh and Retry never move focus, and the view that owns it stays mounted.
    [Fact]
    public async Task ComparisonRecoversFromTheSameButtonWithoutMovingFocus() =>
        await RecoverAsync(Compare(Faulty, Corrected), ".criterion");

    [Fact]
    public async Task ChoicesRecoverFromTheSameButtonWithoutMovingFocus() =>
        await RecoverAsync(Render<CompareChoicePage>(p => p.Add(v => v.Key, Corrected)), "a.choice");

    private async Task RecoverAsync<T>(IRenderedComponent<T> page, string content) where T : class, IComponent
    {
        var header = page.FindComponent<ComparisonHeader>().Instance;
        JSInterop.VerifyFocusAsyncInvoke(1);

        reader.Failure = new ToolException("/Users/someone/private", failure: ToolFailure.GitUnavailable);
        await page.Find("button:not(.theme)").ClickAsync();
        Assert.Contains("Git is not available", page.Find("[role=alert]").TextContent);
        Assert.DoesNotContain("/Users/", page.Markup);
        Assert.Empty(page.FindAll(content));

        reader.Failure = null;
        var retry = page.Find("button:not(.theme)");
        Assert.Contains("Retry", retry.TextContent);
        await retry.ClickAsync();
        Assert.Empty(page.FindAll("[role=alert]"));
        Assert.NotEmpty(page.FindAll(content));
        Assert.Same(header, page.FindComponent<ComparisonHeader>().Instance);
        JSInterop.VerifyFocusAsyncInvoke(1);
    }

    private sealed class CountingReader() : RunReader(new Repository("/repository"))
    {
        public int Loads { get; private set; }
        public Exception? Failure { get; set; }

        public override Task<RunSnapshot> LoadAsync()
        {
            Loads++;
            return Failure is null ? Task.FromResult(Examples.Snapshot) : Task.FromException<RunSnapshot>(Failure);
        }
    }
}
