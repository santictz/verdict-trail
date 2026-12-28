namespace VerdictTrail.Workspace;

/// <summary>
/// Reads a file that someone else can delete at any time. Asking first whether it is there is not enough, because it can
/// go away before it is opened. Any other error is still an error.
/// </summary>
internal static class ExistingFile
{
    /// <returns>Null when there is no file with that path.</returns>
    public static byte[]? Read(string path) => IfThere(path, File.ReadAllBytes);

    /// <returns>Null when there is no file with that path.</returns>
    public static string? ReadText(string path) => IfThere(path, File.ReadAllText);

    /// <param name="target">Its folder has to exist.</param>
    /// <returns>False when there is no source.</returns>
    public static bool Copy(string source, string target)
    {
        if (!Directory.Exists(Path.GetDirectoryName(target))) throw new DirectoryNotFoundException("The folder of the copy does not exist.");
        return IfThere(source, path =>
        {
            File.Copy(path, target);
            return target;
        }) is not null;
    }

    private static T? IfThere<T>(string path, Func<string, T> read) where T : class
    {
        if (!File.Exists(path)) return null;
        try
        {
            return read(path);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }
}
