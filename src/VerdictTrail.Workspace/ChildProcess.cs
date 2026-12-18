using System.ComponentModel;
using System.Diagnostics;

namespace VerdictTrail.Workspace;

/// <param name="ExitCode">Null when the process was stopped because it ran out of time.</param>
internal sealed record ProcessResult(int? ExitCode, byte[] Output, byte[] Error)
{
    public bool TimedOut => ExitCode is null;
}

internal static class ChildProcess
{
    /// <param name="environment">Variables to set in the child only. A null value removes the variable.</param>
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var (name, value) in environment ?? new Dictionary<string, string?>())
        {
            startInfo.Environment.Remove(name);
            if (value is not null)
            {
                startInfo.Environment[name] = value;
            }
        }

        using var process = Start(startInfo);
        using var output = new MemoryStream();
        using var error = new MemoryStream();
        var copies = Task.WhenAll(
            process.StandardOutput.BaseStream.CopyToAsync(output),
            process.StandardError.BaseStream.CopyToAsync(error));

        using var timer = new CancellationTokenSource(timeout);
        int? exitCode;
        try
        {
            await process.WaitForExitAsync(timer.Token);
            exitCode = process.ExitCode;
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            exitCode = null;
        }

        await copies;
        return new ProcessResult(exitCode, output.ToArray(), error.ToArray());
    }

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
