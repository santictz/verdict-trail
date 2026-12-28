using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Paths outside the repository, which a person chose, with every link resolved.</summary>
internal static class RealPath
{
    /// <exception cref="InvalidInputException">The option is empty or cannot be a path.</exception>
    public static string OfOption(Options options, string name)
    {
        var option = RequiredPath(options, name);
        return OfOption(name, option);
    }

    /// <summary>Where .NET writes an option, or null without it. It takes out ".." before it follows the link in front of it.</summary>
    /// <exception cref="InvalidInputException">The option is empty, or goes through a link that cannot be read.</exception>
    public static string? OfWritten(Options options, string name)
    {
        if (options.Optional(name) is null) return null;
        var path = Path.GetFullPath(RequiredPath(options, name));
        OfOption(name, path);
        return path;
    }

    private static string RequiredPath(Options options, string name)
    {
        var option = options.Required(name);
        return string.IsNullOrWhiteSpace(option) || option.Contains('\0')
            ? throw new InvalidInputException($"{name}: a path is required.")
            : option;
    }

    private static string OfOption(string name, string path)
    {
        try
        {
            return Follow(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidInputException($"{name}: the path cannot be read.", exception);
        }
    }

    /// <summary>A file that exists and is not in the judge checkout.</summary>
    /// <param name="place">What to call that repository in the error.</param>
    public static string OfFileOutside(Repository judge, Options options, string name, string place = "judge checkout")
    {
        var path = OfPathOutside(judge, options, name, place);
        return File.Exists(path) ? path : throw new InvalidInputException($"{name}: the file does not exist.");
    }

    /// <summary>A path that is not in the judge checkout, with or without something there.</summary>
    public static string OfPathOutside(Repository judge, Options options, string name, string place = "judge checkout")
    {
        var path = OfOption(options, name);
        return IsInside(Of(judge.Root), path)
            ? throw new InvalidInputException($"{name}: the file must be outside the {place}.")
            : path;
    }

    /// <summary>
    /// Whether a path is a folder or under it, both with links resolved. Ignores case and the two ways to write an accent,
    /// because on some systems they are the same folder.
    /// </summary>
    public static bool IsInside(string folder, string path) => $"{path.Normalize()}{Path.DirectorySeparatorChar}".StartsWith(
        $"{folder.Normalize()}{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);

    /// <summary>The path with every link resolved, in its folders too. For a path that is not of an option.</summary>
    /// <exception cref="InvalidInputException">There are too many links.</exception>
    /// <exception cref="ToolException">One cannot be read.</exception>
    public static string Of(string path)
    {
        try
        {
            return Follow(path);
        }
        catch (UnreadableLinkException error)
        {
            throw new ToolException($"'{path}' goes through a symbolic link that cannot be read.", error);
        }
    }

    /// <summary>The same for a path of the repository, also when it leads out of it. The message has the path of the link.</summary>
    public static string In(Repository repository, string path)
    {
        var root = Of(repository.Root);
        try
        {
            return Follow(Path.Combine(root, path));
        }
        catch (UnreadableLinkException error)
        {
            throw Repository.Unreadable(root, error);
        }
    }

    private static string Follow(string path)
    {
        // Not Path.GetFullPath, which removes ".." before following the link in front of it.
        var full = Path.Combine(Directory.GetCurrentDirectory(), path);
        var current = RootOf(full);
        var pending = new Stack<string>(Segments(full[current.Length..]).Reverse());
        var hops = 0;
        while (pending.TryPop(out var part))
        {
            if (part == ".") continue;
            if (part == "..")
            {
                current = Path.GetDirectoryName(current) ?? current;
                continue;
            }

            var next = Path.Combine(current, part);
            if (SymbolicLink.TargetOf(next) is not { } target)
            {
                current = next;
                continue;
            }

            if (++hops > 40)
            {
                throw new InvalidInputException($"'{path}' has too many symbolic links.");
            }

            if (Path.IsPathRooted(target))
            {
                current = RootOf(target);
                target = target[current.Length..];
            }

            foreach (var segment in Segments(target).Reverse()) pending.Push(segment);
        }

        return current;

        // On Windows, "\work" and "C:work" depend on the current drive or folder, and would hide where the file is.
        static string RootOf(string rooted) => Path.IsPathFullyQualified(rooted)
            ? Path.GetPathRoot(rooted)!
            : throw new InvalidInputException($"'{rooted}' must be a complete path or a relative one.");

        static string[] Segments(string text) => text.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
    }
}
