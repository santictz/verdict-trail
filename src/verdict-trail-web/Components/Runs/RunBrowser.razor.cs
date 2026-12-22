using Microsoft.AspNetCore.Components;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Components.Runs;

public partial class RunBrowser
{
    [Inject] private HumanReview Review { get; set; } = default!;
    [Inject] private ReviewSession Session { get; set; } = default!;

    [Parameter] public string? RunKey { get; set; }
    [Parameter] public string? SelectedCriterion { get; set; }

    private ViewState<DecisionHistory> history = new ViewState<DecisionHistory>.Loading();
    private SubmitState submit = new SubmitState.Idle();
    private string? decidingOn;

    protected override string? Destination => RunKey;

    private IReadOnlyList<RunSummary> runs = [];
    private RunLabel? label;

    private ViewState<RunListPage> ListState => Show(snapshot => RunListing.Show(runs, snapshot.Unreadable, Session.Query));
    private ViewState<RunDetail?> DetailState => Show(snapshot =>
        snapshot.Runs.FirstOrDefault(run => run.Summary.Key == RunKey));

    private IReadOnlyList<RunCause> Causes =>
        DetailState is ViewState<RunDetail?>.Ready { Value: { } run } ? RunCauses.For(run.Summary.Current) : [];

    // The panel stays mounted while hidden, so a reload never loses the text typed.
    private bool ShowDecisions => DetailState is ViewState<RunDetail?>.Ready { Value: not null } || SavedButNotChecked;

    private bool SavedButNotChecked => submit is SubmitState.Saved && DetailState is ViewState<RunDetail?>.Failed;

    private ViewState<DecisionHistory> HistoryState => SavedButNotChecked
        ? new ViewState<DecisionHistory>.Failed("The history was not loaded because the run could not be checked.")
        : history;

    protected override void OnParametersSet()
    {
        if (RunKey == decidingOn) return;
        decidingOn = RunKey;
        history = new ViewState<DecisionHistory>.Loading();
        submit = new SubmitState.Idle();
    }

    protected override void OnLoaded(RunSnapshot result)
    {
        runs = [.. result.Runs.Select(run => run.Summary)];
        if (RunKey is null)
        {
            // A new snapshot can have fewer pages.
            Session.Query = Session.Query with { Page = RunListing.Show(runs, [], Session.Query).Page };
            return;
        }

        label = RunLabels.For(runs).GetValueOrDefault(RunKey);
        if (result.Runs.FirstOrDefault(run => run.Summary.Key == RunKey) is { } run) history = Review.Load(run.Summary);
    }

    private void Search(RunQuery next) => Session.Query = RunListing.Correct(Session.Query, next);

    private Task RefreshAsync()
    {
        if (submit is not SubmitState.Saving) submit = new SubmitState.Idle();
        return LoadAsync();
    }

    private async Task DecideAsync(DecisionRequest request)
    {
        if (RunKey is not { } key || submit is SubmitState.Saving) return;
        submit = new SubmitState.Saving();
        StateHasChanged();
        var result = await Review.SubmitAsync(key, request);

        // The row belongs to the run where the person decided, even if another one is open now.
        if (key != RunKey) return;
        submit = result;
        if (result is not (SubmitState.Saved or SubmitState.NoLongerReady)) return;
        StateHasChanged();
        await ReloadAsync();
    }
}
