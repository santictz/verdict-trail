using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Components.Runs;

public partial class RunBrowser
{
    [Inject] private HumanReview Review { get; set; } = default!;
    [Inject] private ReviewSession Session { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;
    [Inject] private IJSRuntime Script { get; set; } = default!;

    [Parameter] public string? RunKey { get; set; }
    [Parameter] public string? SelectedCriterion { get; set; }

    private ViewState<DecisionHistory> history = new ViewState<DecisionHistory>.Loading();
    private SubmitState submit = new SubmitState.Idle();
    private DecisionRequest? submitted;
    private string? decidingOn;

    // Counts the times a run was opened here. A result that belongs to an earlier one is not shown.
    private int visit;

    private ListFocus? focus;
    private RunAnchor? anchor;
    private (string?, string?, RunAnchor?) place;
    private bool returning = true;
    private bool arriving;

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

    protected override void OnInitialized() => Review.Saved += OnSaved;

    public void Dispose()
    {
        Review.Saved -= OnSaved;
        visit++;
    }

    protected override void OnParametersSet()
    {
        anchor = new Uri(Navigation.Uri).Fragment switch
        {
            "#human-decision" => RunAnchor.HumanDecision,
            "#criteria" => RunAnchor.Criteria,
            _ => null,
        };
        if (place != (RunKey, SelectedCriterion, anchor)) arriving = anchor is not null;
        place = (RunKey, SelectedCriterion, anchor);

        if (RunKey == decidingOn) return;
        decidingOn = RunKey;
        visit++;
        submitted = null;
        history = new ViewState<DecisionHistory>.Loading();
        submit = new SubmitState.Idle();
    }

    protected override void OnLoaded(RunSnapshot result)
    {
        runs = [.. result.Runs.Select(run => run.Summary)];
        if (RunKey is null)
        {
            if (returning && Session.LastOpened is { } key)
            {
                var page = RunListing.PageOf(runs, Session.Query, key);
                if (page is not null) Session.Query = Session.Query with { Page = page.Value };
                focus = new(page is null ? null : key);
            }

            returning = false;

            // A new snapshot can have fewer pages.
            Session.Query = Session.Query with { Page = RunListing.Show(runs, [], Session.Query).Page };
            return;
        }

        label = RunLabels.For(runs).GetValueOrDefault(RunKey);
        if (result.Runs.FirstOrDefault(run => run.Summary.Key == RunKey) is { } run) history = Review.Load(run.Summary);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!arriving || DetailState is ViewState<RunDetail?>.Loading) return;
        arriving = false;
        if (DetailState is ViewState<RunDetail?>.Ready { Value: not null }) await Script.InvokeVoidAsync("verdictTrail.arrive");
    }

    private void Search(RunQuery next)
    {
        var page = Session.Query.Page;
        Session.Query = RunListing.Correct(Session.Query, next);

        // Previous and Next ask for a page and nothing else. Their button can be disabled there.
        if (next.Page != page && Session.Query == next && ListState is ViewState<RunListPage>.Ready { Value.Rows: [var first, ..] })
            focus = new(first.Run.Key);
    }

    private Task RefreshAsync()
    {
        returning = false;
        if (submit is not SubmitState.Saving) submit = new SubmitState.Idle();
        return LoadAsync();
    }

    private async Task DecideAsync(DecisionRequest request)
    {
        if (RunKey is not { } key || submit is SubmitState.Saving) return;
        var here = visit;
        submit = new SubmitState.Saving();
        submitted = request;
        StateHasChanged();
        var result = await Review.SubmitAsync(key, request);

        // The row belongs to the visit where the person decided, even if another one is open now.
        if (here != visit) return;
        submit = result;
        if (result is not (SubmitState.Saved or SubmitState.NoLongerReady)) return;
        StateHasChanged();
        await ReloadAsync();
    }

    // An earlier visit to this run saved a row after it was left. This visit keeps its text, result and focus.
    private void OnSaved(string key, DecisionRequest request)
    {
        if (key != RunKey || ReferenceEquals(request, submitted)) return;
        _ = InvokeAsync(async () =>
        {
            await ReloadAsync();
            StateHasChanged();
        });
    }
}
