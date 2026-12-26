using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;

namespace VerdictTrail.Workspace;

/// <summary>Identifies the code in the working tree, committed or not.</summary>
/// <param name="TreeSha256">
/// SHA-256 over one line per file, in ordinal path order: the path, a NUL, the SHA-256 of its content and a
/// line feed. It covers tracked files and untracked files that are not ignored. It leaves out the root
/// <c>artifacts</c> folder and any <c>bin</c> or <c>obj</c> folder.
/// </param>
internal sealed record CodeState(string Commit, bool WorkingTreeDirty, string TreeSha256)
{
    /// <summary>Lists every change, whatever the settings of the repository say. The only place that writes this command.</summary>
    public static readonly string[] StatusArguments =
        ["status", "--porcelain", "--untracked-files=all", "--ignore-submodules=none"];

    private static readonly TimeSpan DefaultGitTimeout = TimeSpan.FromSeconds(30);

    /// <param name="git">The Git executable. Tests stand in for it to make Git fail.</param>
    /// <param name="timeout">How long each Git query may take. Defaults to 30 seconds.</param>
    /// <param name="environment">Variables to set or remove for Git, or null to inherit them all.</param>
    public static async Task<CodeState> ReadAsync(
        Repository repository,
        string git = "git",
        TimeSpan? timeout = null,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        var limit = timeout ?? DefaultGitTimeout;
        var commit = (await QueryAsync("rev-parse", "HEAD")).Trim();
        var status = await QueryAsync(["--no-optional-locks", .. StatusArguments]);
        var files = await QueryAsync("ls-files", "--cached", "--others", "--exclude-standard", "-z");
        return new CodeState(commit, status.Length > 0, HashTree(repository, files.Split('\0')));

        Task<string> QueryAsync(params string[] arguments) => GitAsync(git, limit, environment, repository, arguments);
    }

    private static string HashTree(Repository repository, string[] paths)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var path in paths.Distinct().Where(IsCode).Order(StringComparer.Ordinal))
        {
            // Git lists a separate repository inside the tree, such as a worktree or a clone, as one folder
            // with a trailing slash. Its content is not part of this repository, so it cannot be hashed
            // silently: say what it is and how to get past it.
            if (path.EndsWith('/'))
            {
                var isWorktree = File.Exists(Path.Combine(repository.Resolve(path.TrimEnd('/')), ".git"));
                throw new ToolException(
                    $"'{path}' is a Git {(isWorktree ? "worktree" : "repository")} inside the repository. "
                    + "Move it outside the repository or list it in .gitignore.",
                    failure: ToolFailure.NestedCheckout, subject: path);
            }

            // Keep hashing the link itself, but never traverse an unchecked parent.
            var parent = Path.GetDirectoryName(path);
            var directory = string.IsNullOrEmpty(parent) ? repository.Root : repository.Resolve(parent);
            var file = new FileInfo(Path.Combine(directory, Path.GetFileName(path)));
            if (file.LinkTarget is null && !file.Exists)
            {
                if (Directory.Exists(file.FullName))
                {
                    throw new ToolException($"'{path}' is a submodule, and submodules are not supported.",
                        failure: ToolFailure.Submodule, subject: path);
                }

                continue; // Deleted but still tracked: its absence already changes the hash.
            }

            var content = file.LinkTarget is { } link ? Encoding.UTF8.GetBytes(link) : File.ReadAllBytes(file.FullName);
            hash.AppendData(Encoding.UTF8.GetBytes($"{path}\0{Convert.ToHexStringLower(SHA256.HashData(content))}\n"));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    private static bool IsCode(string path)
    {
        var segments = path.Split('/');
        return path.Length > 0
            && segments[0] != "artifacts"
            && !segments[..^1].Any(folder => folder is "bin" or "obj");
    }

    private static async Task<string> GitAsync(
        string git,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string?>? environment,
        Repository repository,
        params string[] arguments)
    {
        ProcessResult result;
        try
        {
            // The settings of the repository can name another folder, a monitor or a cache, where a new file would not be
            // seen. Apart from the arguments, because errors show those and not where the repository is.
            string[] settings = ["-c", "core.fsmonitor=false", "-c", "core.untrackedCache=false", $"--work-tree={repository.Root}"];
            result = await ChildProcess.RunAsync(git, [.. settings, .. arguments], repository.Root, timeout, environment);
        }
        catch (ToolException error) when (error.InnerException is Win32Exception)
        {
            throw new ToolException(error.Message, error, ToolFailure.GitUnavailable);
        }

        // The subject is safe to show: a fixed subcommand of ours and a number, never Git's own words.
        var query = $"git {arguments.First(argument => !argument.StartsWith('-'))}";
        if (result.TimedOut)
        {
            throw new ToolException(
                $"'git {string.Join(' ', arguments)}' did not finish within {timeout.TotalSeconds:0.#} seconds.",
                failure: ToolFailure.GitTimedOut, subject: query);
        }

        return result.ExitCode == 0
            ? Encoding.UTF8.GetString(result.Output)
            : throw new ToolException(
                $"'git {string.Join(' ', arguments)}' failed: {Encoding.UTF8.GetString(result.Error).Trim()}",
                failure: ToolFailure.GitFailed, subject: $"{query} (exit code {result.ExitCode})");
    }
}
