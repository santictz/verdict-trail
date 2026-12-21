using Microsoft.AspNetCore.Components;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Components.Runs;

public partial class RunBrowser
{
    [Parameter] public string? RunKey { get; set; }
    [Parameter] public string? SelectedCriterion { get; set; }

    protected override string? Destination => RunKey;

    private ViewState<RunList> ListState => Show(snapshot => new RunList(Runs, snapshot.Unreadable));
    private ViewState<RunDetail?> DetailState => Show(snapshot =>
        snapshot.Runs.FirstOrDefault(run => run.Summary.Key == RunKey));
}
