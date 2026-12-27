namespace VerdictTrail.Tests;

/// <summary>The way for the tests of every project to delete a folder.</summary>
internal static class TestFolder
{
    private static readonly EnumerationOptions Everything = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    /// <summary>Git marks its objects as read-only, and Windows refuses to delete those.</summary>
    public static void Delete(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var file in new DirectoryInfo(path).EnumerateFiles("*", Everything)) file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(path, recursive: true);
    }
}
