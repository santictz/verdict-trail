using System.Diagnostics;

namespace VerdictTrail.Cli.Tests;

/// <summary>A shell script that a test runs in place of a real program, such as Git or the SDK.</summary>
internal static class StandInProgram
{
    /// <summary>
    /// Another process writes the file. If this one did, a process that another test starts at that moment could
    /// inherit the open file, and Linux would refuse to run it with "Text file busy".
    /// </summary>
    public static string Write(string path, string content)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The stand-in is a shell script.");
        var startInfo = new ProcessStartInfo("/bin/sh", ["-c", "cat > \"$1\" && chmod 700 \"$1\"", "sh", path])
        {
            RedirectStandardInput = true,
        };
        using var writer = Process.Start(startInfo)!;
        writer.StandardInput.Write(content.ReplaceLineEndings("\n"));
        writer.StandardInput.Close();
        writer.WaitForExit();
        Assert.Equal(0, writer.ExitCode);
        return path;
    }
}
