namespace VerdictTrail.Cli.Tests;

public sealed class TimeLimitTests
{
    // Corrections 9 and Reviews 7 and 9. Otherwise, work that is fast enough ends before anybody looks at the clock.
    [Fact]
    public async Task WorkWithoutTimeDoesNotStart()
    {
        using var started = new ManualResetEventSlim();

        await Assert.ThrowsAsync<TimeoutException>(() => TimeLimit.RunAsync(() =>
        {
            started.Set();
            return true;
        }, TimeSpan.Zero));

        Assert.False(started.Wait(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken));
    }
}
