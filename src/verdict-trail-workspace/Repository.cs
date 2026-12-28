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
    public string Resolve(string relativePath)
    {
        try
        {
            return Follow(relativePath);
        }
        catch (UnreadableLinkException error)
        {
            throw new InvalidInputException(
                $"'{relativePath}' goes through a symbolic link that cannot be read"
                + $"{(error.IsNotUtf8 ? ", because its target is not valid UTF-8" : "")}.", error);
        }
    }

    /// <summary>The same, for a caller that says which link it is.</summary>
    /// <exception cref="UnreadableLinkException">One of the links cannot be read.</exception>
    internal string Follow(string relativePath)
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
            var target = SymbolicLink.TargetOf(path);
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
            catch (Exception error) when (error is InvalidInputException or IOException or UnauthorizedAccessException)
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
        return (read ?? ExistingFile.Read)(file.FullName).OrDeleted() is { } content
            ? new ReadResult<SourceFile>(new SourceFile(relativePath, content))
            : ReadResult<SourceFile>.Gone;
    }
}
