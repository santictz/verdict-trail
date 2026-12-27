using System.Diagnostics;
using System.Text;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public class ChildProcessTests
{
    private static readonly TimeSpan Enough = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task ReportsTheExitCode()
    {
        var result = await ChildProcess.RunAsync("git", ["not-a-command"], Path.GetTempPath(), Enough);

        Assert.Equal(1, result.ExitCode);
        Assert.False(result.TimedOut);
        Assert.NotEmpty(result.Error);
    }

    [Fact]
    public async Task StopsAProcessThatRunsOutOfTime()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix sleep command.");

        var result = await ChildProcess.RunAsync("sleep", ["30"], Path.GetTempPath(), TimeSpan.FromMilliseconds(200));

        Assert.True(result.TimedOut);
    }

    [Fact]
    public async Task DoesNotWaitForWhatTheProcessLeftRunning()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix sleep command.");
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var result = await ChildProcess.RunAsync(
            "sh", ["-c", "echo started; sleep 30 &"], Path.GetTempPath(), TimeSpan.FromSeconds(1));

        Assert.True(result.TimedOut);
        Assert.Equal("started\n", Encoding.UTF8.GetString(result.Output));
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), $"It took {clock.Elapsed}.");
    }

    [Fact]
    public async Task SetsAndRemovesVariablesInTheChildOnly()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses the Unix env command.");
        Assert.NotNull(Environment.GetEnvironmentVariable("PATH"));

        var result = await ChildProcess.RunAsync(
            "/usr/bin/env", [], Path.GetTempPath(), Enough,
            new Dictionary<string, string?> { ["PATH"] = null, ["VERDICT_TRAIL_TEST"] = "on" });

        var lines = Encoding.UTF8.GetString(result.Output).Split('\n');
        Assert.Contains("VERDICT_TRAIL_TEST=on", lines);
        Assert.DoesNotContain(lines, line => line.StartsWith("PATH=", StringComparison.Ordinal));
        Assert.Null(Environment.GetEnvironmentVariable("VERDICT_TRAIL_TEST"));
    }

    // NuGet tool 22: the program that starts the tool can keep its input open, as the CLI does with the dashboard.
    [Fact]
    public async Task AProgramThatReadsItsInputDoesNotWait()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A shell script stands in for Git.");
        using var repository = new TemporaryRepository();
        repository.Write(".git/info/exclude", "");
        repository.Write("samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj", "suite");
        Directory.CreateDirectory(Path.Combine(repository.Root, ".git/stand-in"));
        TestFiles.WriteProgram(Path.Combine(repository.Root, ".git/stand-in/git"), """
            #!/bin/sh
            cat > /dev/null
            PATH=${PATH#*:} exec git "$@"
            """);
        var start = new ProcessStartInfo("dotnet",
        [
            Path.Combine(AppContext.BaseDirectory, "verdict-trail.dll"), "verify",
            "--criteria", "specs/reservations/criteria.json", "--links", "specs/reservations/links.json",
        ])
        {
            WorkingDirectory = repository.Root, RedirectStandardInput = true, RedirectStandardError = true, RedirectStandardOutput = true,
        };
        start.Environment["PATH"] = $"{Path.Combine(repository.Root, ".git/stand-in")}:{start.Environment["PATH"]}";
        using var process = Process.Start(start)!;
        try
        {
            var error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);

            Assert.Contains("/artifacts/", error);
        }
        finally
        {
            process.Kill(entireProcessTree: true);
        }
    }

    [Fact]
    public async Task ReportsAProgramThatCannotStart() =>
        await Assert.ThrowsAsync<ToolException>(
            () => ChildProcess.RunAsync("verdict-trail-does-not-exist", [], Path.GetTempPath(), Enough));
}
