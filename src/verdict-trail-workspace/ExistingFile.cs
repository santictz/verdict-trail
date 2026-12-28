namespace VerdictTrail.Workspace;

/// <summary>
/// Reads a file that someone else can delete at any time. Asking first whether it is there is not enough, because it can
/// go away before it is opened. Any other error is still an error.
/// </summary>
internal static class ExistingFile
{
    /// <param name="name">What the message calls the file, safe to print. It is not the whole path, which can have private names.</param>
    /// <param name="read">What opens the file. Tests stand in for it.</param>
    /// <exception cref="ToolException">It is there and cannot be read.</exception>
    public static ReadResult<byte[]> Read(string path, string name, Func<string, ReadResult<byte[]>>? read = null) =>
        Named(path, name, read ?? (file => Try(file, File.ReadAllBytes)));

    /// <inheritdoc cref="Read"/>
    public static ReadResult<string> ReadText(string path, string name, Func<string, ReadResult<string>>? read = null) =>
        Named(path, name, read ?? (file => Try(file, File.ReadAllText)));

    /// <summary>It can be any file or link: the system did not let look at it.</summary>
    public static ToolException NoAccess(string name, Exception error) => new(
        $"'{name}' cannot be read. Check its access permissions and that no other program uses it.", error, ToolFailure.NoAccess, name);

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

    // Without a name, a command would end with an exception that nobody handles, or with the whole path.
    private static ReadResult<T> Named<T>(string path, string name, Func<string, ReadResult<T>> read) where T : class
    {
        try
        {
            return read(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw NoAccess(name, error);
        }
    }

    /// <summary>Whether there is a file, for a caller that does not read it.</summary>
    /// <param name="name">What the message calls it, safe to print.</param>
    /// <exception cref="ToolException">Nobody knows, because the system does not let look.</exception>
    public static bool IsThere(string path, string name)
    {
        try
        {
            return IsThere(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw NoAccess(name, error);
        }
    }

    // File.Exists also says no when the folder is closed. Asking for the attributes tells one from the other.
    private static bool IsThere(string path)
    {
        if (File.Exists(path)) return true;
        try
        {
            File.GetAttributes(path);
        }
        catch (Exception exception) when (exception is not UnauthorizedAccessException)
        {
            // Nothing is there, or it cannot be the path of a file, as when the SDK gives none.
        }

        return false;
    }

    /// <param name="read">What opens the file. A test can delete the file in it, so that nothing depends on who is faster.</param>
    internal static ReadResult<T> Try<T>(string path, Func<string, T> read) where T : class
    {
        if (!IsThere(path)) return ReadResult<T>.Absent;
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
