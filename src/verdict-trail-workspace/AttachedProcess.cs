using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace VerdictTrail.Workspace;

/// <summary>A program that shares the output of this one and lives until a person stops it.</summary>
/// <remarks>
/// This process keeps the input of the program open, and the program ends when it closes. So nothing has to send a signal,
/// which Windows does not have, and the program also ends when this process is killed. "dotnet verdict-trail" adds a process
/// before this one, and the one of .NET 11 dies with SIGTERM without passing it on. So this process also ends with it.
/// </remarks>
internal static class AttachedProcess
{
    /// <summary>More than the 30 seconds that ASP.NET Core gives to what is still open.</summary>
    private static readonly TimeSpan TimeToEnd = TimeSpan.FromSeconds(40);

    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(250);

    /// <returns>Null when a person stopped it, or its exit code when it ended by itself.</returns>
    public static async Task<int?> RunAsync(string fileName, IEnumerable<string> arguments, string workingDirectory)
    {
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void Stop(PosixSignalContext context)
        {
            context.Cancel = true;
            stop.TrySetResult();
        }

        // Before the start, so no signal finds the program without anyone to end it.
        using var interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Stop);
        using var terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Stop);
        using var parent = WatchTheSdk(() => stop.TrySetResult());
        using var process = Start(new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardInput = true,
        });

        var exit = process.WaitForExitAsync();
        await Task.WhenAny(exit, stop.Task);

        // Ctrl+C reaches both processes, and the program can be the first to end.
        if (exit.IsCompleted) await Task.WhenAny(stop.Task, Task.Delay(TimeSpan.FromMilliseconds(500)));
        if (!stop.Task.IsCompleted) return process.ExitCode;

        process.StandardInput.Close();
        try
        {
            await exit.WaitAsync(TimeToEnd);
        }
        catch (TimeoutException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or AggregateException)
            {
                // Something in the tree could not be stopped. The person still has to know.
            }

            await Task.WhenAny(exit, Task.Delay(TimeSpan.FromSeconds(5)));
            throw new ToolException($"'{Path.GetFileName(fileName)}' did not end in {TimeToEnd.TotalSeconds} seconds"
                + (exit.IsCompleted ? " and was stopped." : ", and it could not be stopped."));
        }

        return null;
    }

    /// <summary>
    /// Only when this process is a tool that "dotnet" started. With another parent, such as a shell, a person may want the
    /// program to outlive it. On Windows the SDK ends its tools itself.
    /// </summary>
    private static Timer? WatchTheSdk(Action stop)
    {
        if (OperatingSystem.IsWindows()) return null;

        // The system gives a process another parent as soon as its own ends, also when nobody has collected that one yet.
        var parent = getppid();
        return IsDotnet(parent) ? new Timer(_ => { if (getppid() != parent) stop(); }, null, BetweenLooks, BetweenLooks) : null;
    }

    private static bool IsDotnet(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return process.ProcessName == "dotnet";
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    [DllImport("libc")]
    private static extern int getppid();

    private static Process Start(ProcessStartInfo startInfo)
    {
        try
        {
            return Process.Start(startInfo)!;
        }
        catch (Win32Exception exception)
        {
            throw new ToolException($"Could not start '{startInfo.FileName}': {exception.Message}", exception);
        }
    }
}
