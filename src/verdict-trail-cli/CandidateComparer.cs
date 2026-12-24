using System.Collections;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Runs the Git commands behind <c>guard</c>. Every failure is a tool error, never an accepted candidate.</summary>
internal static class CandidateComparer
{
    private static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(1);

    // Git sets variables such as GIT_DIR for its hooks. Inherited, they would point these commands somewhere else.
    private static readonly Dictionary<string, string?> WithoutGitVariables = Environment.GetEnvironmentVariables()
        .Cast<DictionaryEntry>()
        .Select(variable => (string)variable.Key)
        .Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase))
        .ToDictionary(name => name, _ => (string?)null);

    // The settings of the user or the computer do not apply to the bundle either: some of them relax "git fsck".
    private static readonly Dictionary<string, string?> WithoutSettings = new(WithoutGitVariables)
    {
        ["GIT_CONFIG_NOSYSTEM"] = "1",
        ["GIT_CONFIG_GLOBAL"] = "/dev/null",
    };

    /// <exception cref="ToolException">The judge has another revision, or changes of its own.</exception>
    public static async Task RequireJudgeAtAsync(Repository judge, string approved)
    {
        var head = Encoding.UTF8.GetString(await JudgeAsync(judge, "rev-parse", "HEAD")).Trim();
        if (head != approved)
        {
            throw new ToolException("The judge checkout is not at the approved revision.");
        }

        // The user can configure Git to hide some changes, or to start a monitor that writes to the checkout.
        var status = await JudgeAsync(
            judge, "--no-optional-locks", "-c", "core.fsmonitor=false",
            "status", "--porcelain", "--untracked-files=all", "--ignore-submodules=none");
        if (status.Length > 0)
        {
            throw new ToolException("The judge checkout has changes. Use a clean clone of the approved revision.");
        }
    }

    /// <summary>Every path that differs between the two complete trees, read from the bundle alone.</summary>
    /// <exception cref="ToolException">The bundle cannot be trusted to hold both commits, or Git failed.</exception>
    public static async Task<IReadOnlyList<TreeChange>> CompareAsync(string bundle, string approved, string candidate)
    {
        var folder = Directory.CreateTempSubdirectory("verdict-trail-guard-").FullName;
        try
        {
            // A copy, so that the file cannot change between two commands.
            var copy = Path.Combine(folder, "candidate.bundle");
            File.Copy(bundle, copy);
            var repository = Path.Combine(folder, "repository.git");
            await GitAsync(folder, "init", "--quiet", "--bare", "--template=", repository);

            // Not "git fetch", which follows a text file that points to a repository.
            await GitAsync(repository, "bundle", "unbundle", copy);
            await RequireCommitAsync(repository, approved, "approved revision");
            await RequireCommitAsync(repository, candidate, "candidate");
            await GitAsync(repository, "fsck", "--strict", "--no-dangling", "--no-progress", approved, candidate);

            var ancestry = await RunAsync(repository, "merge-base", "--is-ancestor", approved, candidate);
            if (ancestry.ExitCode == 1)
            {
                throw new ToolException("The candidate does not start from the approved revision.");
            }

            RequireSuccess(ancestry, "merge-base");
            return Parse(await GitAsync(
                repository, "diff-tree", "-r", "--no-renames", "--raw", "-z", approved, candidate));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"The bundle could not be read: {exception.Message}", exception);
        }
        finally
        {
            Delete(folder);
        }
    }

    private static async Task RequireCommitAsync(string repository, string revision, string name)
    {
        var type = await RunAsync(repository, "cat-file", "-t", revision);
        if (type.ExitCode != 0 || Encoding.UTF8.GetString(type.Output).Trim() != "commit")
        {
            throw new ToolException($"The {name} is not a commit in the bundle.");
        }
    }

    // Each change is ":<old mode> <new mode> <old id> <new id> <status>", a NUL, the path and a NUL.
    private static List<TreeChange> Parse(byte[] output)
    {
        var changes = new List<TreeChange>();
        var rest = output.AsSpan();
        while (!rest.IsEmpty)
        {
            var header = Encoding.ASCII.GetString(Next(ref rest)).Split(' ');
            var path = Next(ref rest);
            if (header.Length != 5 || header[0].Length != 7 || header[0][0] != ':' || header[1].Length != 6 || path.Length == 0)
            {
                throw new ToolException("'git diff-tree' gave an answer that this version cannot read.");
            }

            changes.Add(new TreeChange(header[0][1..], header[1], path));
        }

        return changes;

        static byte[] Next(ref Span<byte> rest)
        {
            var end = rest.IndexOf((byte)0);
            if (end < 0)
            {
                throw new ToolException("'git diff-tree' gave an answer that this version cannot read.");
            }

            var field = rest[..end].ToArray();
            rest = rest[(end + 1)..];
            return field;
        }
    }

    // The judge belongs to the user, whose settings, such as line endings, decide what counts as a change.
    private static async Task<byte[]> JudgeAsync(Repository judge, params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("git", arguments, judge.Root, GitTimeout, WithoutGitVariables);
        RequireSuccess(result, arguments.First(argument => argument is "rev-parse" or "status"));
        return result.Output;
    }

    private static async Task<byte[]> GitAsync(string folder, params string[] arguments)
    {
        var result = await RunAsync(folder, arguments);
        RequireSuccess(result, arguments[0]);
        return result.Output;
    }

    private static Task<ProcessResult> RunAsync(string folder, params string[] arguments) =>
        ChildProcess.RunAsync("git", arguments, folder, GitTimeout, WithoutSettings);

    // Git's own words can repeat what the agent wrote, so they are left out.
    private static void RequireSuccess(ProcessResult result, string command)
    {
        if (result.ExitCode != 0)
        {
            throw new ToolException(result.TimedOut
                ? $"'git {command}' did not finish in time."
                : $"'git {command}' failed with exit code {result.ExitCode}.");
        }
    }

    private static void Delete(string folder)
    {
        // Git marks its objects as read-only, and Windows refuses to delete those.
        foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(folder, recursive: true);
    }
}
