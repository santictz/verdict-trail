namespace VerdictTrail.Cli;

/// <summary>For work that can wait forever and cannot be cancelled, such as opening a pipe that nobody writes to.</summary>
internal static class TimeLimit
{
    /// <summary>Runs it on another thread. When the time ends, the work is left behind. Without time, it does not start.</summary>
    /// <exception cref="TimeoutException">It did not finish in time.</exception>
    public static Task<T> RunAsync<T>(Func<T> work, TimeSpan limit) =>
        limit == TimeSpan.Zero ? Task.FromException<T>(new TimeoutException()) : Task.Run(work).WaitAsync(limit);
}
