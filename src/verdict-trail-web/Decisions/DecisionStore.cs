using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Decisions;

/// <summary>One saved row. Whether it still applies is not part of it.</summary>
public sealed record SavedDecision(long Id, DateTimeOffset DecidedAtUtc, HumanOutcome Outcome, string Reason);

/// <summary>The message is safe to show: it never carries an absolute path, SQL or another exception's text.</summary>
public sealed class DecisionStoreException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class DecisionStore(Repository repository, TimeProvider clock)
{
    public IReadOnlyList<SavedDecision> Read(string evidenceKey) => [];

    public SavedDecision Add(string evidenceKey, string runId, HumanOutcome outcome, string reason) =>
        new(0, clock.GetUtcNow(), outcome, repository.Root);
}
