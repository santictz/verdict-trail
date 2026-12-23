using System.Collections.Concurrent;
using System.Globalization;
using VerdictTrail.Core;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Decisions;

/// <summary>What people decided about one evidence file, and the rules to add a decision.</summary>
public sealed class HumanReview(RunReader reader, DecisionStore store)
{
    public const int MaxReasonLength = 1000;

    // It lasts as long as the visit, so leaving the screen does not forget a submission that is still running.
    private readonly ConcurrentDictionary<string, DecisionRequest> running = [];

    // Results that added no row, until a screen has told them.
    private readonly ConcurrentDictionary<string, Waiting> unsaved = [];

    // Results are records, so two submissions with the same problem are equal. This one compares by identity.
    private sealed class Waiting(SubmitState result)
    {
        public SubmitState Result => result;
    }

    /// <summary>A submission that started has ended: its evidence key, the request and the result.</summary>
    public event Action<string, DecisionRequest, SubmitState>? Ended;

    /// <summary>Until it ends, nobody can submit another decision for this evidence.</summary>
    public bool IsSaving(string evidenceKey) => running.ContainsKey(evidenceKey);

    /// <summary>Why the last submission for this evidence added no row, until <see cref="Told"/>.</summary>
    public SubmitState? Untold(string evidenceKey) => unsaved.GetValueOrDefault(evidenceKey)?.Result;

    /// <summary>This result has been on screen. A newer one still waits.</summary>
    public void Told(string evidenceKey, SubmitState result)
    {
        if (unsaved.TryGetValue(evidenceKey, out var waiting) && ReferenceEquals(waiting.Result, result))
            unsaved.TryRemove(new(evidenceKey, waiting));
    }

    /// <summary>It was on screen for a moment only, so it waits again. A newer result keeps its place.</summary>
    public void TellAgain(string evidenceKey, SubmitState result) => unsaved.TryAdd(evidenceKey, new(result));

    /// <param name="run">From the snapshot on screen, so both show the same current decision.</param>
    public ViewState<DecisionHistory> Load(RunSummary run)
    {
        try
        {
            var current = run.Current;
            return new ViewState<DecisionHistory>.Ready(new(
                [.. store.Read(run.Key).Select((saved, index) => Judge(saved, isLatest: index == 0, current))],
                CanApprove(current), current.Reasons));
        }
        catch (DecisionStoreException error)
        {
            return new ViewState<DecisionHistory>.Failed(error.Message);
        }
    }

    /// <summary>The newest decision of each run that has one, by evidence key.</summary>
    /// <param name="runs">From the snapshot on screen, as in <see cref="Load"/>.</param>
    public ViewState<IReadOnlyDictionary<string, HumanDecision>> Latest(IReadOnlyList<RunSummary> runs)
    {
        try
        {
            var saved = store.ReadLatest();
            return new ViewState<IReadOnlyDictionary<string, HumanDecision>>.Ready(runs.Where(run => saved.ContainsKey(run.Key))
                .ToDictionary(run => run.Key, run => Judge(saved[run.Key], isLatest: true, run.Current)));
        }
        catch (DecisionStoreException error)
        {
            return new ViewState<IReadOnlyDictionary<string, HumanDecision>>.Failed(error.Message);
        }
    }

    /// <summary>
    /// Checks everything again, whatever the screen showed. Only <c>Saved</c> adds a row.
    /// One at a time for each evidence file: otherwise the first decision could be written after a later one and replace it.
    /// </summary>
    public async Task<SubmitState> SubmitAsync(string evidenceKey, DecisionRequest request)
    {
        var reason = request.Reason.Trim();
        if (reason.Length == 0) return new SubmitState.ReasonRejected("Write a reason.");
        if (reason.Length > MaxReasonLength)
            return new SubmitState.ReasonRejected(string.Create(CultureInfo.InvariantCulture,
                $"Use at most {MaxReasonLength:N0} characters. This reason has {reason.Length:N0}."));

        if (!running.TryAdd(evidenceKey, request))
            return new SubmitState.Failed("Another decision for this run is still being saved.");

        SubmitState result;
        try
        {
            result = await CheckAndSaveAsync(evidenceKey, request.Outcome, reason);
            if (result is not SubmitState.Saved) unsaved[evidenceKey] = new(result);
        }
        finally
        {
            running.TryRemove(evidenceKey, out _);
        }

        Ended?.Invoke(evidenceKey, request, result);
        return result;
    }

    private async Task<SubmitState> CheckAndSaveAsync(string evidenceKey, HumanOutcome outcome, string reason)
    {
        try
        {
            var run = (await reader.LoadAsync()).Runs.FirstOrDefault(item => item.Summary.Key == evidenceKey)?.Summary;
            if (run is null) return new SubmitState.EvidenceGone();
            if (outcome != HumanOutcome.Rejected && !CanApprove(run.Current))
                return new SubmitState.NoLongerReady(run.Current.Reasons);

            return new SubmitState.Saved(Judge(store.Add(run.Key, run.RunId, outcome, reason), isLatest: true, run.Current));
        }
        catch (DecisionStoreException error)
        {
            return new SubmitState.Failed(error.Message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or
            InvalidInputException or ToolException)
        {
            return new SubmitState.Failed(LoadFailure.Describe(error));
        }
    }

    private static bool CanApprove(Decision current) => current.Status == DecisionStatus.ReadyForReview;

    private static HumanDecision Judge(SavedDecision saved, bool isLatest, Decision current)
    {
        var standing = !isLatest ? DecisionStanding.Superseded
            : saved.Outcome == HumanOutcome.Approved && !CanApprove(current) ? DecisionStanding.NoLongerApplies
            : DecisionStanding.Applies;
        return new(saved.Id, saved.DecidedAtUtc, saved.Outcome, saved.Reason, standing,
            standing == DecisionStanding.NoLongerApplies ? current.Reasons : []);
    }
}
