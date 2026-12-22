using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Core;
using VerdictTrail.Web.Components.Pages;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Decisions 17, and 1, 2, 5, 6 and 10 through the page: real evidence files and a real database.
public sealed class DecisionPageTests : EvidenceFolder, IAsyncLifetime
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private readonly BunitContext context = new();
    private readonly HeldReader reader;
    private readonly string ready;
    private readonly string blocked;

    public DecisionPageTests()
    {
        CommitNothing();
        var repository = new Repository(root);
        var criteria = Copy("specs/reservations/criteria.json");
        var report = Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx")));
        ready = Save("evidence", Make(criteria, Copy("specs/reservations/links.json"), report));
        blocked = Save("evidence-missing-link", Make(criteria, Copy("fixtures/demo/links-missing-ac01.json"), report));
        reader = new HeldReader(repository);
        context.Services.AddScoped<ReviewSession>();
        context.JSInterop.SetupVoid("verdictTrail.arrive").SetVoidResult();
        context.JSInterop.SetupVoid("verdictTrail.recover").SetVoidResult();
        context.Services.AddSingleton<RunReader>(reader);
        context.Services.AddSingleton(new HumanReview(reader, new DecisionStore(repository, TimeProvider.System)));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;
    public ValueTask DisposeAsync()
    {
        Dispose();
        return context.DisposeAsync();
    }

    private string Database => Path.Combine(root, "artifacts/decisions.db");
    private string Save(string name, Evidence value) => Write($"{Folder}/{name}.json", value.ToJson()).Sha256;

    private IRenderedComponent<RunPage> Open(string key)
    {
        var page = context.Render<RunPage>(p => p.Add(v => v.Key, key));
        page.WaitForElement(".meta", Patience);
        return page;
    }

    private static void Decide(IRenderedComponent<RunPage> page, string button, string reason)
    {
        page.Find("textarea").Input(reason);
        page.Find($"button.{button}").Click();
    }

    private static bool PanelHidden(IRenderedComponent<RunPage> page) =>
        page.Find("section[aria-labelledby=human-decision]").ParentElement!.HasAttribute("hidden");

    private static string? Draft(IRenderedComponent<RunPage> page) => page.Find("textarea").GetAttribute("value");

    [Fact]
    public void OpeningARunShowsThePanelAndCreatesNoFile()
    {
        var page = Open(ready);
        Assert.False(PanelHidden(page));
        // Only the panel says it on this screen.
        Assert.Equal(2, page.Markup.Split("Human approval pending").Length);
        Assert.Contains("Human approval pending", page.Find("section[aria-labelledby=human-decision]").TextContent);
        Assert.Contains("Independent review: none recorded", page.Markup);
        Assert.False(File.Exists(Database));
    }

    [Fact]
    public void ApprovingKeepsTheRunOnScreenAndShowsTheSavedRow()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "Checked the boundary.");
        page.WaitForAssertion(() => Assert.Contains("Checking the evidence and saving", page.Markup), Patience);
        reader.ReleaseOne();
        page.WaitForAssertion(() => Assert.Contains("Decision saved.", page.Markup), Patience);

        // The second check has not finished: the run stays, also when something else renders the page.
        page.FindComponent<RunBrowser>().Render(p => p.Add(v => v.SelectedCriterion, "AC-01"));
        Assert.NotNull(page.Find(".meta"));
        Assert.DoesNotContain("Checking runs", page.Markup);
        Assert.Empty(page.FindAll(".decision"));

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("Checked the boundary.", page.Find(".decision").TextContent), Patience);
        Assert.DoesNotContain("Human approval pending", page.Markup);
        Assert.Equal("", Draft(page));
        // Run title, saving status, criterion heading, saved row: each focused once.
        page.WaitForAssertion(() => Assert.Equal(4, context.JSInterop.VerifyFocusAsyncInvoke(4)
            .Select(call => call.Arguments[0]).Distinct().Count()), Patience);
    }

    [Fact]
    public void AnEditWhileDecidingUpdatesTheRunAndKeepsTheText()
    {
        var page = Open(ready);
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() =>
        {
            Assert.Contains("Nothing was saved", page.Find("#decision-problem").TextContent);
            Assert.Contains("1 reason, listed above", page.Find("#approval-blocked").TextContent);
            Assert.Contains(Reasons.Stale, page.Find(".causes").TextContent);
        }, Patience);
        Assert.Equal("My reason", Draft(page));
        Assert.False(File.Exists(Database));
    }

    [Fact]
    public void AnApprovalStopsApplyingAfterAnEditAndAppliesAgainWithoutIt()
    {
        var page = Open(ready);
        Decide(page, "approve", "Checked the boundary.");
        page.WaitForElement(".decision", Patience);
        var code = Path.Combine(root, "code.txt");

        File.WriteAllText(code, "edited");
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.Contains("No longer applies", page.Find(".decision").TextContent), Patience);
        Assert.Contains(Reasons.Stale, page.Find(".decision").TextContent);

        File.Delete(code);
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.DoesNotContain("No longer applies", page.Markup), Patience);
        Assert.Contains("Checked the boundary.", page.Find(".decision").TextContent);
    }

    [Fact]
    public void ACheckThatFailsAfterSavingStillConfirmsTheDecision()
    {
        var page = Open(ready);
        reader.FailAfter = 1;
        Decide(page, "reject", "Not enough.");
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        Assert.Contains("Git is not available", page.Markup);
        Assert.False(PanelHidden(page));
        Assert.Contains("Decision saved.", page.Markup);
        Assert.Contains("history was not loaded", page.Markup);
        // The focus moves after the render that shows the text.
        page.WaitForAssertion(() => context.JSInterop.Invocations.Last(call => call.Arguments.Count > 0).Arguments[0].ShouldBeElementReferenceTo(
            page.FindAll("section[aria-labelledby=human-decision] [role=status]").Single()), Patience);

        // Retry recovers from the same button. The old result is gone and nothing takes the focus.
        var focused = context.JSInterop.Invocations.Count;
        reader.FailAfter = null;
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.Contains("Not enough.", page.Find(".decision").TextContent), Patience);
        Assert.DoesNotContain("Decision saved.", page.Markup);
        Assert.Equal(focused, context.JSInterop.Invocations.Count);
    }

    [Fact]
    public void RefreshKeepsTheDraftEvenThroughAFailure()
    {
        var page = Open(ready);
        page.Find("button.approve").Click();
        page.WaitForElement("#decision-problem", Patience);
        page.Find("textarea").Input("Half a rea");

        reader.FailAfter = 0;
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        Assert.True(PanelHidden(page));

        reader.FailAfter = null;
        page.Find(".refresh").Click();
        page.WaitForElement(".meta", Patience);
        Assert.False(PanelHidden(page));
        Assert.Equal("Half a rea", Draft(page));
        Assert.Empty(page.FindAll("#decision-problem"));
    }

    [Fact]
    public void AnotherRunStartsEmptyAndNeverShowsTheResultOfTheFirst()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "For the first run");
        page.WaitForAssertion(() => Assert.Contains("Checking the evidence and saving", page.Markup), Patience);

        page.Render(p => p.Add(v => v.Key, blocked));
        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("criterion-unverified:AC-01", page.Find("#blocking-reasons").TextContent), Patience);
        page.WaitForState(() => File.Exists(Database), Patience);
        Assert.Equal("", Draft(page));
        Assert.DoesNotContain("Decision saved.", page.Markup);
        Assert.False(page.Find("button.reject").HasAttribute("disabled"));
        Assert.Empty(page.FindAll(".decision"));

        // It was saved for the run where the person decided.
        page.Render(p => p.Add(v => v.Key, ready));
        page.WaitForAssertion(() => Assert.Contains("For the first run", page.Find(".decision").TextContent), Patience);
    }

    // Decisions 18b and 18g
    [Fact]
    public void ChoosingACriterionKeepsTheOnePanelAndReadsNothing()
    {
        var page = Open(ready);
        page.Find("textarea").Input("Half a rea");
        var panel = page.FindComponent<DecisionPanel>().Instance;
        var loads = reader.Loads;
        // Reading a damaged history would show a problem.
        File.WriteAllText(Database, new string('x', 5000));

        foreach (var criterion in (string?[])["AC-01", "AC-02", null])
        {
            page.FindComponent<RunBrowser>().Render(p => p.Add(v => v.SelectedCriterion, criterion));
            Assert.Same(panel, page.FindComponent<DecisionPanel>().Instance);
            Assert.Equal("Half a rea", Draft(page));
        }

        // A section in the URL, for the jumps that reach the page.
        foreach (var end in (string[])["#human-decision", "?criterion=AC-01#criteria"])
        {
            context.Services.GetRequiredService<NavigationManager>().NavigateTo($"/runs/{ready}{end}");
            page.FindComponent<RunBrowser>().Render(p => p.Add(v => v.SelectedCriterion, end[0] == '?' ? "AC-01" : null));
            Assert.Same(panel, page.FindComponent<DecisionPanel>().Instance);
            Assert.Equal("Half a rea", Draft(page));
        }

        Assert.Equal(loads, reader.Loads);
        Assert.Empty(page.FindAll("section[aria-labelledby=human-decision] [role=alert]"));
    }

    // Decisions 18c
    [Fact]
    public void TheUnsentReasonWaitsForItsOwnRun()
    {
        var page = Open(ready);
        page.Find("textarea").Input("Half a rea");
        foreach (var key in (string[])[blocked, ready])
        {
            page.Render(p => p.Add(v => v.Key, key));
            page.WaitForElement(".meta", Patience);
            Assert.Equal(key == ready ? "Half a rea" : "", Draft(page) ?? "");
        }
    }

    // Decisions 18c, and closing the tab: the script asks while the attribute is there.
    [Fact]
    public async Task TheUnsentReasonOutlivesTheScreenUntilItIsSaved()
    {
        var page = Open(ready);
        Assert.Empty(page.FindAll("[data-unsent]"));
        page.Find("textarea").Input("Half a rea");
        Assert.NotNull(page.Find("[data-unsent]"));
        await context.DisposeComponentsAsync();

        var list = context.Render<RunsPage>();
        list.WaitForElement("a.run", Patience);
        Assert.NotNull(list.Find("[data-unsent]"));

        page = Open(ready);
        Assert.Equal("Half a rea", Draft(page));
        page.Find("button.reject").Click();
        page.WaitForElement(".decision", Patience);
        Assert.Empty(page.FindAll("[data-unsent]"));
        await context.DisposeComponentsAsync();
        Assert.Equal("", Draft(Open(ready)) ?? "");
    }

    // Decisions 18c: the person left before the result.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AResultThatArrivesAfterLeavingDropsTheReasonOnlyIfItWasSaved(bool saved)
    {
        var page = Open(ready);
        reader.Hold();
        if (!saved) File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        Decide(page, "approve", "Sent and left");
        page.WaitForAssertion(() => Assert.Contains("Checking the evidence and saving", page.Markup), Patience);
        await context.DisposeComponentsAsync();

        reader.ReleaseAll();
        if (saved) SpinWait.SpinUntil(() => File.Exists(Database), Patience);
        page = Open(ready);
        page.WaitForAssertion(() => Assert.Equal(saved ? "" : "Sent and left", Draft(page) ?? ""), Patience);
        Assert.Equal(saved, File.Exists(Database));
    }

    private IRenderedComponent<RunsPage> List()
    {
        var list = context.Render<RunsPage>();
        list.WaitForElement("a.run", Patience);
        return list;
    }

    private static string Row(IRenderedComponent<RunsPage> list, string key) =>
        list.Find($"a.run[href='/runs/{key}']").TextContent;

    // Run review 20g and 21f, Decisions 19
    [Fact]
    public async Task TheListShowsTheLatestHumanDecisionOfEachRun()
    {
        var list = List();
        Assert.Contains("Human approval pending", Row(list, ready));
        Assert.DoesNotContain("Human", Row(list, blocked));
        Assert.False(File.Exists(Database));

        var review = context.Services.GetRequiredService<HumanReview>();
        await review.SubmitAsync(ready, new(HumanOutcome.Rejected, "First thought."));
        await review.SubmitAsync(ready, new(HumanOutcome.Approved, "Checked the boundary."));
        await review.SubmitAsync(blocked, new(HumanOutcome.Rejected, "Not enough."));
        // The open list hears about each saved row.
        list.WaitForAssertion(() =>
        {
            Assert.Contains("Human · Approved", Row(list, ready));
            Assert.Contains("Human · Rejected", Row(list, blocked));
        }, Patience);
        Assert.Contains("Blocked", Row(list, blocked));

        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        list.Find(".refresh").Click();
        list.WaitForAssertion(() => Assert.Contains("Human · Approval no longer applies", Row(list, ready)), Patience);
        Assert.Contains("Human · Rejected", Row(list, blocked));
    }

    // Run review 20g and 21g
    [Fact]
    public void ADamagedHistoryLeavesTheListVisibleAndSaysNothingAboutApproval()
    {
        var list = List();
        File.WriteAllText(Database, new string('x', 5000));
        list.Find("input").Input("production");
        Assert.DoesNotContain("decisions.db", list.Markup);
        list.Find("input").Input("");

        list.Find(".refresh").Click();
        list.WaitForAssertion(() => Assert.Contains("artifacts/decisions.db", list.Find(".banner").TextContent), Patience);
        Assert.Equal(2, list.FindAll("a.run").Count);
        Assert.DoesNotContain("Human", Row(list, ready));
        Assert.DoesNotContain(root, list.Markup);
    }

    // Decisions 18d
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ALateResultAddsItsRowWithoutTouchingTheNewVisit(bool samePage)
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "From the first visit");
        page.WaitForAssertion(() => Assert.Contains("Checking the evidence and saving", page.Markup), Patience);

        if (samePage) page.Render(p => p.Add(v => v.Key, blocked));
        else await context.DisposeComponentsAsync();
        // The first check is still waiting. The new visit does its own.
        reader.Pass();
        if (samePage) page.Render(p => p.Add(v => v.Key, ready));
        else page = context.Render<RunPage>(p => p.Add(v => v.Key, ready));
        page.WaitForElement(".meta", Patience);
        // Not saved yet, so the text is still here.
        Assert.Equal("From the first visit", Draft(page));
        page.Find("textarea").Input("");
        page.Find("button.reject").Click();
        // The problem takes focus after the render that shows it.
        page.WaitForAssertion(() => context.JSInterop.Invocations.Last().Arguments[0].ShouldBeElementReferenceTo(
            page.Find("#decision-problem")), Patience);
        page.Find("textarea").Input("My next reason");
        var focused = context.JSInterop.Invocations.Count;

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("From the first visit", page.Find(".decision").TextContent), Patience);
        Assert.DoesNotContain("Decision saved.", page.Markup);
        Assert.Contains("Write a reason.", page.Find("#decision-problem").TextContent);
        Assert.Equal("My next reason", Draft(page));
        Assert.Equal(focused, context.JSInterop.Invocations.Count);
    }

    // Run review, URL and focus: the panel had the focus and is hidden, so the script finds it another place.
    [Fact]
    public void AFailedCheckAfterAProblemRecoversTheFocus()
    {
        var page = Open(ready);
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        reader.FailAfter = 1;
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        Assert.True(PanelHidden(page));
        page.WaitForAssertion(() => context.JSInterop.VerifyInvoke("verdictTrail.recover"), Patience);
    }

    // Decisions, Keyboard 4: the message waits until it can take the focus.
    [Fact]
    public void AProblemThatArrivesDuringARefreshTakesFocusWhenThePanelIsBack()
    {
        var page = Open(ready);
        reader.Hold();
        var loads = reader.Loads;
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() => Assert.Equal(loads + 1, reader.Loads), Patience);
        page.Find(".refresh").Click();
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        var focused = context.JSInterop.Invocations.Count;

        // The submission ends first and asks for another check. The run is still loading.
        reader.ReleaseOne();
        page.WaitForElement("#decision-problem", Patience);
        Assert.True(PanelHidden(page));
        Assert.Equal(focused, context.JSInterop.Invocations.Count);
        var problem = page.Find("#decision-problem").GetAttribute("blazor:elementReference");

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Equal(problem,
            Assert.IsType<ElementReference>(context.JSInterop.Invocations.Last().Arguments[0]).Id), Patience);
        Assert.False(PanelHidden(page));
        Assert.Equal("My reason", Draft(page));
    }

    [Fact]
    public void OneSubmissionTakesOneCheckBeforeSavingAndOneAfter()
    {
        var page = Open(ready);
        var loads = reader.Loads;
        Decide(page, "reject", "Not enough.");
        page.WaitForElement(".decision", Patience);
        Assert.Equal(loads + 2, reader.Loads);
    }

    [Fact]
    public void ADamagedHistoryLeavesTheRunVisible()
    {
        File.WriteAllText(Database, new string('x', 5000));
        var page = Open(ready);
        Assert.NotNull(page.Find(".meta"));
        Assert.Contains("artifacts/decisions.db", page.Find("section[aria-labelledby=human-decision] [role=alert]").TextContent);
        Assert.Empty(page.FindAll("button.approve, button.reject"));
        // Decisions 18e: the link still has a destination.
        Assert.NotNull(page.Find("#human-decision"));
        Assert.DoesNotContain(root, page.Markup);
    }

    [Fact]
    public void AnUnknownRunHasNoPanel()
    {
        var page = context.Render<RunPage>(p => p.Add(v => v.Key, "unknown"));
        page.WaitForAssertion(() => Assert.Contains("Run not found", page.Markup), Patience);
        Assert.True(PanelHidden(page));
    }

    /// <summary>The real reader, which a test can pause or make fail.</summary>
    private sealed class HeldReader(Repository repository) : RunReader(repository)
    {
        private readonly SemaphoreSlim gate = new(0);
        private volatile bool held;

        /// <summary>How many more loads work before every load fails.</summary>
        public int? FailAfter { get; set; }

        public int Loads { get; private set; }

        public void Hold() => held = true;
        /// <summary>Loads that start from now on do not wait. The ones that already wait still do.</summary>
        public void Pass() => held = false;
        public void ReleaseOne() => gate.Release();
        public void ReleaseAll()
        {
            held = false;
            gate.Release(10);
        }

        public override async Task<RunSnapshot> LoadAsync()
        {
            Loads++;
            if (FailAfter is { } left)
            {
                if (left == 0) throw new ToolException("private", failure: ToolFailure.GitUnavailable);
                FailAfter = left - 1;
            }

            if (held) await gate.WaitAsync();
            return await base.LoadAsync();
        }
    }
}
