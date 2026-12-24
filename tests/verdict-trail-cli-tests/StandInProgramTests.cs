using System.Diagnostics;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public sealed class StandInProgramTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("verdict-trail-stand-in-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // The tests run at the same time, so one can start a process while another writes its stand-in. Without care, about
    // one start in forty fails with "Text file busy".
    [Fact]
    public async Task StartsWhileOtherTestsStartProcesses()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The stand-in is a shell script.");
        using var done = new CancellationTokenSource();
        var others = Enumerable.Range(0, 3).Select(_ => Task.Factory.StartNew(
            () =>
            {
                while (!done.IsCancellationRequested)
                {
                    using var other = Process.Start("/bin/sh", ["-c", ":"]);
                    other.WaitForExit();
                }
            },
            TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        try
        {
            for (var number = 0; number < 300; number++)
            {
                var program = StandInProgram.Write(Path.Combine(_root, $"program-{number}"), "#!/bin/sh\nexit 7\n");

                var result = await ChildProcess.RunAsync(program, [], _root, TimeSpan.FromSeconds(30));

                Assert.Equal(7, result.ExitCode);
            }
        }
        finally
        {
            await done.CancelAsync();
            await Task.WhenAll(others);
        }
    }
}
