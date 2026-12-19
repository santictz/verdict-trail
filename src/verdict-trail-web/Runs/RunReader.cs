using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Runs;

public sealed record RunSnapshot(IReadOnlyList<RunDetail> Runs, IReadOnlyList<UnreadableRun> Unreadable);

public sealed class RunReader(Repository repository)
{
    public Task<RunSnapshot> LoadAsync() =>
        throw new NotImplementedException(repository.Root);
    public static string Excerpt(string text, string root) => text;
}
