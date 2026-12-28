using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// Comparison 9: every row of the states table and the link targets.
public class CompareViewTests : BunitContext
{
    public CompareViewTests() => JSInterop.SetupVoid(BrowserCalls.MoveFocus, _ => true).SetVoidResult();

    private IRenderedComponent<CompareView> Show(RunComparison comparison) =>
        Render<CompareView>(p => p.Add(v => v.State, new ViewState<RunComparison>.Ready(comparison)));

    private IRenderedComponent<CompareChoiceView> Show(ComparisonChoices? choices) =>
        Render<CompareChoiceView>(p => p.Add(v => v.State, new ViewState<ComparisonChoices?>.Ready(choices)));

    // Run review 23e: the only Refresh or Retry is in the shared header.
    [Fact]
    public void ComparisonLoadsAndFailsWithoutAButtonOfItsOwn()
    {
        var view = Render<CompareView>(p => p.Add(v => v.State, new ViewState<RunComparison>.Loading()));
        Assert.Contains("Checking runs", view.Markup);
        view.Render(p => p.Add(v => v.State, new ViewState<RunComparison>.Failed("Git unavailable")));
        Assert.Contains("Git unavailable", view.Find("[role=alert]").TextContent);
        Assert.Empty(view.FindAll("button"));
    }

    [Fact]
    public void ChoicesLoadAndFailWithoutAButtonOfTheirOwn()
    {
        var view = Render<CompareChoiceView>(p => p.Add(v => v.State, new ViewState<ComparisonChoices?>.Loading()));
        Assert.Contains("Checking runs", view.Markup);
        view.Render(p => p.Add(v => v.State, new ViewState<ComparisonChoices?>.Failed("Git unavailable")));
        Assert.Contains("Git unavailable", view.Find("[role=alert]").TextContent);
        Assert.Empty(view.FindAll("button"));
    }

    [Fact]
    public void ChoicesLinkToEachPairAndNameTheSameReport()
    {
        var links = Show(ComparisonExamples.Choices).FindAll("a.choice");
        Assert.Equal(ComparisonExamples.Choices.Others.Select(choice => choice.Href),
            links.Select(link => link.GetAttribute("href")!));
        Assert.Contains("Same report, another mapping", links[0].TextContent);
        Assert.DoesNotContain("Same report", links[1].TextContent);
    }

    // NuGet tool 21
    [Fact]
    public void ChoicesExplainThatThereIsNothingToCompareOrNoSuchRun()
    {
        var nothing = Show(ComparisonExamples.NoChoices);
        Assert.Equal("dotnet verdict-trail verify --criteria <path> --links <path>", nothing.Find("code.command").TextContent);
        Assert.DoesNotContain("demo", nothing.Markup);
        var missing = Show((ComparisonChoices?)null);
        Assert.Contains("Run not found", missing.Markup);
        Assert.NotNull(missing.Find("a[href='/']"));
    }

    // Comparison 2
    [Fact]
    public void FixedDefectShowsTheChangeAndKeepsTheOtherFourVisible()
    {
        var view = Show(ComparisonExamples.FixedDefect);
        Assert.Equal(5, view.FindAll(".criterion").Count);
        var changed = Assert.Single(view.FindAll(".criterion[data-change=Changed]"));
        Assert.Contains("AC-01", changed.TextContent);
        Assert.Contains("Changed", changed.TextContent);
        Assert.Equal(["Failed", "Passed"], changed.QuerySelectorAll(".badge").Select(badge => badge.TextContent.Trim()));
        Assert.Equal(["201", "409", "201", "201"],
            changed.QuerySelectorAll(".compare code").Select(value => value.TextContent));
        Assert.Contains("Variant: Different", view.Markup);
        Assert.Contains("Code: Same", view.Markup);
    }

    // Comparison 16
    [Fact]
    public void ADifferentHashDoesNotMeanThatTheCodeChanged()
    {
        const string Notice = "The code changed, or the runs are from versions with another hash.";
        var view = Show(ComparisonExamples.StaleSide);
        Assert.Contains("Code: Different", view.Markup);
        Assert.Contains(view.FindAll(".banner"), banner => banner.TextContent.Contains(Notice));

        foreach (var other in new[] { ComparisonExamples.FixedDefect, ComparisonExamples.ImportedSide })
        {
            Assert.DoesNotContain(Notice, Show(other).Markup);
        }
    }

    // Comparison 3
    [Fact]
    public void MissingLinkIsTheSameReportWithAnotherMappingAndStaysBlocked()
    {
        var view = Show(ComparisonExamples.MissingLink);
        Assert.Contains("Report: Same", view.Markup);
        Assert.Contains("Mapping: Different", view.Markup);
        var changed = view.Find(".criterion[data-change=Changed]");
        Assert.Contains("Unverified", changed.TextContent);
        Assert.Contains("No linked test", changed.TextContent);
        Assert.Contains("Blocked", view.Find("[data-side=after]").TextContent);
        Assert.Contains("criterion-unverified:AC-01", view.Find("[data-side=after]").TextContent);
    }

    [Fact]
    public void LinksNameTheSideTheyOpen()
    {
        var (before, after) = (ComparisonExamples.FixedDefect.Before!.Key, ComparisonExamples.FixedDefect.After!.Key);
        var view = Show(ComparisonExamples.FixedDefect);
        Assert.Equal($"/compare/{after}/{before}", view.Find("a.swap").GetAttribute("href"));
        var links = view.Find(".criterion").QuerySelectorAll("a");
        Assert.Equal([$"/runs/{before}?criterion=AC-01", $"/runs/{after}?criterion=AC-01"],
            links.Select(link => link.GetAttribute("href")!));
        Assert.Equal(["View AC-01 before", "View AC-01 after"], links.Select(link => link.TextContent.Trim()));
    }

    [Fact]
    public void NoDifferencesStillShowsAllFive()
    {
        var view = Show(ComparisonExamples.NoDifferences);
        Assert.Contains("No criterion changed", view.Markup);
        Assert.Equal(5, view.FindAll(".criterion[data-change=Same]").Count);
    }

    [Fact]
    public void SameFileTwiceIsNamedInsteadOfCompared()
    {
        var view = Show(ComparisonExamples.SameFile);
        Assert.Contains("Both sides are the same evidence", view.Markup);
        Assert.Empty(view.FindAll("a.swap"));
    }

    [Fact]
    public void ACriterionOnOneSideNeverReadsAsFailed()
    {
        var view = Show(ComparisonExamples.OneSidedCriterion);
        var single = view.Find(".criterion[data-change=OnlyAfter]");
        Assert.Contains("Only after", single.TextContent);
        Assert.DoesNotContain("Failed", single.TextContent);
        Assert.Single(single.QuerySelectorAll("a"));
        Assert.Contains("The same ID may stand for different rules", view.Markup);
        // The summary agrees with the rows: this criterion did not change, it has nothing to compare with.
        Assert.Equal("1 only after · 4 unchanged", view.Find(".overview p").TextContent);
    }

    // Keyboard. The router does not move focus when only the keys of the same page change.
    [Fact]
    public void FocusGoesToTheHeadingOnEachNewUrlAndStaysPutOnRefresh()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/compare/a/b");
        var view = Show(ComparisonExamples.FixedDefect);
        var heading = JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0];
        heading.ShouldBeElementReferenceTo(view.Find("h1"));

        view.Render(p => p.Add(v => v.State, new ViewState<RunComparison>.Loading()));
        view.Render(p => p.Add(v => v.State, new ViewState<RunComparison>.Failed("Git unavailable")));
        view.Render(p => p.Add(v => v.State, new ViewState<RunComparison>.Ready(ComparisonExamples.FixedDefect)));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);

        navigation.NavigateTo("/compare/b/a");
        view.Render(p => p.Add(v => v.State, new ViewState<RunComparison>.Loading()));
        // The same reference twice: one h1 lives through every state.
        Assert.All(JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2), call => Assert.Equal(heading, call.Arguments[0]));
    }

    public static TheoryData<string, string, string> Sides => new()
    {
        { nameof(ComparisonExamples.ImportedSide), "after", "evidence-not-bound-to-code" },
        { nameof(ComparisonExamples.StaleSide), "before", "evidence-stale" },
        { nameof(ComparisonExamples.DamagedSide), "after", "cannot be trusted" },
    };

    [Theory]
    [MemberData(nameof(Sides))]
    public void EachSideKeepsItsOwnProblem(string example, string side, string expected)
    {
        var view = Show(Find(example));
        Assert.Contains(expected, view.Find($"[data-side={side}]").TextContent);
        Assert.DoesNotContain(expected, view.Find($"[data-side={(side == "after" ? "before" : "after")}]").TextContent);
    }

    [Fact]
    public void WhatCannotBeComparedIsUnknown()
    {
        var imported = Show(ComparisonExamples.ImportedSide);
        Assert.Contains("Code: Unknown", imported.Markup);
        Assert.Contains("Variant: Unknown", imported.Markup);
        Assert.Contains("Report: Unknown", Show(ComparisonExamples.DamagedSide).Markup);
    }

    // Comparison 5
    [Theory]
    [InlineData(nameof(ComparisonExamples.BeforeNotFound), true, false)]
    [InlineData(nameof(ComparisonExamples.AfterNotFound), false, true)]
    [InlineData(nameof(ComparisonExamples.NeitherFound), true, true)]
    public void SaysWhichSideIsMissing(string example, bool before, bool after)
    {
        var view = Show(Find(example));
        Assert.Equal(before, view.Markup.Contains("Run before not found", StringComparison.Ordinal));
        Assert.Equal(after, view.Markup.Contains("Run after not found", StringComparison.Ordinal));
        Assert.NotNull(view.Find("a[href='/']"));
        Assert.Empty(view.FindAll(".criterion"));
    }

    private static RunComparison Find(string name) =>
        (RunComparison)typeof(ComparisonExamples).GetField(name)!.GetValue(null)!;
}
