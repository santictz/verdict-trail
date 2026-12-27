using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>The folder where a person keeps the attempts, once it is known that nothing around it changes a build.</summary>
internal static class AttemptsFolder
{
    // The SDK looks for these in every parent folder. A build runs the commands in some of them.
    private static readonly HashSet<string> ReadByTheSdk = new(StringComparer.OrdinalIgnoreCase)
    {
        "Directory.Build.props", "Directory.Build.targets", "Directory.Build.rsp", "Directory.Packages.props",
        "Directory.Solution.props", "Directory.Solution.targets", "NuGet.config", "global.json", ".editorconfig", ".globalconfig",
    };

    /// <returns>The full path, with links resolved.</returns>
    /// <exception cref="InvalidInputException">The folder, or one above it or above the judge, cannot be used.</exception>
    public static string Find(Repository judge, Options options)
    {
        const string name = "--attempts";
        var folder = RealPath.OfOption(options, name);
        if (!Directory.Exists(folder))
        {
            throw new InvalidInputException($"{name}: the folder does not exist.");
        }

        if (IsInRepository(folder))
        {
            throw new InvalidInputException($"{name}: the folder must be outside any Git repository.");
        }

        RequireNothingForTheSdk(WithParents(folder), name);
        RequireNothingForTheSdk(WithParents(RealPath.Of(judge.Root)).Skip(1), "The judge checkout");
        return folder;
    }

    /// <summary>Whether a build in the temporary folder of the system reads only what this tool puts there.</summary>
    /// <exception cref="InvalidInputException">It is in a repository, or something in it or above it changes a build.</exception>
    public static void RequirePlainTemporaryFolder()
    {
        const string name = "The temporary folder";
        var folder = Path.TrimEndingDirectorySeparator(RealPath.Of(Path.GetTempPath()));
        if (IsInRepository(folder))
        {
            throw new InvalidInputException($"{name}: '{folder}' must be outside any Git repository. TMPDIR can choose another one.");
        }

        RequireNothingForTheSdk(WithParents(folder), name);
    }

    /// <param name="folder">With links resolved.</param>
    public static bool IsInRepository(string folder) =>
        WithParents(folder).Any(parent => Path.Exists(Path.Combine(parent.FullName, ".git")));

    /// <exception cref="ToolException">A record cannot be read, so nobody knows how many corrections are left.</exception>
    public static async Task<IReadOnlyList<AttemptRecord>> ReadRecordsAsync(
        string folder, string approvalHash, int version = 1, string? reviewTarget = null)
    {
        var records = new List<AttemptRecord>();
        foreach (var attempt in FoldersIn(folder).Where(attempt => AttemptRecord.IsAttemptId(attempt.Name)))
        {
            try
            {
                var record = AttemptRecord.Parse(await File.ReadAllTextAsync(Path.Combine(attempt.FullName, Attempt.RecordName)));
                if (record.ApprovalSha256 == approvalHash && record.SchemaVersion != version && record.AttemptId != reviewTarget)
                {
                    throw new InvalidInputException("attempt: the version does not match its approval.");
                }

                records.Add(record.AttemptId == attempt.Name
                    ? record
                    : throw new InvalidInputException("attempt: the record belongs to another folder."));
            }
            catch (FileNotFoundException)
            {
                // Interrupted before its record.
            }
            catch (Exception exception) when (exception is InvalidInputException or IOException or UnauthorizedAccessException)
            {
                // Its own message can repeat what the file says.
                throw new ToolException($"--attempts: the record of '{attempt.Name}' cannot be read.", exception);
            }
        }

        return records;
    }

    private static DirectoryInfo[] FoldersIn(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).GetDirectories();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException("--attempts: the folder cannot be listed.", exception);
        }
    }

    private static IEnumerable<DirectoryInfo> WithParents(string folder)
    {
        for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent)
        {
            yield return current;
        }
    }

    private static void RequireNothingForTheSdk(IEnumerable<DirectoryInfo> folders, string subject)
    {
        foreach (var folder in folders)
        {
            if (NamesIn(folder).FirstOrDefault(ReadByTheSdk.Contains) is { } found)
            {
                throw new InvalidInputException(
                    $"{subject}: '{Path.Combine(folder.FullName, found)}' would change the build. Use a place without it.");
            }
        }
    }

    private static IEnumerable<string> NamesIn(DirectoryInfo folder)
    {
        try
        {
            return [.. folder.EnumerateFiles().Select(file => file.Name)];
        }
        catch (UnauthorizedAccessException)
        {
            // Some parents can be crossed but not listed. The SDK can still open a file there by its name, and it
            // tries NuGet's in three ways.
            return ReadByTheSdk.Concat(["nuget.config", "NuGet.Config"]).Where(name => File.Exists(Path.Combine(folder.FullName, name)));
        }
    }
}
