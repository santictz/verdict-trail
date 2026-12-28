using System.Security.Cryptography;
using System.Text;

namespace VerdictTrail.Workspace;

/// <summary>Identifies the code in the working tree, committed or not.</summary>
/// <param name="TreeSha256">
/// SHA-256 over one line per file, in ordinal path order: the path, a NUL, the SHA-256 of its content and a
/// line feed. It covers every file that Git does not ignore, tracked or not, wherever it is (ADR-016).
/// </param>
internal sealed record CodeState(string Commit, bool WorkingTreeDirty, string TreeSha256)
{
    /// <summary>Lists every change, whatever the settings of the repository say. The only place that writes this command.</summary>
    public static readonly string[] StatusArguments =
        ["status", "--porcelain", "--untracked-files=all", "--ignore-submodules=none"];

    /// <summary>The SHA-256 of each file, by its path. The hash of the tree already says whether they are the same.</summary>
    private IReadOnlyDictionary<string, string> Files { get; init; } = new Dictionary<string, string>();

    /// <param name="git">The Git executable. Tests stand in for it to make Git fail.</param>
    /// <param name="timeout">How long each Git query may take. Defaults to 30 seconds.</param>
    /// <param name="environment">Variables to set or remove for Git, besides its own, which are never inherited.</param>
    public static async Task<CodeState> ReadAsync(
        Repository repository,
        string git = "git",
        TimeSpan? timeout = null,
        IReadOnlyDictionary<string, string?>? environment = null)
    {
        var queries = new RepositoryGit(repository, git, timeout, environment);
        var commit = await queries.HeadAsync();
        var status = await queries.QueryAsync(["--no-optional-locks", .. StatusArguments]);
        var paths = await queries.QueryAsync("ls-files", "--cached", "--others", "--exclude-standard", "-z");
        var files = HashFiles(repository, paths.Split('\0', StringSplitOptions.RemoveEmptyEntries));
        return new CodeState(commit, status.Length > 0, HashTree(files)) { Files = files };
    }

    /// <summary>The files that are new, changed or gone in another state of the same repository.</summary>
    public IEnumerable<string> PathsChangedIn(CodeState other) =>
        Files.Keys.Union(other.Files.Keys).Where(path => Files.GetValueOrDefault(path) != other.Files.GetValueOrDefault(path));

    public bool Equals(CodeState? other) => other is not null
        && (Commit, WorkingTreeDirty, TreeSha256) == (other.Commit, other.WorkingTreeDirty, other.TreeSha256);

    public override int GetHashCode() => (Commit, WorkingTreeDirty, TreeSha256).GetHashCode();

    internal static Dictionary<string, string> HashFiles(Repository repository, string[] paths)
    {
        var files = new Dictionary<string, string>();
        foreach (var path in paths.Distinct())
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

            var content = file.LinkTarget is { } link ? Encoding.UTF8.GetBytes(link) : ExistingFile.Read(file.FullName);
            if (content is null) continue; // Deleted since the question above, which is the same.
            files[path] = Convert.ToHexStringLower(SHA256.HashData(content));
        }

        return files;
    }

    private static string HashTree(Dictionary<string, string> files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (path, sha256) in files.OrderBy(file => file.Key, StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes($"{path}\0{sha256}\n"));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
