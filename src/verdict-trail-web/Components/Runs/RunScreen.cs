using Microsoft.AspNetCore.Components;
using VerdictTrail.Core;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Components.Runs;

/// <summary>Loads one snapshot for each destination and again on request. A late response is discarded.</summary>
public abstract class RunScreen : ComponentBase, IDisposable
{
    [Inject] private RunReader Reader { get; set; } = default!;

    private ViewState<RunSnapshot> snapshot = new ViewState<RunSnapshot>.Loading();
    private int generation;
    private string? loaded;

    /// <summary>The evidence keys in the URL. Changing them loads again. Changing anything else does not.</summary>
    protected abstract string? Destination { get; }

    /// <summary>The header offers Retry instead of Refresh.</summary>
    protected bool LoadFailed => snapshot is ViewState<RunSnapshot>.Failed;

    /// <summary>What a view shows of the snapshot. Every part of the screen comes from the same one.</summary>
    protected ViewState<T> Show<T>(Func<RunSnapshot, T> select) => snapshot switch
    {
        ViewState<RunSnapshot>.Ready ready => new ViewState<T>.Ready(select(ready.Value)),
        ViewState<RunSnapshot>.Failed failure => new ViewState<T>.Failed(failure.Message),
        _ => new ViewState<T>.Loading(),
    };

    /// <summary>The titles of the runs on screen, by evidence key.</summary>
    protected IReadOnlyDictionary<string, RunLabel> Labels { get; private set; } = new Dictionary<string, RunLabel>();

    /// <summary>A load that ends after the person left the screen is a late one.</summary>
    public virtual void Dispose()
    {
        generation++;
        GC.SuppressFinalize(this);
    }

    protected override Task OnParametersSetAsync() =>
        generation == 0 || Destination != loaded ? LoadAsync() : Task.CompletedTask;

    /// <summary>Called once for each snapshot, before it is shown.</summary>
    protected virtual void OnLoaded(RunSnapshot result) { }

    protected Task LoadAsync()
    {
        snapshot = new ViewState<RunSnapshot>.Loading();
        return ReloadAsync();
    }

    /// <summary>Loads again with the current snapshot still on screen. A failure replaces it.</summary>
    protected async Task ReloadAsync()
    {
        var request = ++generation;
        loaded = Destination;
        try
        {
            var result = await Reader.LoadAsync();
            if (request != generation) return;
            Labels = RunLabels.For([.. result.Runs.Select(run => run.Summary)]);
            OnLoaded(result);
            snapshot = new ViewState<RunSnapshot>.Ready(result);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            InvalidInputException or ToolException)
        {
            if (request == generation) snapshot = new ViewState<RunSnapshot>.Failed(LoadFailure.Describe(error));
        }
    }
}
