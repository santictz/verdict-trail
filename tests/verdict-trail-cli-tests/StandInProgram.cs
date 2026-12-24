namespace VerdictTrail.Cli.Tests;

/// <summary>A shell script that a test runs in place of a real program, such as Git or the SDK.</summary>
internal static class StandInProgram
{
    public static string Write(string path, string content)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The stand-in is a shell script.");
        File.WriteAllText(path, content.ReplaceLineEndings("\n"));
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }
}
