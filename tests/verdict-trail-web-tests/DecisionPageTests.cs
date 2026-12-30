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
public sealed partial class DecisionPageTests : EvidenceFolder, IAsyncLifetime
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private TimeSpan closing = Patience;
    private readonly BunitContext context = new();
    private readonly HeldReader reader;
    private readonly DecisionStore store;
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
        context.JSInterop.SetupVoid(BrowserCalls.MoveFocus, _ => true).SetVoidResult();
        context.Services.AddSingleton<RunReader>(reader);
        store = new DecisionStore(repository, TimeProvider.System);
        context.Services.AddSingleton(new HumanReview(reader, store));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;
    public async ValueTask DisposeAsync()
    {
        try
        {
            // Without screens, no result starts another check.
            await context.DisposeComponentsAsync();
            reader.End();
            await Until(() => Task.FromResult(reader.Given == reader.Loads && !Review.IsSaving(ready) && !Review.IsSaving(blocked)), closing);
        }
        finally
        {
            await context.DisposeAsync();
        }

        // Only here, because after a wait that ran out of time a check can still use the folder.
        Dispose();
    }

    // Every check has ended also before the next one starts, so a wait that only compares both counters can end too early. It has
    // to say how many. These are the places that ask for both at once. Settle is for what must not happen, and also gives it time.
    // DisposeAsync is the end of a test, without screens. The others say how many. This looks at who asks, not at what they compare:
    // the next test does it for Ended, which all the others use.
    [Fact]
    public void AWaitForTheChecksOfAPageSaysHowMany() => Assert.Equal(
        [
            "DecisionPageTests.AnOlderCheckThatEndsLaterDoesNotBringTheApprovalBack",
            "DecisionPageTests.AnOlderCheckThatEndsLaterDoesNotBringTheApprovalBack",
            "DecisionPageTests.DisposeAsync",
            "DecisionPageTests.Ended",
            "DecisionPageTests.Settle",
            "DecisionPageTests.TheCheckOfALateRefusalGivesWayToWhatThePersonDoesNext",
            "DecisionPageTests.TheFolderIsDeletedOnlyAfterEveryCheckAndSaveEnded",
        ],
        CompiledCalls.CallersOfAll(
            typeof(HeldReader).Assembly,
            called => called.DeclaringType == typeof(HeldReader) && called.Name == "get_Loads",
            called => called.DeclaringType == typeof(HeldReader) && called.Name is "get_Read" or "get_Given"));

    // The control of Ended itself: with one check that ended, a wait for two goes on.
    [Fact]
    public async Task AWaitForTwoChecksDoesNotEndWithOne()
    {
        await reader.LoadAsync();
        var two = Ended(2);
        await Task.Delay(100, Xunit.TestContext.Current.CancellationToken);
        Assert.False(two.IsCompleted);

        await reader.LoadAsync();
        await two;
    }

    // A check that does not end can still read the folder, so the test says so and leaves it.
    [Fact]
    public async Task AFolderThatACheckStillUsesIsNotDeleted()
    {
        var other = new DecisionPageTests { closing = TimeSpan.FromMilliseconds(200) };
        other.reader.StartOneThatDoesNotEnd();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await other.DisposeAsync());

        Assert.True(Directory.Exists(other.root));
        other.Dispose();
    }

    // The control of what this class shares: a check that still runs would read a folder that is half deleted, or write in it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheFolderIsDeletedOnlyAfterEveryCheckAndSaveEnded(bool afterReading)
    {
        var other = new DecisionPageTests();
        var page = other.Open(other.ready);
        // Waiting to read its files, or with its result still held.
        if (afterReading) other.reader.HoldAfter(0);
        else other.reader.Hold();
        Decide(page, "approve", "Still running");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        var (review, loads) = (other.Review, other.reader.Loads);

        await other.DisposeAsync();

        Assert.Equal((loads, loads), (other.reader.Loads, other.reader.Given));
        Assert.False(review.IsSaving(other.ready));
        Assert.False(Directory.Exists(other.root));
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

    /// <summary>
    /// What it says about a decision from an earlier visit. The live region is always there, so that it is announced.
    /// Text that nobody can see fails the test. The effect of the styles is checked in a browser.
    /// </summary>
    private static string Notice(IRenderedComponent<RunPage> page)
    {
        var region = page.Find("#earlier-decision[aria-live=polite][aria-atomic=true]");
        var text = region.TextContent.Trim();
        for (var element = text.Length == 0 ? null : region; element is not null; element = element.ParentElement)
            Assert.False(element.HasAttribute("hidden") || element.GetAttribute("aria-hidden") == "true", "The notice is hidden.");
        return text;
    }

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
        Assert.DoesNotContain("Human approval pending", page.Markup);

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("Checked the boundary.", page.Find(".decision").TextContent), Patience);
        Assert.DoesNotContain("Human approval pending", page.Markup);
        Assert.Equal("", Draft(page));
        // Run title, saving status, criterion heading, saved row: each focused once.
        page.WaitForAssertion(() => Assert.Equal(4, context.JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 4)
            .Select(call => call.Arguments[0]).Distinct().Count()), Patience);
    }

    // On the run page: approval is pending only without decisions. The row is saved, and the check that shows it still waits.
    [Fact]
    public void ApprovalIsNotPendingWhileASecondDecisionIsSavedBeforeTheFirstRowIsShown()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "First");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        reader.ReleaseOne();
        page.WaitForAssertion(() => Assert.Contains("Decision saved.", page.Markup), Patience);

        Decide(page, "reject", "Second");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        Assert.Empty(page.FindAll(".decision"));
        Assert.DoesNotContain("Human approval pending", page.Markup);

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".decision").Count), Patience);
    }

    // The same, when the person left and came back: this visit does not show the result.
    [Fact]
    public async Task ApprovalIsNotPendingAfterADecisionOfAnEarlierVisitIsSaved()
    {
        var page = await ReturnWhileSaving(HumanOutcome.Approved, "Sent and left");
        Assert.Contains("Human approval pending", page.Markup);
        reader.Hold();
        reader.ReleaseOne();
        page.WaitForAssertion(() => Assert.False(Saving(page)), Patience);
        Assert.Empty(page.FindAll(".decision"));
        Assert.DoesNotContain("Decision saved.", page.Markup);
        Assert.DoesNotContain("Human approval pending", page.Markup);

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("Sent and left", page.Find(".decision").TextContent), Patience);

        // Another run without decisions still waits for one.
        var other = Write($"{Folder}/evidence-other.json", File.ReadAllText(ReadyFile) + "\n").Sha256;
        page.Render(p => p.Add(v => v.Key, other));
        page.WaitForAssertion(() => Assert.Contains("Human approval pending", page.Markup), Patience);
        Assert.Empty(page.FindAll(".decision"));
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
        page.WaitForAssertion(() => context.JSInterop.Invocations[BrowserCalls.MoveFocus].Last().Arguments[0].ShouldBeElementReferenceTo(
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
        // The event waits its turn if the page is still finishing its first render.
        page.WaitForElement("[data-unsent]", Patience);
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

    private HumanReview Review => context.Services.GetRequiredService<HumanReview>();

    private IEnumerable<(HumanOutcome, string)> Rows(string key) => store.Read(key).Select(row => (row.Outcome, row.Reason));

    /// <summary>For what no render announces.</summary>
    private static async Task Until(Func<Task<bool>> done, TimeSpan? limit = null)
    {
        using var patience = new CancellationTokenSource(limit ?? Patience);
        while (!await done()) await Task.Delay(20, patience.Token);
    }

    /// <summary>Waits until this many checks have started, counting from the first one, and all of them have ended.</summary>
    private Task Ended(int loads) => Until(() => Task.FromResult(reader.Loads == loads && reader.Given == loads));

    // What a click would raise, without the button that could stop it.
    private static Task Raise(IRenderedComponent<RunPage> page, HumanOutcome outcome, string reason) => page.InvokeAsync(() =>
        page.FindComponent<DecisionPanel>().Instance.OnDecide.InvokeAsync(new DecisionRequest(outcome, reason)));

    private static bool Saving(IRenderedComponent<RunPage> page) => page.Markup.Contains("Checking the evidence and saving") &&
        page.FindAll("button.approve[disabled], button.reject[disabled]").Count == 2;

    /// <summary>Decides on the ready run, leaves while its check waits and opens it again.</summary>
    private async Task<IRenderedComponent<RunPage>> ReturnWhileSaving(HumanOutcome outcome, string reason, bool samePage = false)
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, outcome == HumanOutcome.Approved ? "approve" : "reject", reason);
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);

        // The first check is still waiting. Every other screen does its own.
        reader.Pass();
        if (samePage)
        {
            page.Render(p => p.Add(v => v.Key, blocked));
            page.WaitForElement(".meta", Patience);
            page.Render(p => p.Add(v => v.Key, ready));
        }
        else
        {
            await context.DisposeComponentsAsync();
            page = context.Render<RunPage>(p => p.Add(v => v.Key, ready));
        }

        page.WaitForElement(".meta", Patience);
        // The title takes focus after the render that shows it.
        await Until(() => page.InvokeAsync(() => context.JSInterop.Invocations[BrowserCalls.MoveFocus].LastOrDefault().Arguments?[0]
            is ElementReference target && target.Id == page.Find("h1").GetAttribute("blazor:elementReference")));
        return page;
    }

    // Decisions 15 and 18d: whichever ends first, the evidence gets one row for one decision at a time.
    [Theory]
    [InlineData(HumanOutcome.Approved, HumanOutcome.Rejected, true)]
    [InlineData(HumanOutcome.Approved, HumanOutcome.Rejected, false)]
    [InlineData(HumanOutcome.Approved, HumanOutcome.Approved, false)]
    [InlineData(HumanOutcome.Rejected, HumanOutcome.Approved, true)]
    [InlineData(HumanOutcome.Rejected, HumanOutcome.Approved, false)]
    [InlineData(HumanOutcome.Rejected, HumanOutcome.Rejected, false)]
    public async Task ASecondDecisionWaitsUntilTheFirstIsSaved(HumanOutcome first, HumanOutcome second, bool samePage)
    {
        var page = await ReturnWhileSaving(first, "From the first visit", samePage);
        var focused = context.JSInterop.Invocations.Count;
        // Not saved yet, so the text is still here and can be edited.
        Assert.Equal("From the first visit", Draft(page));

        // Neither the page nor the server takes the same or the opposite decision meanwhile.
        await Raise(page, second, "From the first visit");
        Assert.IsNotType<SubmitState.Saved>(await Review.SubmitAsync(ready, new(second, "From the first visit")));
        Assert.Empty(Rows(ready));
        Assert.True(Saving(page));
        page.Find("textarea").Input("My next reason");

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("From the first visit", page.Find(".decision").TextContent), Patience);
        Assert.Equal([(first, "From the first visit")], Rows(ready));
        Assert.DoesNotContain("Decision saved.", page.Markup);
        Assert.Empty(page.FindAll("#decision-problem"));
        Assert.Equal("My next reason", Draft(page));
        Assert.Equal(focused, context.JSInterop.Invocations.Count);

        // It ended, so the person can change their mind.
        Assert.False(Saving(page));
        page.Find(second == HumanOutcome.Approved ? "button.approve" : "button.reject").Click();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".decision").Count), Patience);
        Assert.Equal([(second, "My next reason"), (first, "From the first visit")], Rows(ready));
        await context.DisposeComponentsAsync();
        Assert.Contains($"Human · {second}", Row(List(), ready));
    }

    // Decisions 18d: the database refused the row, so the evidence on screen is still right.
    [Fact]
    public async Task ASaveThatFailsAfterReturningLeavesTheTextAndTheButtons()
    {
        var page = await ReturnWhileSaving(HumanOutcome.Approved, "Try this");
        Assert.True(Saving(page));
        var loads = reader.Loads;
        var focused = context.JSInterop.Invocations.Count;
        File.WriteAllText(Database, new string('x', 5000));

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.False(Saving(page)), Patience);
        Assert.Equal("Try this", Draft(page));
        Assert.NotNull(page.Find("[data-unsent]"));
        Assert.Equal(loads, reader.Loads);
        // It says so and why, without passing for a problem of this visit or taking the focus.
        page.WaitForAssertion(() => Assert.Contains("The earlier decision was not saved.", Notice(page)), Patience);
        Assert.Contains("not saved. artifacts/decisions.db", Notice(page));
        Assert.DoesNotContain(root, page.Markup);
        Assert.Empty(page.FindAll("#decision-problem"));
        Assert.Equal(focused, context.JSInterop.Invocations.Count);
        page.FindComponent<RunBrowser>().Render(p => p.Add(v => v.SelectedCriterion, "AC-01"));
        Assert.NotEqual("", Notice(page));

        File.Delete(Database);
        page.Find("button.approve").Click();
        Assert.Equal("", Notice(page));
        page.WaitForElement(".decision", Patience);
        Assert.Equal("", Notice(page));
        Assert.Equal([(HumanOutcome.Approved, "Try this")], Rows(ready));
    }

    // Decisions 5, 6 and 18d: the check of the first visit found the edit, so this one cannot keep vouching for the run.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnEditFoundAfterReturningUpdatesTheRunAndTheEarlierApproval(bool samePage)
    {
        await Review.SubmitAsync(ready, new(HumanOutcome.Approved, "Earlier approval"));
        var page = await ReturnWhileSaving(HumanOutcome.Approved, "From the first visit", samePage);
        Assert.Contains("Ready for review", page.Find(".summary .badge").TextContent);
        Assert.DoesNotContain("No longer applies", page.Find(".decision").TextContent);
        page.Find("textarea").Input("My next reason");
        var focused = context.JSInterop.Invocations.Count;
        var code = Path.Combine(root, "code.txt");
        File.WriteAllText(code, "edited");
        var loads = reader.Loads;

        // The edit stays, and nobody presses Refresh.
        reader.ReleaseAll();
        page.WaitForAssertion(() =>
        {
            Assert.Contains("Blocked", page.Find(".summary .badge").TextContent);
            Assert.Contains(Reasons.Stale, page.Find(".causes").TextContent);
            Assert.Contains("No longer applies", page.Find(".decision").TextContent);
            Assert.Equal("true", page.Find("button.approve").GetAttribute("aria-disabled"));
        }, Patience);
        Assert.False(Saving(page));
        Assert.Equal([(HumanOutcome.Approved, "Earlier approval")], Rows(ready));
        Assert.Contains("The earlier decision was not saved. The run was no longer ready for review.", Notice(page));
        Assert.Contains(Reasons.Stale, Notice(page));
        // Nothing of the first visit is shown as a result of this one.
        Assert.Empty(page.FindAll("#decision-problem"));
        Assert.Equal("My next reason", Draft(page));
        Assert.NotNull(page.Find("[data-unsent]"));
        Assert.Equal(focused, context.JSInterop.Invocations.Count);

        // The result asks for one more check. It fails if the file goes away while it reads, and then the notice has to wait again.
        await Ended(loads + 1);
        File.Delete(code);
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.False(page.Find("button.approve").HasAttribute("aria-disabled")), Patience);
        Assert.Equal("", Notice(page));
        page.Find("button.approve").Click();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".decision").Count), Patience);
        Assert.Equal([(HumanOutcome.Approved, "My next reason"), (HumanOutcome.Approved, "Earlier approval")], Rows(ready));
    }

    // Decisions 18d: nobody was looking at the run when its save failed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASaveThatFailsOnAnotherScreenIsToldOnceWhenItsRunIsOpened(bool edited)
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "Sent and left");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        await context.DisposeComponentsAsync();
        reader.Pass();
        var list = List();
        File.WriteAllText(edited ? Path.Combine(root, "code.txt") : Database, new string('x', 5000));
        reader.ReleaseAll();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        Assert.DoesNotContain("not saved", list.Markup);
        await context.DisposeComponentsAsync();

        // Another run says nothing. A failed check hides the panel, so Retry does not lose what nobody saw.
        page = Open(blocked);
        Assert.Equal("", Notice(page));
        reader.FailAfter = 0;
        page.Render(p => p.Add(v => v.Key, ready));
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        Assert.True(PanelHidden(page));
        reader.FailAfter = null;
        page.Find(".refresh").Click();
        page.WaitForElement(".meta", Patience);
        Assert.False(PanelHidden(page));
        // The damaged database also leaves the history unavailable.
        Assert.Contains("The earlier decision was not saved.", Notice(page));
        Assert.Contains(edited ? Reasons.Stale : "artifacts/decisions.db", Notice(page));

        foreach (var key in (string[])[blocked, ready])
        {
            page.Render(p => p.Add(v => v.Key, key));
            page.WaitForElement(".meta", Patience);
            Assert.Equal("", Notice(page));
        }
    }

    // Decisions 18d: this visit already showed the problem as its own.
    [Fact]
    public async Task AProblemAlreadyShownIsNotToldAgain()
    {
        var page = Open(ready);
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        Decide(page, "approve", "My reason");
        page.WaitForElement("#decision-problem", Patience);
        Assert.Equal("", Notice(page));
        page.WaitForElement("#approval-blocked", Patience);
        await context.DisposeComponentsAsync();
        Assert.Equal("", Notice(Open(ready)));
    }

    // Decisions 18d
    [Fact]
    public async Task AnotherRunCanBeDecidedWhileTheFirstIsSaved()
    {
        var page = await ReturnWhileSaving(HumanOutcome.Approved, "For the first run");
        page.Render(p => p.Add(v => v.Key, blocked));
        page.WaitForElement(".meta", Patience);
        Assert.False(Saving(page));
        Decide(page, "reject", "For the second run");
        page.WaitForElement(".decision", Patience);
        Assert.Equal([(HumanOutcome.Rejected, "For the second run")], Rows(blocked));
        Assert.Empty(Rows(ready));

        reader.ReleaseAll();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        Assert.Equal([(HumanOutcome.Approved, "For the first run")], Rows(ready));
        Assert.Contains("Decision saved.", page.Markup);
        Assert.Single(page.FindAll(".decision"));
    }

    public enum Elsewhere { List, Choices, Comparison }

    // Decisions 18c: the script asks while the attribute is there, and nobody touches the screen after the save.
    [Theory]
    [InlineData(Elsewhere.List, "saved")]
    [InlineData(Elsewhere.Choices, "saved")]
    [InlineData(Elsewhere.Comparison, "saved")]
    [InlineData(Elsewhere.List, "another draft")]
    [InlineData(Elsewhere.Choices, "another draft")]
    [InlineData(Elsewhere.List, "refused")]
    [InlineData(Elsewhere.Choices, "refused")]
    public async Task ALateSaveStopsTheQuestionOnTheScreenThatIsOpen(Elsewhere screen, string end)
    {
        var session = context.Services.GetRequiredService<ReviewSession>();
        var page = Open(ready);
        if (end == "another draft") session.KeepUnsent(blocked, "For the other run");
        reader.Hold();
        Decide(page, "approve", "Sent and left");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        await context.DisposeComponentsAsync();
        reader.Pass();

        IRenderedComponent<IComponent> open = screen switch
        {
            Elsewhere.List => context.Render<RunsPage>(),
            Elsewhere.Choices => context.Render<CompareChoicePage>(p => p.Add(v => v.Key, ready)),
            _ => context.Render<ComparePage>(p => p.Add(v => v.Before, ready).Add(v => v.After, blocked)),
        };
        open.WaitForAssertion(() => Assert.DoesNotContain("Checking", open.Markup), Patience);
        Assert.NotNull(open.Find("[data-unsent]"));

        if (end == "refused") File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        reader.ReleaseAll();
        if (end == "saved")
        {
            open.WaitForAssertion(() => Assert.Empty(open.FindAll("[data-unsent]")), Patience);
            Assert.Single(Rows(ready));
            return;
        }

        // Another submission is accepted only after the first one ended.
        if (end == "refused")
        {
            await Until(async () => await Review.SubmitAsync(ready, new(HumanOutcome.Approved, "Probe")) is SubmitState.NoLongerReady);
            Assert.Equal("Sent and left", session.Unsent(ready));
            Assert.Empty(Rows(ready));
        }
        else
        {
            await Until(() => Task.FromResult(session.Unsent(ready).Length == 0));
            Assert.Single(Rows(ready));
        }

        Assert.NotNull(open.Find("[data-unsent]"));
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
        private TaskCompletionSource? lateResult;
        private readonly List<TaskCompletionSource> lateResults = [];
        private int beforeLate;
        // Loads can overlap in several threads.
        private int loads, read, given;

        /// <summary>How many more loads work before every load fails.</summary>
        public int? FailAfter { get; set; }

        public int Loads => Volatile.Read(ref loads);

        public void Hold() => held = true;
        /// <summary>Loads that start from now on do not wait. The ones that already wait still do.</summary>
        public void Pass() => held = false;
        public void ReleaseOne() => gate.Release();
        public void ReleaseAll()
        {
            held = false;
            gate.Release(10);
        }

        /// <summary>One load reads its files when it is its turn, and gives the result only when the test sets this.</summary>
        /// <param name="others">How many loads read before that one.</param>
        public TaskCompletionSource HoldAfter(int others)
        {
            lateResult = new(TaskCreationOptions.RunContinuationsAsynchronously);
            beforeLate = others;
            lateResults.Add(lateResult);
            return lateResult;
        }

        /// <summary>Nothing waits any more, also when a test stopped before it gave a late result.</summary>
        public void End()
        {
            foreach (var late in lateResults) late.TrySetResult();
            ReleaseAll();
        }

        public void StartOneThatDoesNotEnd() => Interlocked.Increment(ref loads);

        /// <summary>Forgets the releases that nobody used, so the next Hold holds.</summary>
        public void Drain()
        {
            while (gate.Wait(0)) { }
        }

        /// <summary>Loads that read the files, and loads that ended.</summary>
        public int Read => Volatile.Read(ref read);
        public int Given => Volatile.Read(ref given);

        public override async Task<RunSnapshot> LoadAsync()
        {
            Interlocked.Increment(ref loads);
            try
            {
                return await ReadAsync();
            }
            finally
            {
                Interlocked.Increment(ref given);
            }
        }

        private async Task<RunSnapshot> ReadAsync()
        {
            if (FailAfter is { } left)
            {
                if (left == 0) throw new ToolException("private", failure: ToolFailure.GitUnavailable);
                FailAfter = left - 1;
            }

            if (held) await gate.WaitAsync();
            var late = lateResult is not null && Interlocked.Decrement(ref beforeLate) < 0
                ? Interlocked.Exchange(ref lateResult, null) : null;
            var result = await base.LoadAsync();
            Interlocked.Increment(ref read);
            if (late is not null) await late.Task;
            return result;
        }
    }
}
