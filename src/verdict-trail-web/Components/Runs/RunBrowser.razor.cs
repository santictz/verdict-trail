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
    private ViewState<IReadOnlyDictionary<string, HumanDecision>> latest = new ViewState<IReadOnlyDictionary<string, HumanDecision>>.Loading();
    private SubmitState submit = new SubmitState.Idle();
    private DecisionRequest? submitted;

    // What an earlier visit submitted and was not saved. It is not the result of this one.
    private SubmitState? earlier;
    private string? decidingOn;

    // Counts the times a run was opened here. A result that belongs to an earlier one is not shown.
    private int visit;

    private ListFocus? focus;
    private RunAnchor? anchor;
    private (string?, string?, RunAnchor?) place;
    private bool returning = true;
    private bool arriving;
    private bool recovering;

    // Refresh or Retry has the focus until the person goes somewhere else.
    private bool refreshed;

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

    // A decision that an earlier visit to this run submitted keeps the buttons disabled until it ends.
    private SubmitState Submission => submit is not SubmitState.Saving && RunKey is { } key && Review.IsSaving(key)
        ? new SubmitState.Saving() : submit;

    private ViewState<DecisionHistory> HistoryState => SavedButNotChecked
        ? new ViewState<DecisionHistory>.Failed("The history was not loaded because the run could not be checked.")
        : history;

    protected override void OnInitialized() => Review.Ended += OnEnded;

    public override void Dispose()
    {
        base.Dispose();
        Review.Ended -= OnEnded;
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
        if (place != (RunKey, SelectedCriterion, anchor))
        {
            // Back from a section to an address that differs only in an unknown criterion. The view sees no change.
            var (key, criterion, section) = place;
            var left = section is not null && key == RunKey && Known(criterion) == Known(SelectedCriterion);
            arriving = anchor is not null || left;
            refreshed = false;
        }
        place = (RunKey, SelectedCriterion, anchor);

        if (RunKey == decidingOn) return;
        decidingOn = RunKey;
        visit++;
        submitted = null;
        history = new ViewState<DecisionHistory>.Loading();
        submit = new SubmitState.Idle();
        earlier = RunKey is null ? null : Review.TakeUnsaved(RunKey);
    }

    protected override void OnLoaded(RunSnapshot result)
    {
        runs = [.. result.Runs.Select(run => run.Summary)];
        if (RunKey is null)
        {
            latest = Review.Latest(runs);
            if (returning && Session.LastOpened is { } key)
            {
                var page = RunListing.PageOf(runs, Session.Query, key);
                if (page is not null) Session.Query = Session.Query with { Page = page.Value };
                focus = new(page is null ? null : key);
            }

            // A new snapshot can have fewer pages.
            Session.Query = Session.Query with { Page = RunListing.Show(runs, [], Session.Query).Page };
            return;
        }

        label = Labels.GetValueOrDefault(RunKey);
        if (result.Runs.FirstOrDefault(run => run.Summary.Key == RunKey) is { } run) history = Review.Load(run.Summary);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (recovering)
        {
            recovering = false;
            await Script.InvokeVoidAsync("verdictTrail.recover");
        }

        if (!arriving || DetailState is ViewState<RunDetail?>.Loading) return;
        arriving = false;
        if (DetailState is ViewState<RunDetail?>.Ready { Value: not null }) await Script.InvokeVoidAsync("verdictTrail.arrive");
    }

    private string? Known(string? criterion) => DetailState is ViewState<RunDetail?>.Ready { Value: { } run } &&
        run.Criteria.Any(item => item.Id == criterion) ? criterion : null;

    // Nobody asked for this load, so the focus can be on something that its result removes.
    private async Task ReloadInPlaceAsync()
    {
        var here = visit;
        await ReloadAsync();
        recovering = here == visit && DetailState is not (ViewState<RunDetail?>.Loading or ViewState<RunDetail?>.Ready { Value: not null });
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
        returning = arriving = false;
        refreshed = true;
        if (submit is not SubmitState.Saving) submit = new SubmitState.Idle();
        // A failed check hid the panel, so nobody has seen it yet.
        if (ShowDecisions) earlier = null;
        return LoadAsync();
    }

    private async Task DecideAsync(DecisionRequest request)
    {
        if (RunKey is not { } key || Review.IsSaving(key)) return;
        var here = visit;
        submit = new SubmitState.Saving();
        submitted = request;
        earlier = null;
        StateHasChanged();
        var result = await Review.SubmitAsync(key, request);

        if (result is SubmitState.Saved) Session.DropSaved(key, request.Reason);

        // The row belongs to the visit where the person decided, even if another one is open now.
        if (here != visit) return;
        submit = result;
        Review.TakeUnsaved(key);
        if (!ChangesTheRun(result)) return;
        StateHasChanged();
        await ReloadInPlaceAsync();
    }

    // There is a new row, or the server found the evidence blocked: what is on screen is out of date.
    private static bool ChangesTheRun(SubmitState result) => result is SubmitState.Saved or SubmitState.NoLongerReady;

    // The list shows the new row. A submission from an earlier visit to this run can also end here: this visit keeps its text and
    // focus, and can decide again.
    private void OnEnded(string key, DecisionRequest request, SubmitState result)
    {
        if (RunKey is null)
        {
            if (result is not SubmitState.Saved) return;
            _ = InvokeAsync(() =>
            {
                if (RunKey is not null || runs.Count == 0) return;
                latest = Review.Latest(runs);
                StateHasChanged();
            });
            return;
        }

        if (key != RunKey || ReferenceEquals(request, submitted)) return;
        var here = visit;
        _ = InvokeAsync(async () =>
        {
            if (here != visit) return;
            earlier = Review.TakeUnsaved(key);
            StateHasChanged();
            if (!ChangesTheRun(result)) return;
            await ReloadInPlaceAsync();
            StateHasChanged();
        });
    }
}
