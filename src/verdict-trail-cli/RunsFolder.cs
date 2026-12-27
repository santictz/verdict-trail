using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// The folder where the tool writes, in the repository that it verifies. See "Files and the first run" in
/// specs/verify/nuget-tool.md.
/// </summary>
internal static class RunsFolder
{
    public const string RelativePath = Artifacts + "/runs";

    private const string Artifacts = "artifacts";

    /// <summary>What a build writes, as lines of a .gitignore.</summary>
    public static readonly string[] BuildLines = ["bin/", "obj/"];

    // Every name that a run, a comparison, the demo and the dashboard write, and one that only a test platform could choose. A
    // pattern can ignore some of them and not the others.
    private static readonly string[] Written =
    [
        .. ((string[])
        [
            "evidence.json", "evidence-missing-link.json", "report.md", "restore.log", "build.log", "test-output.log",
            "results.trx", "observations.jsonl", "approved/criteria.json", "approved/links.json", "approved/restore.log",
            "approved/build.log", "approved/test-output.log", "approved/results.trx", "approved/observations.jsonl", "other/other",
        ]).Select(name => $"{RelativePath}/20000101T000000Z-00000000/{name}"),
        $"{Artifacts}/decisions.db", $"{Artifacts}/decisions.db-journal",
    ];

    /// <summary>For a command that is about to write a run. It creates nothing.</summary>
    /// <exception cref="ToolException">There is no commit, the folder is a link or Git shows what would be written.</exception>
    public static async Task RequireReadyAsync(
        Repository repository, string git = "git", IReadOnlyDictionary<string, string?>? environment = null)
    {
        var queries = new RepositoryGit(repository, git, environment: environment);
        await queries.HeadAsync();
        // Git does not answer about a path behind a link.
        RequireNoLink(repository, RelativePath);
        if (await queries.NotIgnoredAsync(Written) is [var first, ..])
        {
            throw new ToolException(
                $"Git does not ignore what this command and the dashboard write, such as '{first}'. Add these lines to .gitignore "
                + $"and run it again: '/{Artifacts}/', '{BuildLines[0]}' and '{BuildLines[1]}'. A file that Git already follows also has to be "
                + "removed from it with 'git rm --cached'.");
        }
    }

    /// <summary>Creates the folder of one run.</summary>
    /// <returns>Its full path.</returns>
    /// <exception cref="ToolException">The folder is a link, is already there or cannot be written.</exception>
    public static string Create(Repository repository, string runId, string relativePath = RelativePath)
    {
        RequireNoLink(repository, relativePath);
        var path = Path.Combine(repository.Root, relativePath, runId);
        if (Path.Exists(path))
        {
            throw new ToolException($"Run directory '{path}' already exists.");
        }

        try
        {
            return Directory.CreateDirectory(path).FullName;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"'{relativePath}' cannot be written. Check that it is a folder and its permissions.", exception);
        }
    }

    public static void RequireNoLink(Repository repository, string relativePath)
    {
        foreach (var folder in (string[])[Artifacts, relativePath])
        {
            if (new DirectoryInfo(Path.Combine(repository.Root, folder)).LinkTarget is not null)
            {
                throw new ToolException($"'{folder}' is a symbolic link, so the run would be written somewhere else. Replace it with a folder.");
            }
        }
    }
}
