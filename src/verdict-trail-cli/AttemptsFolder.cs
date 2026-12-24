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

        if (WithParents(folder).Any(parent => Path.Exists(Path.Combine(parent.FullName, ".git"))))
        {
            throw new InvalidInputException($"{name}: the folder must be outside any Git repository.");
        }

        RequireNothingForTheSdk(WithParents(folder), name);
        RequireNothingForTheSdk(WithParents(RealPath.Of(judge.Root)).Skip(1), "The judge checkout");
        return folder;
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
