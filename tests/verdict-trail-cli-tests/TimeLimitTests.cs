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

    // The same criteria. The work ends by itself, so that a limit that is not kept shows as a result and not as a wait.
    [Fact]
    public async Task WorkThatTakesTooLongIsLeftBehind()
    {
        var never = new ManualResetEventSlim();

        await Assert.ThrowsAsync<TimeoutException>(() =>
            TimeLimit.RunAsync(() => never.Wait(TimeSpan.FromSeconds(3)), TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public async Task WorkThatEndsInTimeGivesItsResult() =>
        Assert.Equal(7, await TimeLimit.RunAsync(() => 7, TimeSpan.FromMinutes(1)));
}
