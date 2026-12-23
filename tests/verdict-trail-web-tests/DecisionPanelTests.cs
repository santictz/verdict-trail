using Bunit;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

// Decisions 15: every row of the states table and the event.
public class DecisionPanelTests : BunitContext
{
    public DecisionPanelTests() => JSInterop.SetupVoid(BrowserCalls.MoveFocus, _ => true).SetVoidResult();

    private readonly List<DecisionRequest> _requests = [];

    private IRenderedComponent<DecisionPanel> Show(DecisionHistory history, SubmitState? submit = null) =>
        Render<DecisionPanel>(p => p.Add(v => v.State, new ViewState<DecisionHistory>.Ready(history))
            .Add(v => v.Submit, submit ?? new SubmitState.Idle())
            .Add(v => v.OnDecide, request => _requests.Add(request)));

    [Fact]
    public void ReadyRunCanBeApprovedOrRejectedWithTheTypedReason()
    {
        var view = Show(DecisionExamples.Ready);
        Assert.Contains("Human approval pending", view.Markup);
        view.Find("textarea").Input("Covers the boundary.");
        view.Find("button.approve").Click();
        view.Find("button.reject").Click();
        Assert.Equal([new(HumanOutcome.Approved, "Covers the boundary."), new(HumanOutcome.Rejected, "Covers the boundary.")],
            _requests);
        Assert.Equal(view.Find("textarea").Id, view.Find("label").GetAttribute("for"));
    }

    // The summary above the panel lists the codes, so the panel only counts them.
    [Theory]
    [InlineData(false, "criterion-unverified:AC-01")]
    [InlineData(true, "evidence-not-bound-to-code")]
    public void BlockedRunCanOnlyBeRejected(bool imported, string reason)
    {
        var view = Show(imported ? DecisionExamples.Imported : DecisionExamples.MissingLink);
        var approve = view.Find("button.approve");
        Assert.Equal("true", approve.GetAttribute("aria-disabled"));
        Assert.False(approve.HasAttribute("disabled"));
        Assert.Equal("approval-blocked blocking-reasons", approve.GetAttribute("aria-describedby"));
        Assert.Contains("1 reason, listed above", view.Find("#approval-blocked").TextContent);
        Assert.DoesNotContain(reason, view.Markup);
        approve.Click();
        Assert.Empty(_requests);
        view.Find("button.reject").Click();
        Assert.Equal(HumanOutcome.Rejected, Assert.Single(_requests).Outcome);
    }

    [Fact]
    public void SavingDisablesBothButtonsAndRaisesNothing()
    {
        var view = Show(DecisionExamples.Ready, new SubmitState.Saving());
        Assert.Contains("Checking the evidence", view.Find("[role=status]").TextContent);
        Assert.All(view.FindAll("button"), button => Assert.True(button.HasAttribute("disabled")));
        foreach (var name in (string[])["approve", "reject"])
        {
            try { view.Find($"button.{name}").Click(); }
            catch (Exception error) when (error is InvalidOperationException or MissingEventHandlerException) { }
        }

        Assert.Empty(_requests);
    }

    [Fact]
    public void ApprovalShowsOutcomeReasonAndTime()
    {
        var entry = Show(DecisionExamples.Approved).Find(".decision").TextContent;
        Assert.Contains("Approved", entry);
        Assert.Contains("The boundary case is covered.", entry);
        Assert.Contains("2026-12-19 10:00 UTC", entry);
    }

    // Decisions 14
    [Fact]
    public void RejectionShowsItsReasonAsPlainText()
    {
        var view = Show(DecisionExamples.Rejected);
        Assert.Contains("Rejected", view.Find(".decision").TextContent);
        Assert.Contains("The assertion ignores <b>time zones</b>.", view.Find(".decision").TextContent);
        Assert.Empty(view.FindAll(".decision b"));
    }

    // Decisions 6
    [Fact]
    public void AnApprovalThatNoLongerAppliesSaysWhy()
    {
        var entry = Show(DecisionExamples.NoLongerApplies).Find(".decision").TextContent;
        Assert.Contains("Approved", entry);
        Assert.Contains("No longer applies", entry);
        Assert.Contains("evidence-stale", entry);
    }

    // Decisions 7
    [Fact]
    public void SupersededApprovalStaysBelowTheNewerDecision()
    {
        var entries = Show(DecisionExamples.Superseded).FindAll(".decision");
        Assert.Equal(2, entries.Count);
        Assert.Contains("Rejected", entries[0].TextContent);
        Assert.Contains("Replaced by a newer decision", entries[1].TextContent);
    }

    public static TheoryData<SubmitState, string> Problems => new()
    {
        { new SubmitState.ReasonRejected("Write a reason."), "Write a reason." },
        { new SubmitState.NoLongerReady(["evidence-stale"]), "evidence-stale" },
        { new SubmitState.Failed("The database cannot be written."), "The database cannot be written." },
    };

    [Theory]
    [MemberData(nameof(Problems), DisableDiscoveryEnumeration = true)]
    public void AProblemKeepsTheTypedReasonAndASaveClearsIt(SubmitState problem, string expected)
    {
        var view = Show(DecisionExamples.Ready);
        view.Find("textarea").Input("My reason");
        view.Find("button.approve").Click();
        view.Render(p => p.Add(v => v.Submit, problem));
        Assert.Contains(expected, view.Find("[role=alert]").TextContent);
        if (problem is not SubmitState.ReasonRejected)
            Assert.Contains("Nothing was saved", view.Find("[role=alert]").TextContent);
        Assert.Equal("My reason", view.Find("textarea").GetAttribute("value"));

        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saved(DecisionExamples.Approval)));
        Assert.Contains("Decision saved", view.Find("[role=status]").TextContent);
        Assert.Equal("", view.Find("textarea").GetAttribute("value"));
    }

    [Fact]
    public void ASaveKeepsWhatWasTypedAfterSubmitting()
    {
        var view = Show(DecisionExamples.Ready);
        view.Find("textarea").Input("Submitted");
        view.Find("button.approve").Click();
        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saving()));
        view.Find("textarea").Input("Next draft");
        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saved(DecisionExamples.Approval)));
        Assert.Equal("Next draft", view.Find("textarea").GetAttribute("value"));
    }

    [Fact]
    public void RenderingTheSameSavedDecisionAgainKeepsTheNextDraft()
    {
        var view = Show(DecisionExamples.Ready);
        view.Find("textarea").Input("Submitted");
        view.Find("button.approve").Click();
        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saved(DecisionExamples.Approval)));
        Assert.Equal("", view.Find("textarea").GetAttribute("value"));

        // Also right after submitting the next one, while the page still holds the previous result.
        view.Find("textarea").Input("Next draft");
        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saved(DecisionExamples.Approval)));
        Assert.Equal("Next draft", view.Find("textarea").GetAttribute("value"));
        view.Find("button.reject").Click();
        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saved(DecisionExamples.Approval)));
        Assert.Equal("Next draft", view.Find("textarea").GetAttribute("value"));

        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saved(DecisionExamples.Rejection)));
        Assert.Equal("", view.Find("textarea").GetAttribute("value"));
    }

    // Decisions 15, Keyboard 4: a reload can race the save and include a newer row.
    [Fact]
    public void FocusWaitsForTheSavedIdAndMovesOnlyOnce()
    {
        var view = Show(DecisionExamples.Rejected);
        var status = Assert.Single(view.FindAll("[role=status]"));
        JSInterop.VerifyNotInvoke(BrowserCalls.MoveFocus);
        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saving()));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(status);

        var saved = new SubmitState.Saved(DecisionExamples.Approval);
        view.Render(p => p.Add(v => v.Submit, saved));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);
        view.Render(p => p.Add(v => v.State, new ViewState<DecisionHistory>.Loading()));
        view.Render(p => p.Add(v => v.State, new ViewState<DecisionHistory>.Ready(DecisionExamples.Superseded)));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2);
        JSInterop.Invocations.Last().Arguments[0].ShouldBeElementReferenceTo(view.FindAll(".decision")[1]);
        view.Find("textarea").Input("Next draft");
        view.Render(p => p.Add(v => v.Submit, saved));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2);
        Assert.Equal("Next draft", view.Find("textarea").GetAttribute("value"));
        Assert.False(view.Find("h3").HasAttribute("tabindex"));
    }

    // Keyboard 4
    [Fact]
    public void RetryingWithoutAnIntermediateSavingRenderRefocusesTheSameProblem()
    {
        var view = Show(DecisionExamples.Ready);
        for (var attempt = 1; attempt <= 2; attempt++)
        {
            view.Find("button.approve").Click();
            var problem = new SubmitState.ReasonRejected("Write a reason.");
            view.Render(p => p.Add(v => v.Submit, problem));
            JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, attempt);
            if (attempt == 1)
                JSInterop.Invocations.First().Arguments[0].ShouldBeElementReferenceTo(view.Find("[role=alert]"));
            else
                Assert.Equal(JSInterop.Invocations.First().Arguments[0], JSInterop.Invocations.Last().Arguments[0]);
            view.Render(p => p.Add(v => v.Submit, problem));
            JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, attempt);
        }
    }

    // Keyboard 4
    [Theory]
    [MemberData(nameof(Problems), DisableDiscoveryEnumeration = true)]
    public void EachProblemTakesFocusOnce(SubmitState problem, string expected)
    {
        var view = Show(DecisionExamples.Ready);
        view.Render(p => p.Add(v => v.Submit, problem));
        var alert = view.Find("[role=alert]");
        Assert.Contains(expected, alert.TextContent);
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(alert);
        view.Render(p => p.Add(v => v.Submit, problem));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);
        if (problem is SubmitState.ReasonRejected)
        {
            Assert.Equal("true", view.Find("textarea").GetAttribute("aria-invalid"));
            Assert.Contains(alert.Id, view.Find("textarea").GetAttribute("aria-describedby")!.Split());
        }
    }

    [Fact]
    public void RebuildingListsForTheSameResultDoesNotRefocusIt()
    {
        var view = Show(DecisionExamples.Ready);
        for (var i = 0; i < 2; i++)
            view.Render(p => p.Add(v => v.Submit, new SubmitState.NoLongerReady(["evidence-stale"])));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);

        for (var i = 0; i < 2; i++)
        {
            var saved = DecisionExamples.Approval with { BlockedBy = new List<string>() };
            view.Render(p => p.Add(v => v.State, new ViewState<DecisionHistory>.Ready(DecisionExamples.Approved))
                .Add(v => v.Submit, new SubmitState.Saved(saved)));
        }
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 2);
    }

    // Decisions 10 and 15
    [Fact]
    public void FailedHistoryRefreshKeepsTheSaveConfirmation()
    {
        var view = Show(DecisionExamples.Ready);
        view.Render(p => p.Add(v => v.Submit, new SubmitState.Saved(DecisionExamples.Approval))
            .Add(v => v.State, new ViewState<DecisionHistory>.Failed("History unavailable.")));
        Assert.Contains("History unavailable.", view.Find("[role=alert]").TextContent);
        Assert.Contains("Decision saved.", view.Find("[role=status]").TextContent);
        Assert.Empty(view.FindAll("button"));
    }

    // Decisions, Rules: a human decision never fills the independent review.
    [Fact]
    public void EveryStateSaysThatThereIsNoIndependentReview()
    {
        var states = new ViewState<DecisionHistory>[] { new ViewState<DecisionHistory>.Loading(), new ViewState<DecisionHistory>.Failed("Damaged."),
            new ViewState<DecisionHistory>.Ready(DecisionExamples.Ready), new ViewState<DecisionHistory>.Ready(DecisionExamples.Approved),
            new ViewState<DecisionHistory>.Ready(DecisionExamples.MissingLink) };
        Assert.All(states, state => Assert.Equal("Independent review: none recorded",
            Assert.Single(Render<DecisionPanel>(p => p.Add(v => v.State, state)).FindAll(".independent")).TextContent));
    }

    // Decisions 10
    [Fact]
    public void UnavailableHistoryHasNoButtons()
    {
        var view = Render<DecisionPanel>(p => p.Add(v => v.State, new ViewState<DecisionHistory>.Loading()));
        Assert.Contains("Loading decisions", view.Markup);
        view.Render(p => p.Add(v => v.State, new ViewState<DecisionHistory>.Failed("The decision history is damaged.")));
        Assert.Contains("The decision history is damaged.", view.Find("[role=alert]").TextContent);
        Assert.Empty(view.FindAll("button"));
    }
}
