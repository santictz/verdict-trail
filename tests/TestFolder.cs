using System.Diagnostics;

namespace VerdictTrail.Tests;

/// <summary>The way for the tests of every project to delete a folder.</summary>
internal static class TestFolder
{
    private static readonly EnumerationOptions Everything = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    /// <summary>
    /// Windows refuses to delete a read-only file, as those of Git, and what a process still uses. One that is ending, such as
    /// the Git of a page that was closed, gets some time. One that does not end is an error.
    /// </summary>
    public static void Delete(string path)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", Everything)) file.Attributes = FileAttributes.Normal;
                }

                Directory.Delete(path, recursive: true);
                return;
            }
            catch (Exception exception) when (
                exception is (IOException or UnauthorizedAccessException) and not DirectoryNotFoundException
                && OperatingSystem.IsWindows() && waited.Elapsed < TimeSpan.FromSeconds(10))
            {
                Thread.Sleep(100);
            }
        }
    }
}
