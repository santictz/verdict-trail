using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// Compares an agent's commit with the revision that a person approved. Runs from a separate checkout of that
/// revision, and only reads the commit from a bundle: the agent's repository is never opened.
/// </summary>
internal static class GuardCommand
{
    private const string ProtectedPaths = "specs/agent-workflow/protected-paths.json";

    public static async Task<int> RunAsync(string[] args, Repository judge, TextWriter output)
    {
        var options = new Options(args, "--approval", "--bundle", "--revision");
        var candidate = options.Required("--revision");
        if (!AgentScope.IsRevision(candidate))
        {
            throw new InvalidInputException("--revision must be a full commit SHA in lowercase.");
        }

        var git = new DirectoryInfo(Path.Combine(judge.Root, ".git"));
        if (!git.Exists || git.LinkTarget is not null)
        {
            throw new InvalidInputException("The judge must be a clone with its own .git folder, not a link or a worktree.");
        }

        var approvalFile = FileOutside(judge, options, "--approval");
        var bundle = FileOutside(judge, options, "--bundle");
        var approval = await ReadAsync(approvalFile, "--approval");

        // Before anything is read from the judge, because its list of protected paths counts too.
        await CandidateComparer.RequireJudgeAtAsync(judge, AgentScope.ReadApprovedRevision(approval));
        var scope = AgentScope.Parse(
            approval,
            judge.ReadIfExists(ProtectedPaths)?.Text
                ?? throw new InvalidInputException($"The list of protected paths, '{ProtectedPaths}', does not exist."));

        var problems = scope.FindProblems(
            await CandidateComparer.CompareAsync(bundle, scope.ApprovedRevision, candidate));

        await output.WriteLineAsync($"  Approved:  {scope.ApprovedRevision}");
        await output.WriteLineAsync($"  Candidate: {candidate}");
        await output.WriteLineAsync(problems.Count == 0
            ? "  Scope:     RESPECTED. The candidate can be verified."
            : "  Scope:     EXCEEDED. A person has to review these changes:");
        foreach (var problem in problems)
        {
            await output.WriteLineAsync($"    - {problem}");
        }

        return problems.Count == 0 ? ExitCodes.ReadyForReview : ExitCodes.Blocked;
    }

    private static string FileOutside(Repository judge, Options options, string name)
    {
        var option = options.Required(name);
        if (string.IsNullOrWhiteSpace(option) || option.Contains('\0'))
        {
            throw new InvalidInputException($"{name}: a path is required.");
        }

        var path = RealPath(option);
        if (!File.Exists(path))
        {
            throw new InvalidInputException($"{name}: the file does not exist.");
        }

        // Ignoring case and the two ways to write an accent, because on some systems they are the same folder.
        var folder = RealPath(judge.Root).Normalize() + Path.DirectorySeparatorChar;
        return path.Normalize().StartsWith(folder, StringComparison.OrdinalIgnoreCase)
            ? throw new InvalidInputException($"{name}: the file must be outside the judge checkout.")
            : path;
    }

    private static async Task<string> ReadAsync(string path, string name)
    {
        try
        {
            return await File.ReadAllTextAsync(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidInputException($"{name}: the file cannot be read.", exception);
        }
    }

    /// <summary>The path with every link resolved, in its folders too.</summary>
    private static string RealPath(string path)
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
            if (new FileInfo(next).LinkTarget is not { } target)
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
