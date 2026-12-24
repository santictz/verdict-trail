using System.Diagnostics;
using System.Text;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// The only way for these tests to create a file that can be run. Another process writes it. If this one did, a process
/// that another test starts at that moment could inherit the open file, and Linux would refuse to run it with
/// "Text file busy".
/// </summary>
internal static class TestFiles
{
    /// <summary>A shell script that a test runs in place of a real program, such as Git or the SDK.</summary>
    public static string WriteProgram(string path, string content)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The stand-in is a shell script.");
        Run(content.ReplaceLineEndings("\n"), "/bin/sh", "-c", "cat > \"$1\" && chmod 700 \"$1\"", "sh", path);
        return path;
    }

    /// <summary>For every copy, because a copy of a program can be run too.</summary>
    public static void Copy(string source, string target, bool overwrite = false)
    {
        Assert.True(overwrite || !File.Exists(target), $"{target} already exists.");
        if (OperatingSystem.IsWindows()) File.Copy(source, target, overwrite); else Run("", "/bin/cp", source, target);
    }

    private static void Run(string input, string program, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(program, arguments)
        {
            RedirectStandardInput = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        };
        using var process = Process.Start(startInfo)!;
        process.StandardInput.Write(input);
        process.StandardInput.Close();
        Assert.True(process.WaitForExit(TimeSpan.FromSeconds(30)), $"{program} did not finish.");
        Assert.Equal(0, process.ExitCode);
    }
}
