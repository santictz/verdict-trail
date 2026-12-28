namespace VerdictTrail.Workspace;

/// <summary>
/// Reads a file that someone else can delete at any time. Asking first whether it is there leaves a moment in which it can
/// go away, so only the attempt to open it tells. Any other error is still an error.
/// </summary>
internal static class ExistingFile
{
    /// <returns>Null when the file is not there.</returns>
    public static byte[]? Read(string path) => IfThere(() => File.ReadAllBytes(path));

    /// <returns>Null when the file is not there.</returns>
    public static string? ReadText(string path) => IfThere(() => File.ReadAllText(path));

    /// <returns>Null when the file is not there.</returns>
    public static FileStream? Open(string path) => IfThere(() => File.OpenRead(path));

    /// <param name="target">In a folder that exists.</param>
    /// <returns>False when the source is not there.</returns>
    public static bool Copy(string source, string target) => IfThere(() =>
    {
        File.Copy(source, target);
        return target;
    }) is not null;

    private static T? IfThere<T>(Func<T> read) where T : class
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }
}
