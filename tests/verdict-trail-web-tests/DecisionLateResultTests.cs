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

// Decisions 18h to 18l: a save that ends late, and what each screen may still say about its evidence.
public sealed partial class DecisionPageTests
{
    public enum Change { Blocked, Deleted, Rewritten }

    private string ReadyFile => Path.Combine(root, Folder, "evidence.json");
    private string Code => Path.Combine(root, "code.txt");

    /// <summary>What happens to the evidence while the save waits. A rewritten file keeps its run ID and gets another key.</summary>
    private void Apply(Change change)
    {
        if (change == Change.Blocked) File.WriteAllText(Code, "edited");
        else if (change == Change.Deleted) File.Delete(ReadyFile);
        else File.AppendAllText(ReadyFile, "\n");
    }

    private Task ApproveBefore() => Review.SubmitAsync(ready, new(HumanOutcome.Approved, "Earlier approval"));

    /// <summary>Approves the ready run and leaves its page while the check of that save waits.</summary>
    private async Task LeaveWhileSaving()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "Sent and left");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        await context.DisposeComponentsAsync();
        reader.Pass();
    }

    /// <summary>Leaves a decision that was not saved and that no screen has told.</summary>
    private async Task LeaveUntold(bool edited)
    {
        await LeaveWhileSaving();
        if (edited) File.WriteAllText(Code, "edited");
        else File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseAll();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        reader.Drain();
        // The run opens as usual from here on.
        File.Delete(edited ? Code : Database);
    }

    /// <summary>For what must not happen: every load gave its result, and the screen had time to react to it.</summary>
    private async Task Settle()
    {
        await Until(() => Task.FromResult(reader.Given == reader.Loads));
        await Task.Delay(50, Xunit.TestContext.Current.CancellationToken);
    }

    private int Focused => context.JSInterop.Invocations.Count(call => call.Identifier != "verdictTrail.recover");

    // Decisions 6 and 18h, Run review 21f
    [Theory]
    [InlineData(Change.Blocked)]
    [InlineData(Change.Deleted)]
    [InlineData(Change.Rewritten)]
    public async Task ALateRefusalChangesTheOpenListWithoutARefresh(Change change)
    {
        await ApproveBefore();
        await LeaveWhileSaving();
        var session = context.Services.GetRequiredService<ReviewSession>();
        session.LastOpened = ready;
        var list = List();
        list.Find("input").Input("same-id");
        await Until(() => Task.FromResult(session.Query.Search == "same-id"));
        var query = session.Query;
        Assert.Contains("Human · Approved", Row(list, ready));
        // Title and saving status of the page that was left, and the row that it returns to.
        list.WaitForAssertion(() => Assert.Equal(3, Focused), Patience);
        var (loads, focused) = (reader.Loads, Focused);

        // The check that follows waits, so this is what the result alone changes.
        reader.Hold();
        Apply(change);
        reader.ReleaseOne();
        list.WaitForAssertion(() => Assert.DoesNotContain("Human · Approved", list.Markup), Patience);
        await Until(() => Task.FromResult(reader.Loads == loads + 1));
        if (change == Change.Blocked)
        {
            Assert.Contains("Blocked", Row(list, ready));
            Assert.Contains("Human · Approval no longer applies", Row(list, ready));
        }
        else
        {
            Assert.Empty(list.FindAll($"a.run[href='/runs/{ready}']"));
        }

        reader.ReleaseAll();
        // The whole list was checked again: an edit also blocks the other run, and a new file has its own row.
        list.WaitForAssertion(() =>
        {
            if (change == Change.Blocked) Assert.Contains("+1 more", Row(list, blocked));
            Assert.Equal(change == Change.Deleted ? 1 : 2, list.FindAll("a.run").Count);
        }, Patience);
        Assert.DoesNotContain("Human · Approved", list.Markup);
        Assert.DoesNotContain("not saved", list.Markup);
        Assert.Equal(query, session.Query);
        Assert.Equal(focused, Focused);
        Assert.Equal([(HumanOutcome.Approved, "Earlier approval")], Rows(ready));
        // The row that had the focus can be gone. The script leaves any other focus where it is.
        await Until(() => Task.FromResult(context.JSInterop.Invocations["verdictTrail.recover"].Count > 0));
        await context.DisposeComponentsAsync();
        reader.Drain();

        if (change != Change.Blocked) return;
        Assert.Contains("The earlier decision was not saved.", Notice(Open(ready)));
        await context.DisposeComponentsAsync();
        Assert.Equal("", Notice(Open(ready)));
    }

    // Decisions 18h: with the filter on Ready, the row goes away.
    [Fact]
    public async Task ALateRefusalKeepsTheFilterOfTheList()
    {
        await ApproveBefore();
        await LeaveWhileSaving();
        var list = List();
        list.FindAll(".filter")[2].Click();
        list.WaitForAssertion(() => Assert.Single(list.FindAll("a.run")), Patience);

        Apply(Change.Blocked);
        reader.ReleaseAll();
        list.WaitForAssertion(() => Assert.Contains("No matching runs", list.Markup), Patience);
        Assert.Equal("true", list.FindAll(".filter")[2].GetAttribute("aria-pressed"));
        await Until(() => Task.FromResult(context.JSInterop.Invocations["verdictTrail.recover"].Count > 0));
    }

    // Decisions 18h: returning to the row last opened happened once, when the list opened.
    [Fact]
    public async Task ALateRefusalKeepsThePageOfTheList()
    {
        for (var copy = 1; copy <= 13; copy++) Write($"{Folder}/evidence-copy-{copy}.json", File.ReadAllText(ReadyFile) + new string('\n', copy));
        await LeaveWhileSaving();
        var session = context.Services.GetRequiredService<ReviewSession>();
        session.LastOpened = ready;
        var list = List();
        var other = session.Query.Page == 1 ? 2 : 1;
        list.FindAll(".pages button")[other - 1].Click();
        list.WaitForAssertion(() => Assert.Contains($"Page {other} of 2", list.Markup), Patience);
        // Title and saving status of the page that was left, the row that it returns to and the first row of the other page.
        await Until(() => Task.FromResult(Focused == 4));

        Apply(Change.Blocked);
        reader.ReleaseAll();
        list.WaitForAssertion(() => Assert.DoesNotContain("Human approval pending", list.Markup), Patience);
        await Settle();
        Assert.Contains($"Page {other} of 2", list.Markup);
        Assert.Equal(4, Focused);
    }

    // Decisions 18h: the database refused the row, so the list is still right.
    [Fact]
    public async Task ALateFailureToWriteReadsNothingAgainOnTheList()
    {
        await LeaveWhileSaving();
        var list = List();
        var loads = reader.Loads;
        File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseAll();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        await list.InvokeAsync(() => { });
        Assert.Equal(loads, reader.Loads);
        Assert.Contains("Human approval pending", Row(list, ready));
        Assert.DoesNotContain("not saved", list.Markup);
    }

    // Decisions 18h and 18k: this check read the files before the edit and ends after the save that found it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnOlderCheckThatEndsLaterDoesNotBringTheApprovalBack(bool onTheList)
    {
        await ApproveBefore();
        await LeaveWhileSaving();
        IRenderedComponent<IComponent> screen = onTheList ? List() : Open(ready);
        var (loads, read) = (reader.Loads, reader.Read);
        var older = reader.HoldAfter(0);
        screen.Find(".refresh").Click();
        await Until(() => Task.FromResult(reader.Read == read + 1));

        Apply(Change.Blocked);
        reader.ReleaseAll();
        screen.WaitForAssertion(() => Assert.Contains("no longer applies", screen.Markup, StringComparison.OrdinalIgnoreCase), Patience);
        await Until(() => Task.FromResult(reader.Given == loads + 1 && reader.Loads == loads + 2));
        older.SetResult();
        await Settle();
        Assert.Contains("no longer applies", screen.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Blocked", onTheList ? screen.Find($"a.run[href='/runs/{ready}']").TextContent : screen.Find(".summary .badge").TextContent);
    }

    // Decisions 18h: leaving the list, or a Refresh after the result, wins over the check that the result started.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheCheckOfALateRefusalGivesWayToWhatThePersonDoesNext(bool refresh)
    {
        await ApproveBefore();
        await LeaveWhileSaving();
        var list = List();
        var (loads, read) = (reader.Loads, reader.Read);
        Apply(Change.Blocked);
        var late = reader.HoldAfter(1);
        reader.ReleaseAll();
        await Until(() => Task.FromResult(reader.Read == read + 2));
        Assert.Equal(loads + 1, reader.Loads);
        File.Delete(Code);
        reader.Drain();

        if (refresh)
        {
            list.Find(".refresh").Click();
            list.WaitForAssertion(() => Assert.Contains("Human · Approved", Row(list, ready)), Patience);
            late.SetResult();
            await Settle();
            Assert.Contains("Human · Approved", Row(list, ready));
            return;
        }

        list.FindComponent<RunBrowser>().Render(p => p.Add(v => v.RunKey, ready));
        list.WaitForElement(".meta", Patience);
        late.SetResult();
        await Settle();
        Assert.Contains("Ready for review", list.Find(".summary .badge").TextContent);
        Assert.Contains("The earlier decision was not saved.", list.Find("#earlier-decision").TextContent);
    }

    // Decisions 18i
    [Theory]
    [InlineData(Change.Deleted, true)]
    [InlineData(Change.Deleted, false)]
    [InlineData(Change.Rewritten, true)]
    [InlineData(Change.Rewritten, false)]
    public async Task EvidenceThatDisappearsDuringASaveIsNoLongerVouchedFor(Change change, bool returned)
    {
        await ApproveBefore();
        IRenderedComponent<RunPage> page;
        if (returned)
        {
            page = await ReturnWhileSaving(HumanOutcome.Approved, "Second approval");
            reader.Hold();
        }
        else
        {
            page = Open(ready);
            reader.Hold();
            Decide(page, "approve", "Second approval");
        }

        Apply(change);
        reader.ReleaseOne();
        // The check that follows still waits.
        page.WaitForAssertion(() => Assert.Contains("Run not found", page.Find("h1").TextContent), Patience);
        AssertGone();
        reader.ReleaseAll();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        await Until(() => Task.FromResult(context.JSInterop.Invocations["verdictTrail.recover"].Count > 0));
        AssertGone();
        Assert.Equal([(HumanOutcome.Approved, "Earlier approval")], Rows(ready));

        // It was told, so Refresh drops it and it does not come back.
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.Contains("Run not found", page.Markup), Patience);
        Assert.DoesNotContain("not saved", page.Markup);
        await context.DisposeComponentsAsync();
        reader.Drain();
        if (change == Change.Deleted) return;

        var other = new VerdictTrail.Workspace.Repository(root).Read($"{Folder}/evidence.json").Sha256;
        page = Open(other);
        Assert.Contains("same-id", page.Find(".meta").TextContent);
        Assert.Equal("", Notice(page));
        Assert.Empty(page.FindAll(".decision"));
        Assert.Equal("", Draft(page) ?? "");
        Assert.Contains("Human approval pending", page.Markup);

        void AssertGone()
        {
            Assert.True(PanelHidden(page));
            Assert.DoesNotContain("Ready for review", page.Find(".summary, h1").TextContent);
            Assert.Empty(page.FindAll(".summary"));
            Assert.Contains("The decision that you sent for it was not saved.", page.Find("[role=alert]").TextContent);
            Assert.DoesNotContain(root, page.Markup);
        }
    }

    // Decisions 18i: a decision that nobody was told about, and then the file goes away.
    [Fact]
    public async Task AnUntoldDecisionIsToldEvenIfItsEvidenceIsGone()
    {
        await LeaveUntold(edited: true);
        Apply(Change.Rewritten);
        var other = new VerdictTrail.Workspace.Repository(root).Read($"{Folder}/evidence.json").Sha256;
        Assert.Equal("", Notice(Open(other)));
        await context.DisposeComponentsAsync();
        var page = context.Render<RunPage>(p => p.Add(v => v.Key, ready));
        page.WaitForAssertion(() => Assert.Contains("The decision that you sent for it was not saved.", page.Markup), Patience);
    }

    // Decisions 18j: nobody saw the panel, so nobody was told.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task TheNoticeWaitsForAPanelOnScreen(bool edited, bool failed)
    {
        await LeaveUntold(edited);
        IRenderedComponent<RunPage> page;
        if (failed)
        {
            reader.FailAfter = 0;
            page = context.Render<RunPage>(p => p.Add(v => v.Key, ready));
            // Several failed retries change nothing.
            for (var attempt = 0; attempt < 3; attempt++)
            {
                page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
                Assert.True(PanelHidden(page));
                page.Find(".refresh").Click();
            }

            page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
            reader.FailAfter = null;
        }
        else
        {
            reader.Hold();
            page = context.Render<RunPage>(p => p.Add(v => v.Key, ready));
            Assert.Contains("Checking runs", page.Markup);
            // Refresh before the panel was ever on screen.
            page.Find(".refresh").Click();
            page.WaitForAssertion(() => Assert.True(PanelHidden(page)), Patience);
        }

        await context.DisposeComponentsAsync();
        reader.ReleaseAll();
        await Settle();
        reader.Drain();
        await context.DisposeComponentsAsync();
        List();
        await context.DisposeComponentsAsync();

        page = Open(ready);
        Assert.Contains("The earlier decision was not saved.", Notice(page));
        Assert.Contains(edited ? Reasons.Stale : "artifacts/decisions.db", Notice(page));
        Assert.Equal("Sent and left", Draft(page));
        // Moving inside the run keeps it. Once it has been on screen, leaving ends it.
        page.FindComponent<RunBrowser>().Render(p => p.Add(v => v.SelectedCriterion, "AC-01"));
        Assert.NotEqual("", Notice(page));
        await context.DisposeComponentsAsync();
        Assert.Equal("", Notice(Open(ready)));
    }

    // Decisions 18j: the save ends while the panel is not on screen.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task ASaveThatEndsDuringACheckIsToldAfterIt(bool edited, bool refresh)
    {
        await LeaveWhileSaving();
        IRenderedComponent<RunPage> page;
        if (refresh) page = Open(ready);
        else page = null!;
        reader.Hold();
        if (refresh) page.Find(".refresh").Click();
        else page = context.Render<RunPage>(p => p.Add(v => v.Key, ready));
        page.WaitForAssertion(() => Assert.True(PanelHidden(page)), Patience);

        if (edited) File.WriteAllText(Code, "edited");
        else File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseOne();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        await page.InvokeAsync(() => { });
        Assert.True(PanelHidden(page));

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.False(PanelHidden(page)), Patience);
        Assert.Contains("The earlier decision was not saved.", Notice(page));
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.False(PanelHidden(page)), Patience);
        Assert.Equal("", Notice(page));
    }

    // Decisions 18j: the check had failed and the save ended after it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASaveThatEndsAfterAFailedCheckIsToldOnRetryOrOnTheNextVisit(bool retry)
    {
        await LeaveWhileSaving();
        reader.FailAfter = 0;
        var page = context.Render<RunPage>(p => p.Add(v => v.Key, ready));
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseAll();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        await page.InvokeAsync(() => { });
        Assert.True(PanelHidden(page));
        reader.FailAfter = null;
        if (retry)
        {
            page.Find(".refresh").Click();
            page.WaitForElement(".meta", Patience);
        }
        else
        {
            await context.DisposeComponentsAsync();
            page = Open(ready);
        }

        // It shows without the form too, because the history is still damaged.
        Assert.Contains("The earlier decision was not saved.", Notice(page));
        Assert.Empty(page.FindAll("textarea"));
    }

    // Decisions 18j: the check that follows the result hides the panel almost at once.
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task ANoticeThatAFailedCheckHidAtOnceIsToldAgain(bool returned, bool retry)
    {
        IRenderedComponent<RunPage> page;
        if (returned)
        {
            page = await ReturnWhileSaving(HumanOutcome.Approved, "My reason");
        }
        else
        {
            page = Open(ready);
            reader.Hold();
            Decide(page, "approve", "My reason");
            page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        }

        Apply(Change.Blocked);
        reader.FailAfter = 0;
        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        Assert.True(PanelHidden(page));
        reader.FailAfter = null;
        if (retry)
        {
            page.Find(".refresh").Click();
            page.WaitForElement(".meta", Patience);
        }
        else
        {
            await context.DisposeComponentsAsync();
            page = Open(ready);
        }

        Assert.Contains("The earlier decision was not saved.", Notice(page));
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.False(PanelHidden(page)), Patience);
        Assert.Equal("", Notice(page));
    }

    // Decisions 18j: Refresh dropped what was on screen. The older check has no say in the failure that the person sees.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACheckThatRefreshReplacedDoesNotBringTheNoticeBack(bool returned)
    {
        var (page, late) = await RefuseAndHoldTheCheck(returned);
        reader.FailAfter = 0;
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        reader.FailAfter = null;
        late.SetResult();
        await Settle();

        page.Find(".refresh").Click();
        page.WaitForElement(".meta", Patience);
        Assert.Equal("", Notice(page));
    }

    // Decisions 18j: submitting again removed the notice, so the failed check of the older one does not put it back.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFailedCheckDoesNotBringBackTheNoticeOfAnOlderSubmission(bool returned)
    {
        var (page, late) = await RefuseAndHoldTheCheck(returned);
        reader.Hold();
        Decide(page, "reject", "My next reason");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        late.SetException(new ToolException("private", failure: ToolFailure.GitUnavailable));
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);

        reader.ReleaseAll();
        await Until(() => Task.FromResult(Rows(ready).Any()));
        page.WaitForElement(".decision", Patience);
        page.Find(".refresh").Click();
        page.WaitForElement(".meta", Patience);
        Assert.Equal("", Notice(page));
    }

    /// <summary>The refusal is on screen, and the check that follows it has read the files and not ended.</summary>
    private async Task<(IRenderedComponent<RunPage>, TaskCompletionSource)> RefuseAndHoldTheCheck(bool returned)
    {
        IRenderedComponent<RunPage> page;
        if (returned)
        {
            page = await ReturnWhileSaving(HumanOutcome.Approved, "My reason");
        }
        else
        {
            page = Open(ready);
            reader.Hold();
            Decide(page, "approve", "My reason");
            page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        }

        var read = reader.Read;
        Apply(Change.Blocked);
        var late = reader.HoldAfter(1);
        reader.ReleaseAll();
        await Until(() => Task.FromResult(reader.Read == read + 2));
        page.WaitForAssertion(() => Assert.Contains("not saved", returned ? Notice(page)
            : page.Find("#decision-problem").TextContent.Replace("Nothing was saved", "not saved")), Patience);
        reader.Drain();
        return (page, late);
    }

    // Decisions 18j
    [Fact]
    public async Task EachRunKeepsItsOwnNotice()
    {
        await LeaveUntold(edited: true);
        File.WriteAllText(Database, new string('x', 5000));
        Assert.IsType<SubmitState.Failed>(await Review.SubmitAsync(blocked, new(HumanOutcome.Rejected, "For the other run")));
        File.Delete(Database);

        var page = Open(blocked);
        Assert.Contains("artifacts/decisions.db", Notice(page));
        page.Render(p => p.Add(v => v.Key, ready));
        page.WaitForElement(".meta", Patience);
        Assert.Contains(Reasons.Stale, Notice(page));
        Assert.DoesNotContain("artifacts/decisions.db", Notice(page));
        page.Render(p => p.Add(v => v.Key, blocked));
        page.WaitForElement(".meta", Patience);
        Assert.Equal("", Notice(page));
    }

    // Decisions 18j: the save of one run ends while another one is on screen.
    [Fact]
    public async Task ALateResultLeavesTheOtherRunOnScreenAlone()
    {
        await LeaveWhileSaving();
        var page = Open(blocked);
        var loads = reader.Loads;
        File.WriteAllText(Code, "edited");
        reader.ReleaseAll();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        await Settle();
        Assert.Equal("", Notice(page));
        Assert.Equal(loads, reader.Loads);

        page.Render(p => p.Add(v => v.Key, ready));
        page.WaitForElement(".meta", Patience);
        Assert.Contains("The earlier decision was not saved.", Notice(page));
    }

    // Decisions 18j: the person decided here and left before the panel could show the problem.
    [Fact]
    public async Task AProblemOfThisVisitThatWasNeverOnScreenIsToldLater()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        page.Find(".refresh").Click();
        File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseOne();
        await Until(() => Task.FromResult(!Review.IsSaving(ready)));
        await page.InvokeAsync(() => { });
        Assert.True(PanelHidden(page));
        await context.DisposeComponentsAsync();
        reader.ReleaseAll();
        await Settle();
        reader.Drain();
        Assert.Contains("The earlier decision was not saved.", Notice(Open(ready)));
    }

    // Decisions 5, 6 and 18k: between the result and the check that it starts.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApprovingStopsAsSoonAsTheEvidenceIsKnownToBeBlocked(bool returned)
    {
        await ApproveBefore();
        IRenderedComponent<RunPage> page;
        if (returned)
        {
            page = await ReturnWhileSaving(HumanOutcome.Approved, "Second approval");
            reader.Hold();
        }
        else
        {
            page = Open(ready);
            reader.Hold();
            Decide(page, "approve", "Second approval");
            page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        }

        page.Find("textarea").Input("My next reason");
        var loads = reader.Loads;
        Apply(Change.Blocked);
        reader.ReleaseOne();
        await Until(() => Task.FromResult(reader.Loads == loads + 1));
        page.WaitForAssertion(() => Assert.False(Saving(page)), Patience);
        AssertBlocked();

        // Enter and Space on a button raise its click.
        page.Find("button.approve").Click();
        Assert.False(Review.IsSaving(ready));
        Assert.Equal(loads + 1, reader.Loads);
        AssertBlocked();

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains(Reasons.Stale, page.Find(".causes").TextContent), Patience);
        await Until(() => Task.FromResult(reader.Read == reader.Loads));
        await page.InvokeAsync(() => { });
        AssertBlocked();
        Assert.Equal([(HumanOutcome.Approved, "Earlier approval")], Rows(ready));

        // Blocked evidence can still be rejected.
        page.Find("button.reject").Click();
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll(".decision").Count), Patience);
        Assert.Equal((HumanOutcome.Rejected, "My next reason"), Rows(ready).First());

        void AssertBlocked()
        {
            Assert.Contains("Blocked", page.Find(".summary .badge").TextContent);
            Assert.DoesNotContain("Ready for review", page.Find("section[aria-labelledby=human-decision]").TextContent);
            Assert.Contains("No longer applies", page.Find(".decision").TextContent);
            Assert.Equal("true", page.Find("button.approve").GetAttribute("aria-disabled"));
            Assert.Equal("My next reason", Draft(page));
        }
    }

    // Decisions 18l, Run review, URL and focus: the form had the focus and is gone. The script finds it another place.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AFormThatGoesAwayDuringACheckRecoversTheFocus(bool damaged)
    {
        await ApproveBefore();
        var page = await ReturnWhileSaving(HumanOutcome.Approved, "Second approval");
        page.Find("textarea").Input("My next reason");
        var saved = File.ReadAllBytes(Database);
        Apply(Change.Blocked);
        if (damaged) File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains(Reasons.Stale, page.Find(".causes").TextContent), Patience);
        await Until(() => Task.FromResult(reader.Read == reader.Loads));
        await page.InvokeAsync(() => { });
        Assert.Contains("The earlier decision was not saved.", Notice(page));
        if (!damaged)
        {
            // Nothing was removed, so nothing moves.
            Assert.Empty(context.JSInterop.Invocations["verdictTrail.recover"]);
            return;
        }

        Assert.Empty(page.FindAll("textarea"));
        await Until(() => Task.FromResult(context.JSInterop.Invocations["verdictTrail.recover"].Count > 0));
        await Settle();
        var recovered = context.JSInterop.Invocations["verdictTrail.recover"].Count;
        page.FindComponent<RunBrowser>().Render(p => p.Add(v => v.SelectedCriterion, "AC-01"));
        Assert.Equal(recovered, context.JSInterop.Invocations["verdictTrail.recover"].Count);

        // The history comes back with the text.
        File.WriteAllBytes(Database, saved);
        page.Find(".refresh").Click();
        page.WaitForElement("textarea", Patience);
        Assert.Equal("My next reason", Draft(page));
    }

    // Decisions 18l: the title of "Run not found" or of a failed check had the focus, and the run replaces it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ARunThatComesBackDuringACheckRecoversTheFocus(bool gone)
    {
        var page = await ReturnWhileSaving(HumanOutcome.Approved, "My reason");
        reader.Hold();
        var evidence = File.ReadAllBytes(ReadyFile);
        if (gone)
        {
            File.Delete(ReadyFile);
        }
        else
        {
            Apply(Change.Blocked);
            reader.FailAfter = 0;
            page.Find(".refresh").Click();
            page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
            reader.FailAfter = null;
        }

        var loads = reader.Loads;
        reader.ReleaseOne();
        await Until(() => Task.FromResult(reader.Loads == loads + 1));
        if (gone) page.WaitForAssertion(() => Assert.Contains("Run not found", page.Markup), Patience);
        await page.InvokeAsync(() => { });
        var recovered = context.JSInterop.Invocations["verdictTrail.recover"].Count;

        File.WriteAllBytes(ReadyFile, evidence);
        reader.ReleaseAll();
        page.WaitForElement(".meta", Patience);
        await Until(() => Task.FromResult(context.JSInterop.Invocations["verdictTrail.recover"].Count == recovered + 1));
    }

    // Decisions 18l: "Decision saved." had the focus, and the check that follows the save replaces it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ASavedStatusThatGoesAwayRecoversTheFocus(bool afterAFailedRefresh)
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        if (afterAFailedRefresh)
        {
            reader.FailAfter = 0;
            page.Find(".refresh").Click();
            page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
            reader.FailAfter = null;
        }

        var loads = reader.Loads;
        reader.ReleaseOne();
        await Until(() => Task.FromResult(reader.Loads == loads + 1));
        await page.InvokeAsync(() => { });
        if (afterAFailedRefresh) Assert.Contains("Decision saved.", page.Markup);
        Assert.Empty(context.JSInterop.Invocations["verdictTrail.recover"]);

        if (!afterAFailedRefresh) File.Delete(ReadyFile);
        reader.ReleaseAll();
        if (afterAFailedRefresh) page.WaitForElement(".decision", Patience);
        else page.WaitForAssertion(() => Assert.Contains("Run not found", page.Markup), Patience);
        await Until(() => Task.FromResult(context.JSInterop.Invocations["verdictTrail.recover"].Count == 1));
        Assert.Equal([(HumanOutcome.Approved, "My reason")], Rows(ready));
    }

    // Decisions 18f: the panel focuses "Decision saved.", so the page does not send the focus to the title first.
    [Fact]
    public async Task ASaveWhoseCheckFailsMovesTheFocusOnce()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        var (loads, focused) = (reader.Loads, Focused);
        reader.ReleaseOne();
        await Until(() => Task.FromResult(reader.Loads == loads + 1));
        Directory.Move(Path.Combine(root, ".git"), Path.Combine(root, "no-git"));
        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("The history was not loaded", page.Markup), Patience);
        await Until(() => Task.FromResult(Focused == focused + 1));
        await Settle();
        Assert.Equal(focused + 1, Focused);
        Assert.Empty(context.JSInterop.Invocations["verdictTrail.recover"]);
    }

    // Decisions 18l: "Run not found" told it, and the person can have moved on since then.
    [Fact]
    public async Task AProblemToldWithoutThePanelDoesNotTakeTheFocusLater()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        var evidence = File.ReadAllBytes(ReadyFile);
        File.Delete(ReadyFile);
        var loads = reader.Loads;
        reader.ReleaseOne();
        await Until(() => Task.FromResult(reader.Loads == loads + 1));
        page.WaitForAssertion(() => Assert.Contains("Run not found", page.Markup), Patience);
        await page.InvokeAsync(() => { });
        var (focused, recovered) = (Focused, context.JSInterop.Invocations["verdictTrail.recover"].Count);

        File.WriteAllBytes(ReadyFile, evidence);
        reader.ReleaseAll();
        page.WaitForElement("#decision-problem", Patience);
        await Until(() => Task.FromResult(context.JSInterop.Invocations["verdictTrail.recover"].Count == recovered + 1));
        await Settle();
        Assert.Equal(focused, Focused);
    }

    private int Recovered => context.JSInterop.Invocations["verdictTrail.recover"].Count;

    private ElementReference LastFocused => Assert.IsType<ElementReference>(
        context.JSInterop.Invocations[BrowserCalls.MoveFocus].Last().Arguments[0]);

    /// <summary>Submits another approval, and a Refresh fails while it is saved. The save has not ended.</summary>
    private async Task<IRenderedComponent<RunPage>> ApproveBehindAFailedRefresh()
    {
        await ApproveBefore();
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "Late approval");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        reader.FailAfter = 0;
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        reader.FailAfter = null;
        return page;
    }

    /// <summary>The save ends, and the check that follows it waits.</summary>
    private async Task EndTheSave(IRenderedComponent<RunPage> page)
    {
        var loads = reader.Loads;
        reader.ReleaseOne();
        await Until(() => Task.FromResult(reader.Loads == loads + 1));
        await page.InvokeAsync(() => { });
    }

    /// <summary>Opens the ready run on a connection that a test can slow down, and submits an approval that has not ended.</summary>
    /// <param name="slow">The browser does not confirm "Saving" either.</param>
    private async Task<SlowBrowser> ApproveOnASlowConnection(bool slow = false)
    {
        var browser = new SlowBrowser(context.Services);
        await browser.ShowAsync<RunBrowser>(new() { [nameof(RunBrowser.RunKey)] = ready });
        reader.Hold();
        if (slow) await browser.SlowDownAsync();
        await browser.RaiseAsync((DecisionPanel panel) => panel.OnDecide.InvokeAsync(new(HumanOutcome.Approved, "Late approval")));
        Assert.IsType<SubmitState.Saving>(await browser.ReadAsync((DecisionPanel panel) => panel.Submit));
        return browser;
    }

    // Decisions 18l, Keyboard 4: the history is on the server before the browser confirms "Decision saved.", whose request for
    // the focus still waits. The page must not take the focus to the title on the way to the row.
    [Fact]
    public async Task ASaveWithADelayedRenderDoesNotFocusTheTitleBeforeItsRow()
    {
        await ApproveBefore();
        await using var browser = await ApproveOnASlowConnection();
        await browser.RaiseAsync((DecisionPanel panel) => panel.OnDraft.InvokeAsync("My next reason"));
        reader.FailAfter = 0;
        await browser.RaiseAsync((RunWorkspace header) => header.OnRefresh.InvokeAsync());
        await Until(() => browser.ReadAsync((RunWorkspace header) => header.Failed));
        reader.FailAfter = null;

        var (focused, recovered) = (Focused, Recovered);
        await browser.SlowDownAsync();
        reader.ReleaseOne();
        await Until(() => browser.ReadAsync((DecisionPanel panel) => panel is { Submit: SubmitState.Saved, State: ViewState<DecisionHistory>.Failed }));
        reader.ReleaseAll();
        await Until(() => browser.ReadAsync((DecisionPanel panel) => panel.State is ViewState<DecisionHistory>.Ready { Value.Decisions.Count: 2 }));
        await Settle();
        Assert.Equal((focused, recovered), (Focused, Recovered));

        await browser.ConfirmAsync();
        await Settle();
        var (submit, draft) = await browser.ReadAsync((DecisionPanel panel) => (panel.Submit, panel.Draft));
        var saved = Assert.IsType<SubmitState.Saved>(submit).Decision;
        Assert.Equal((focused + 1, recovered), (Focused, Recovered));
        Assert.Equal(saved.Id, (await browser.ElementAsync(LastFocused)).Key);
        Assert.Equal("My next reason", draft);
        Assert.Equal([(HumanOutcome.Approved, "Late approval"), (HumanOutcome.Approved, "Earlier approval")], Rows(ready));
    }

    // The same for a problem whose form goes away before the browser confirms it.
    [Fact]
    public async Task AProblemWithADelayedRenderMovesTheFocusOnce()
    {
        await using var browser = await ApproveOnASlowConnection();
        var (focused, recovered, loads) = (Focused, Recovered, reader.Loads);
        await browser.SlowDownAsync();
        Apply(Change.Blocked);
        reader.ReleaseOne();
        await Until(() => browser.ReadAsync((DecisionPanel panel) => panel.Submit is SubmitState.NoLongerReady && reader.Loads == loads + 1));
        File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseAll();
        await Until(() => browser.ReadAsync((DecisionPanel panel) => panel.State is ViewState<DecisionHistory>.Failed));
        await Settle();
        Assert.Equal((focused, recovered), (Focused, Recovered));

        await browser.ConfirmAsync();
        await Settle();
        Assert.Equal((focused + 1, recovered), (Focused, Recovered));
        Assert.Equal("decision-problem", (await browser.ElementAsync(LastFocused)).Id);
    }

    // Keyboard 4, Run review, URL and focus: Refresh or Retry keeps the focus, also when the browser confirms "Saving" after it.
    [Theory]
    [InlineData(Next.EverythingWorks)]
    [InlineData(Next.CheckFails)]
    [InlineData(Next.EvidenceIsGone)]
    public async Task ASavingStatusThatRefreshHidDoesNotTakeTheFocusLater(Next next)
    {
        await using var browser = await ApproveOnASlowConnection(slow: true);
        var (focused, evidence) = (Focused, File.ReadAllBytes(ReadyFile));
        reader.Pass();
        if (next != Next.EverythingWorks)
        {
            if (next == Next.CheckFails) reader.FailAfter = 0;
            else File.Delete(ReadyFile);
            await RefreshAsync();
            Assert.True(await browser.ReadAsync((DecisionPanel panel) => panel.Hidden));
            reader.FailAfter = null;
            File.WriteAllBytes(ReadyFile, evidence);
        }

        await RefreshAsync();
        Assert.True(await browser.ReadAsync((DecisionPanel panel) => panel is { Hidden: false, Submit: SubmitState.Saving }));
        await browser.ConfirmAsync();
        Assert.Equal(focused, Focused);

        // The result has its own request.
        reader.ReleaseOne();
        await Until(() => Task.FromResult(Focused > focused));
        await Settle();
        Assert.Equal(focused + 1, Focused);
        var result = await browser.ReadAsync((DecisionPanel panel) => panel.Submit);
        Assert.Equal(Assert.IsType<SubmitState.Saved>(result).Decision.Id, (await browser.ElementAsync(LastFocused)).Key);

        async Task RefreshAsync()
        {
            var given = reader.Given;
            await browser.RaiseAsync((RunWorkspace header) => header.OnRefresh.InvokeAsync());
            await Until(() => browser.ReadAsync((RunDetailView view) =>
                reader.Given == given + 1 && view.State is not ViewState<RunDetail?>.Loading));
        }
    }

    // Decisions 18l: "Decision saved." already took the focus once, so the panel will not move it when the run replaces the title.
    [Fact]
    public async Task AConsumedSavedStatusDoesNotPreventTitleRecovery()
    {
        var page = await ApproveBehindAFailedRefresh();
        var focused = Focused;
        await EndTheSave(page);
        await Until(() => Task.FromResult(Focused == focused + 1));
        LastFocused.ShouldBeElementReferenceTo(page.Find("[role=status][tabindex]"));
        var recovered = Recovered;

        var saved = File.ReadAllBytes(Database);
        File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseAll();
        page.WaitForElement(".meta", Patience);
        await Until(() => Task.FromResult(Recovered > recovered));
        await Settle();
        Assert.Equal((focused + 1, recovered + 1), (Focused, Recovered));
        AssertSavedWithoutHistory(page, "artifacts/decisions.db");
        File.WriteAllBytes(Database, saved);
        Assert.Equal([(HumanOutcome.Approved, "Late approval"), (HumanOutcome.Approved, "Earlier approval")], Rows(ready));
    }

    /// <summary>
    /// The text of each element that can take the focus, by reference. bUnit forgets the reference of an element that a later
    /// render keeps, so this notes it when it appears.
    /// </summary>
    private static Dictionary<string, string> Referenced(IRenderedComponent<RunPage> page)
    {
        Dictionary<string, string> elements = [];
        page.OnMarkupUpdated += (_, _) =>
        {
            foreach (var element in page.FindAll("[tabindex]"))
                if (element.GetAttribute("blazor:elementReference") is { Length: > 0 } id) elements[id] = element.TextContent;
        };
        return elements;
    }

    public enum Next { EverythingWorks, CheckFails, HistoryFails, EvidenceIsGone }

    // Decisions 18f, 18l and Keyboard 4: "Run not found" came from a Refresh and never said that the decision was saved. Its
    // evidence is back when the save ends, so the panel still has to take the focus, once.
    [Theory]
    [InlineData(Next.EverythingWorks)]
    [InlineData(Next.CheckFails)]
    [InlineData(Next.HistoryFails)]
    public async Task ASaveWhileAManualRefreshReportsGoneStillTakesTheFocus(Next next)
    {
        await ApproveBefore();
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "Late approval");
        page.WaitForAssertion(() => Assert.True(Saving(page)), Patience);
        var evidence = File.ReadAllBytes(ReadyFile);
        File.Delete(ReadyFile);
        reader.Pass();
        page.Find(".refresh").Click();
        page.WaitForAssertion(() => Assert.Contains("Run not found", page.Markup), Patience);
        Assert.DoesNotContain("was not saved", page.Markup);
        File.WriteAllBytes(ReadyFile, evidence);
        reader.Hold();
        await EndTheSave(page);
        var (focused, recovered, elements) = (Focused, Recovered, Referenced(page));
        Assert.Equal(2, Rows(ready).Count());

        var saved = File.ReadAllBytes(Database);
        if (next == Next.CheckFails) Directory.Move(Path.Combine(root, ".git"), Path.Combine(root, "no-git"));
        if (next == Next.HistoryFails) File.WriteAllText(Database, new string('x', 5000));
        reader.ReleaseAll();
        await Until(() => Task.FromResult(Focused + Recovered > focused + recovered));
        await Settle();
        Assert.Equal((focused + 1, recovered), (Focused, Recovered));
        Assert.Contains(next == Next.EverythingWorks ? "Late approval" : "Decision saved.", elements[LastFocused.Id]);
        if (next != Next.EverythingWorks)
            AssertSavedWithoutHistory(page, next == Next.CheckFails ? "The history was not loaded" : "artifacts/decisions.db");

        File.WriteAllBytes(Database, saved);
        Assert.Equal([(HumanOutcome.Approved, "Late approval"), (HumanOutcome.Approved, "Earlier approval")], Rows(ready));
    }

    private static void AssertSavedWithoutHistory(IRenderedComponent<RunPage> page, string problem)
    {
        Assert.False(PanelHidden(page));
        Assert.Contains("Decision saved.", page.Find("[role=status][tabindex]").TextContent);
        Assert.Contains(problem, page.Find("section[aria-labelledby=human-decision] [role=alert]").TextContent);
        Assert.DoesNotContain("not saved", page.Markup);
        Assert.DoesNotContain("Nothing was saved", page.Markup);
    }

    private sealed class PlainScreen : RunScreen
    {
        protected override string? Destination => null;

        public async Task<bool> CheckAsync()
        {
            var failed = false;
            await InvokeAsync(async () => failed = await ReloadAsync());
            return failed;
        }
    }

    // Decisions 18j: a replaced check that reported its failure would put a notice back after it was told. The page only tells
    // it again at its next render, so a Refresh in between would show it twice.
    [Fact]
    public async Task OnlyTheCheckOnScreenReportsItsFailure()
    {
        var screen = context.Render<PlainScreen>().Instance;
        await Settle();
        var failure = new ToolException("private", failure: ToolFailure.GitUnavailable);

        var read = reader.Read;
        var late = reader.HoldAfter(0);
        var replaced = screen.CheckAsync();
        await Until(() => Task.FromResult(reader.Read == read + 1));
        Assert.False(await screen.CheckAsync());
        late.SetException(failure);
        Assert.False(await replaced);

        late = reader.HoldAfter(0);
        var current = screen.CheckAsync();
        late.SetException(failure);
        Assert.True(await current);
    }

    // States to cover: the problem does not depend on the form.
    [Fact]
    public void AProblemOfThisVisitIsVisibleWithoutTheHistory()
    {
        var page = Open(ready);
        Apply(Change.Blocked);
        File.WriteAllText(Database, new string('x', 5000));
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() => Assert.Empty(page.FindAll("textarea")), Patience);
        var problem = page.Find("#decision-problem");
        Assert.Contains("Nothing was saved.", problem.TextContent);
        Assert.Contains("artifacts/decisions.db", page.Find("section[aria-labelledby=human-decision]").TextContent);
        Assert.Equal("", Notice(page));
        page.WaitForAssertion(() => Assert.Contains(context.JSInterop.Invocations, call => call.Arguments.Count > 0 &&
            call.Arguments[0] is ElementReference target && target.Id == page.Find("#decision-problem").GetAttribute("blazor:elementReference")), Patience);
    }
}
