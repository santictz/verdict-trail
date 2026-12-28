using System.Collections;
using System.ComponentModel;
using System.Text;

namespace VerdictTrail.Workspace;

/// <summary>The read-only questions to Git about one repository, always about the one of that folder.</summary>
/// <param name="git">The Git executable. Tests stand in for it to make Git fail.</param>
/// <param name="timeout">How long each query may take. Defaults to 30 seconds.</param>
/// <param name="environment">Variables to set or remove, besides those of Git, which are never inherited.</param>
internal sealed class RepositoryGit(
    Repository repository, string git = "git", TimeSpan? timeout = null, IReadOnlyDictionary<string, string?>? environment = null)
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    // The settings of the repository can name another folder, a monitor or a cache, where a new file would not be
    // seen. Apart from the arguments, because errors show those and not where the repository is.
    private readonly string[] _settings =
        ["-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false", $"--work-tree={repository.Root}"];

    private readonly TimeSpan _timeout = timeout ?? DefaultTimeout;
    private readonly Dictionary<string, string?> _environment = WithoutInheritedVariables(environment);

    /// <exception cref="ToolException">There is no commit yet, or Git failed.</exception>
    public async Task<string> HeadAsync()
    {
        // In a new repository, this query ends with 1 and says nothing. Any other failure has another code.
        string[] arguments = ["rev-parse", "--verify", "--quiet", "HEAD"];
        var result = await RunAsync(arguments);
        return result.ExitCode == 1
            ? throw new ToolException(
                "This repository has no commits. Make a first commit and run the command again.", failure: ToolFailure.NoCommits)
            : TextOf(result, arguments).Trim();
    }

    public async Task<string> QueryAsync(params string[] arguments) => TextOf(await RunAsync(arguments), arguments);

    /// <summary>Paths, as the bytes that Git gives. As text, two of them could be the same.</summary>
    public async Task<IReadOnlyList<byte[]>> PathsAsync(params string[] arguments)
    {
        var result = await RunAsync(arguments);
        if (result.ExitCode != 0) _ = TextOf(result, arguments);
        var paths = new List<byte[]>();
        foreach (var range in result.Output.AsSpan().Split((byte)0))
        {
            if (result.Output[range] is { Length: > 0 } path) paths.Add(path);
        }

        return paths;
    }

    /// <returns>The paths that Git does not ignore. One that Git follows is not ignored, whatever the patterns say.</returns>
    /// <param name="paths">Relative to the root.</param>
    public async Task<string[]> NotIgnoredAsync(params string[] paths)
    {
        string[] arguments = ["check-ignore", "--", .. paths];
        var result = await RunAsync(arguments);
        // 1 says that it ignores none.
        var ignored = result.ExitCode == 1 ? [] : TextOf(result, arguments).Split('\n');
        // Git may quote non-ASCII names and special characters. Keep the same isolated
        // settings when asking about an ambiguous name by exit status alone.
        var missing = paths.Except(ignored).ToList();
        if (ignored.Any(line => line.StartsWith('"')))
        {
            foreach (var path in missing.ToArray())
            {
                string[] single = ["check-ignore", "-q", "--", path];
                var check = await RunAsync(single);
                if (check.ExitCode == 0) missing.Remove(path);
                else if (check.ExitCode != 1) _ = TextOf(check, single);
            }
        }

        return [.. missing];
    }

    private async Task<ProcessResult> RunAsync(string[] arguments)
    {
        ProcessResult result;
        try
        {
            result = await ChildProcess.RunAsync(git, [.. _settings, .. arguments], repository.Root, _timeout, _environment);
        }
        catch (ToolException error) when (error.InnerException is Win32Exception)
        {
            throw new ToolException(error.Message, error, ToolFailure.GitUnavailable);
        }

        return result.TimedOut
            ? throw new ToolException(
                $"'git {string.Join(' ', arguments)}' did not finish within {_timeout.TotalSeconds:0.#} seconds.",
                failure: ToolFailure.GitTimedOut, subject: SubjectOf(arguments))
            : result;
    }

    private static string TextOf(ProcessResult result, string[] arguments) => result.ExitCode == 0
        ? Encoding.UTF8.GetString(result.Output)
        : throw new ToolException(
            $"'git {string.Join(' ', arguments)}' failed: {Encoding.UTF8.GetString(result.Error).Trim()}",
            failure: ToolFailure.GitFailed, subject: $"{SubjectOf(arguments)} (exit code {result.ExitCode})");

    // The subject is safe to show: a fixed subcommand of ours and a number, never Git's own words.
    private static string SubjectOf(string[] arguments) => $"git {arguments.First(argument => !argument.StartsWith('-'))}";

    // GIT_DIR or GIT_INDEX_FILE, which Git sets for its hooks, would point to another repository or list other files.
    private static Dictionary<string, string?> WithoutInheritedVariables(IReadOnlyDictionary<string, string?>? own)
    {
        var environment = Environment.GetEnvironmentVariables().Cast<DictionaryEntry>()
            .Select(variable => (string)variable.Key)
            .Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(name => name, _ => (string?)null);
        foreach (var (name, value) in own ?? new Dictionary<string, string?>()) environment[name] = value;
        return environment;
    }
}
