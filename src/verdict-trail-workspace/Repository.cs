using System.Text;
using VerdictTrail.Core;

namespace VerdictTrail.Workspace;

public sealed class Repository(string root)
{
    private const int MaxFileMebibytes = 20;

    public string Root { get; } = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

    public static Repository Find(string startDirectory)
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            // In a Git worktree, .git is a file instead of a directory.
            if (Path.Exists(Path.Combine(directory.FullName, ".git")))
            {
                return new Repository(directory.FullName);
            }
        }

        throw new ToolException($"'{startDirectory}' is not inside a Git repository.");
    }

    /// <summary>Turns a repository-relative path into a full one, refusing paths that could leave the repository.</summary>
    /// <exception cref="InvalidInputException">The path is not relative, or a link leaves the repository.</exception>
    /// <exception cref="ToolException">One of the links cannot be read. For the path of an option, the CLI makes it invalid input.</exception>
    public string Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)
            || Path.IsPathRooted(relativePath)
            || relativePath.Split('/', '\\').Contains(".."))
        {
            throw new InvalidInputException(
                $"'{relativePath}' must be relative to the repository root and must not contain '..'.");
        }

        // Resolve one component at a time. Normalizing a target before walking it
        // could hide an intermediate link followed by "..".
        var pending = new Stack<string>(Segments(relativePath).Reverse());
        var current = Root;
        var hops = 0;
        while (pending.TryPop(out var part))
        {
            if (part == ".") continue;
            if (part == "..")
            {
                if (current == Root) throw Escape();
                current = Path.GetDirectoryName(current)!;
                continue;
            }

            var path = Path.Combine(current, part);
            var target = TargetOf(path);
            if (target is null)
            {
                current = path;
                continue;
            }

            if (++hops > 40) throw Escape();
            if (Path.IsPathRooted(target))
            {
                if (target != Root && !target.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    throw Escape();
                current = Root;
                target = target[Root.Length..];
            }

            foreach (var segment in Segments(target).Reverse()) pending.Push(segment);
        }

        return current;

        static string[] Segments(string path) =>
            path.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        InvalidInputException Escape() => new($"'{relativePath}' contains an unsafe symbolic link.");
    }

    /// <summary>Where a link leads, or null when there is no link there.</summary>
    /// <param name="fullPath">In this repository.</param>
    /// <exception cref="ToolException">It cannot be read. The message has the path of the link and not its target.</exception>
    internal string? TargetOf(string fullPath)
    {
        try
        {
            return SymbolicLink.TargetOf(fullPath);
        }
        catch (UnreadableLinkException error)
        {
            throw Unreadable(Root, error);
        }
    }

    /// <param name="root">Written as the path of the link is, so with its own links resolved if that one has them resolved.</param>
    internal static ToolException Unreadable(string root, UnreadableLinkException error)
    {
        var path = Printed(root, error.Path);
        return error.IsNotUtf8
            ? CodeState.NotUtf8(path, "is a symbolic link whose target is not valid UTF-8")
            : NoAccess(path, error);
    }

    // Not ToRelative, which takes a backslash for a slash also where it is a part of the name.
    private static string Printed(string root, string fullPath) =>
        PrintedPath.Of(Encoding.UTF8.GetBytes(Path.GetRelativePath(root, fullPath).Replace(Path.DirectorySeparatorChar, '/')));

    // It can be any file or link: the system did not let look at it.
    private static ToolException NoAccess(string path, Exception error) => new(
        $"'{path}' cannot be read. Check its access permissions and that no other program uses it.", error, ToolFailure.NoAccess, path);

    /// <summary>The content of a file of this repository. A command that only sees another exception would end without saying which file it is.</summary>
    /// <exception cref="ToolException">It is there and cannot be read.</exception>
    internal ReadResult<byte[]> ReadBytes(string fullPath, Func<string, ReadResult<byte[]>>? read = null)
    {
        try
        {
            return (read ?? ExistingFile.Read)(fullPath);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            throw NoAccess(Printed(Root, fullPath), error);
        }
    }

    public string ToRelative(string fullPath) => Path.GetRelativePath(Root, fullPath).Replace('\\', '/');

    /// <summary>Discover only immediate run folders, checking each before listing its files.</summary>
    public IEnumerable<(string Path, string? Problem)> EvidencePaths()
    {
        var runs = Resolve("artifacts/runs");
        if (!Directory.Exists(runs)) yield break;
        foreach (var folder in Directory.EnumerateDirectories(runs))
        {
            var relative = ToRelative(folder);
            string[] files = [];
            string? problem = null;
            try
            {
                files = Directory.GetFiles(Resolve(relative), "evidence*.json");
            }
            catch (Exception error) when (error is InvalidInputException or IOException or UnauthorizedAccessException
                or ToolException { Failure: ToolFailure.NotUtf8 or ToolFailure.NoAccess })
            {
                problem = "Cannot safely read this run folder.";
            }

            if (problem is not null) yield return (relative, problem);
            foreach (var file in files) yield return (ToRelative(file), null);
        }
    }

    public SourceFile Read(string relativePath) =>
        ReadIfExists(relativePath) ?? throw new InvalidInputException($"File '{relativePath}' does not exist.");

    /// <returns>Null when there is no file by now.</returns>
    public SourceFile? ReadIfExists(string relativePath) => TryRead(relativePath).OrDeleted();

    internal ReadResult<SourceFile> TryRead(string relativePath, Func<string, ReadResult<byte[]>>? read = null)
    {
        var file = new FileInfo(Resolve(relativePath));
        if (!file.Exists)
        {
            return ReadResult<SourceFile>.Absent;
        }

        if (file.Length > MaxFileMebibytes * 1024 * 1024)
        {
            throw new InvalidInputException($"File '{relativePath}' is larger than {MaxFileMebibytes} MiB.");
        }

        // It was there in the question above, so without content it went away.
        return ReadBytes(file.FullName, read).OrDeleted() is { } content
            ? new ReadResult<SourceFile>(new SourceFile(relativePath, content))
            : ReadResult<SourceFile>.Gone;
    }
}
