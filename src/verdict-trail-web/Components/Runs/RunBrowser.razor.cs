using Microsoft.AspNetCore.Components;
using VerdictTrail.Core;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Components.Runs;

public partial class RunBrowser
{
    [Inject] private RunReader Reader { get; set; } = default!;
    [Parameter] public string? RunKey { get; set; }
    [Parameter] public string? SelectedCriterion { get; set; }

    private ViewState<RunList> ListState { get; set; } = new ViewState<RunList>.Loading();
    private ViewState<RunDetail?> DetailState { get; set; } = new ViewState<RunDetail?>.Loading();
    private int generation;
    private string? loadedKey;

    protected override Task OnParametersSetAsync() =>
        generation == 0 || RunKey != loadedKey ? LoadAsync() : Task.CompletedTask;

    private async Task LoadAsync()
    {
        var request = ++generation;
        loadedKey = RunKey;
        ListState = new ViewState<RunList>.Loading();
        DetailState = new ViewState<RunDetail?>.Loading();
        try
        {
            var snapshot = await Reader.LoadAsync();
            if (request != generation) return;
            ListState = new ViewState<RunList>.Ready(new(
                [.. snapshot.Runs.Select(run => run.Summary)], snapshot.Unreadable));
            DetailState = new ViewState<RunDetail?>.Ready(
                snapshot.Runs.FirstOrDefault(run => run.Summary.Key == RunKey));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            InvalidInputException or ToolException)
        {
            if (request != generation) return;
            const string message = "Cannot check the repository. Check Git and repository access, then retry.";
            ListState = new ViewState<RunList>.Failed(message);
            DetailState = new ViewState<RunDetail?>.Failed(message);
        }
    }
}
