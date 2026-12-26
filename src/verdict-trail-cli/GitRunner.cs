using System.Collections;
using System.Text;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Runs Git without what the environment could change. Every failure is a tool error.</summary>
/// <param name="git">The Git executable. Tests stand in for it.</param>
internal sealed class GitRunner(string git = "git")
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(1);

    // Git sets variables such as GIT_DIR for its hooks. Inherited, they would point these commands somewhere else.
    // Those of this tool and of CI are for the process that the user started, not for what it runs.
    private static Dictionary<string, string?> WithoutUserVariables => Environment.GetEnvironmentVariables()
        .Cast<DictionaryEntry>()
        .Select(variable => (string)variable.Key)
        .Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)
            || name.StartsWith("VERDICT_TRAIL_", StringComparison.OrdinalIgnoreCase)
            || name.Equals("GITHUB_STEP_SUMMARY", StringComparison.OrdinalIgnoreCase))
        .ToDictionary(name => name, _ => (string?)null);

    /// <summary>
    /// For what comes from the agent, the settings of the user or the computer do not apply either: some of them
    /// relax "git fsck" or start programs.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> WithoutSettings =>
        new Dictionary<string, string?>(WithoutUserVariables)
        {
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_CONFIG_GLOBAL"] = "/dev/null",
        };

    /// <summary>
    /// For a repository that the agent can configure. The settings of the user stay, because they say what to ignore. What
    /// could show other objects, other parents or fewer files does not.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> ForApprovedChecks =>
        new Dictionary<string, string?>(WithoutUserVariables)
        {
            ["GIT_NO_REPLACE_OBJECTS"] = "1",
            ["GIT_GRAFT_FILE"] = "/dev/null",
            ["GIT_NO_LAZY_FETCH"] = "1",
            ["GIT_OPTIONAL_LOCKS"] = "0",
            ["GIT_CONFIG_COUNT"] = "3",
            ["GIT_CONFIG_KEY_0"] = "core.fsmonitor",
            ["GIT_CONFIG_VALUE_0"] = "false",
            ["GIT_CONFIG_KEY_1"] = "core.untrackedCache",
            ["GIT_CONFIG_VALUE_1"] = "false",
            ["GIT_CONFIG_KEY_2"] = "core.commitGraph",
            ["GIT_CONFIG_VALUE_2"] = "false",
        };

    /// <summary>Runs Git as <see cref="ForApprovedChecks"/> says, on the files of this repository and no others.</summary>
    public Task<ProcessResult> ApprovedRunAsync(Repository repository, params string[] arguments) => ChildProcess.RunAsync(
        git, [$"--work-tree={repository.Root}", .. arguments], repository.Root, Timeout, ForApprovedChecks);

    public async Task<byte[]> ApprovedBytesAsync(Repository repository, params string[] arguments)
    {
        var result = await ApprovedRunAsync(repository, arguments);
        RequireSuccess(result, arguments[0]);
        return result.Output;
    }

    public Task<string> VersionAsync(string folder) => TextAsync(folder, "--version");

    /// <exception cref="ToolException">The judge has another revision, or changes of its own.</exception>
    public async Task RequireJudgeAtAsync(Repository judge, string approved)
    {
        // The judge belongs to the user, whose settings, such as line endings, decide what counts as a change.
        if (await HeadAsync(judge.Root, WithoutUserVariables) != approved)
        {
            throw new ToolException("The judge checkout is not at the approved revision.");
        }

        if (await HasChangesAsync(judge.Root, WithoutUserVariables))
        {
            throw new ToolException("The judge checkout has changes. Use a clean clone of the approved revision.");
        }
    }

    /// <exception cref="ToolException">The checkout has another commit, or changes of its own.</exception>
    public async Task RequireCheckoutAtAsync(string checkout, string candidate)
    {
        if (await HeadAsync(checkout, WithoutSettings) != candidate || await HasChangesAsync(checkout, WithoutSettings))
        {
            throw new ToolException("The checkout is not exactly the candidate.");
        }
    }

    public async Task<string> TextAsync(string folder, params string[] arguments) =>
        Encoding.UTF8.GetString(await BytesAsync(folder, arguments)).Trim();

    public async Task<byte[]> BytesAsync(string folder, params string[] arguments)
    {
        var result = await RunAsync(folder, arguments);
        RequireSuccess(result, arguments[0]);
        return result.Output;
    }

    public Task<ProcessResult> RunAsync(string folder, params string[] arguments) =>
        ChildProcess.RunAsync(git, arguments, folder, Timeout, WithoutSettings);

    // Git's own words can repeat what the agent wrote, so they are left out.
    public static void RequireSuccess(ProcessResult result, string command)
    {
        if (result.ExitCode != 0)
        {
            throw new ToolException(result.TimedOut
                ? $"'git {command}' did not finish in time."
                : $"'git {command}' failed with exit code {result.ExitCode}.");
        }
    }

    private async Task<string> HeadAsync(string folder, IReadOnlyDictionary<string, string?> environment)
    {
        var result = await ChildProcess.RunAsync(git, ["rev-parse", "HEAD"], folder, Timeout, environment);
        RequireSuccess(result, "rev-parse");
        return Encoding.UTF8.GetString(result.Output).Trim();
    }

    private async Task<bool> HasChangesAsync(string folder, IReadOnlyDictionary<string, string?> environment)
    {
        // Settings can hide some changes, or start a monitor that writes to the checkout.
        var result = await ChildProcess.RunAsync(
            git,
            ["--no-optional-locks", "-c", "core.fsmonitor=false",
                "status", "--porcelain", "--untracked-files=all", "--ignore-submodules=none"],
            folder, Timeout, environment);
        RequireSuccess(result, "status");
        return result.Output.Length > 0;
    }
}
