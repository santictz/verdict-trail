using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Decisions;

public sealed class HumanReview(RunReader reader, DecisionStore store)
{
    public const int MaxReasonLength = 1000;

    public ViewState<DecisionHistory> Load(RunSummary run) => new ViewState<DecisionHistory>.Loading();

    public Task<SubmitState> SubmitAsync(string evidenceKey, DecisionRequest request) =>
        Task.FromResult<SubmitState>(reader is null || store is null ? new SubmitState.Saving() : new SubmitState.Idle());
}
