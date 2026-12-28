namespace VerdictTrail.Workspace;

/// <summary>
/// Reads a file that someone else can delete at any time. Asking first whether it is there is not enough, because it can
/// go away before it is opened. Any other error is still an error.
/// </summary>
internal static class ExistingFile
{
    public static ReadResult<byte[]> Read(string path) => Try(path, File.ReadAllBytes);

    public static ReadResult<string> ReadText(string path) => Try(path, File.ReadAllText);

    /// <param name="target">Its folder has to exist.</param>
    /// <returns>False when there is no source.</returns>
    public static bool Copy(string source, string target)
    {
        if (!Directory.Exists(Path.GetDirectoryName(target))) throw new DirectoryNotFoundException("The folder of the copy does not exist.");
        return Try(source, path =>
        {
            File.Copy(path, target);
            return target;
        }).OrDeleted() is not null;
    }

    /// <param name="read">What opens the file. A test can delete the file in it, so that nothing depends on who is faster.</param>
    internal static ReadResult<T> Try<T>(string path, Func<string, T> read) where T : class
    {
        if (!File.Exists(path)) return ReadResult<T>.Absent;
        try
        {
            return new ReadResult<T>(read(path));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return ReadResult<T>.Gone;
        }
    }
}

/// <summary>
/// What a reading found. The content is only behind a method that says what a file that went away means, because check takes it
/// for a deleted one and a run has to stop.
/// </summary>
internal readonly struct ReadResult<T> where T : class
{
    private readonly T? _content;

    public ReadResult(T content) => _content = content;

    private ReadResult(bool wentAway) => WentAway = wentAway;

    /// <summary>There was no file.</summary>
    public static ReadResult<T> Absent => default;

    /// <summary>There was one, and it went away before it was read.</summary>
    public static ReadResult<T> Gone => new(wentAway: true);

    public bool WentAway { get; }

    /// <returns>The content, or null when there is no file by now.</returns>
    public T? OrDeleted() => _content;
}
