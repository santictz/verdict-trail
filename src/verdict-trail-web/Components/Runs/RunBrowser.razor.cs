using Microsoft.AspNetCore.Components;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Components.Runs;

public partial class RunBrowser
{
    [Inject] private HumanReview Review { get; set; } = default!;

    [Parameter] public string? RunKey { get; set; }
    [Parameter] public string? SelectedCriterion { get; set; }

    private ViewState<DecisionHistory> history = new ViewState<DecisionHistory>.Loading();
    private SubmitState submit = new SubmitState.Idle();
    private string? decidingOn;

    protected override string? Destination => RunKey;

    private ViewState<RunList> ListState => Show(snapshot => new RunList(Runs, snapshot.Unreadable));
    private ViewState<RunDetail?> DetailState => Show(snapshot =>
        snapshot.Runs.FirstOrDefault(run => run.Summary.Key == RunKey));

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
        if (result.Runs.FirstOrDefault(run => run.Summary.Key == RunKey) is { } run) history = Review.Load(run.Summary);
    }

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
