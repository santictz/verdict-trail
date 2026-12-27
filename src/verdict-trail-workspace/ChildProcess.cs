using System.ComponentModel;
using System.Diagnostics;

namespace VerdictTrail.Workspace;

/// <param name="ExitCode">Null when the process, or one that it left holding its output, ran out of time.</param>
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
            RedirectStandardInput = true,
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

        // Its own input, already at the end. The one of this process can be open and never say anything, and Git on Windows
        // does not answer while another process reads the same one.
        process.StandardInput.Close();
        using var output = new MemoryStream();
        using var error = new MemoryStream();
        using var reading = new CancellationTokenSource();
        var copies = Task.WhenAll(
            process.StandardOutput.BaseStream.CopyToAsync(output, reading.Token),
            process.StandardError.BaseStream.CopyToAsync(error, reading.Token));

        using var timer = new CancellationTokenSource(timeout);
        int? exitCode;
        try
        {
            await process.WaitForExitAsync(timer.Token);
            await copies.WaitAsync(timer.Token);
            exitCode = process.ExitCode;
        }
        catch (OperationCanceledException)
        {
            exitCode = null;
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or AggregateException)
            {
                // Something in the tree could not be stopped. The caller still has to know that the time ran out.
            }

            // What the child started may outlive it, out of its tree, and keep the output open. Nobody waits for that,
            // not even where a read cannot be cancelled.
            reading.CancelAfter(TimeSpan.FromSeconds(2));
            await Task.WhenAny(copies.ContinueWith(_ => { }, TaskScheduler.Default), Task.Delay(TimeSpan.FromSeconds(4)));
        }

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
