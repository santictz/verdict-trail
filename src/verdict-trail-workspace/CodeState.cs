using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;

namespace VerdictTrail.Workspace;

/// <summary>Identifies the code in the working tree, committed or not.</summary>
/// <param name="TreeSha256">
/// SHA-256 over a line with the version of this format and one line per file, in ordinal path order: the path, a NUL, what
/// <see cref="HashOfFile"/> or <see cref="HashOfLink"/> gives and a line feed. It covers every file that Git does not ignore,
/// tracked or not, wherever it is (ADR-016, ADR-019).
/// </param>
internal sealed record CodeState(string Commit, bool WorkingTreeDirty, string TreeSha256)
{
    /// <summary>Lists every change, whatever the settings of the repository say. The only place that writes this command.</summary>
    public static readonly string[] StatusArguments =
        ["status", "--porcelain", "--untracked-files=all", "--ignore-submodules=none"];

    // After the first NUL, a line of the format without a version has a SHA-256, so no old hash is equal to a new one.
    private const string Version = "verdict-trail-tree\u00002\n";

    /// <summary>The hash of each file or link, by its path. The hash of the tree already says whether they are the same.</summary>
    public IReadOnlyDictionary<string, string> Files { get; private init; } = new Dictionary<string, string>();

    /// <summary>
    /// Files that were there and went away before they were read. The hash counts them as deleted, which is true at that moment.
    /// </summary>
    public IReadOnlyList<string> WentAway { get; init; } = [];

    /// <summary>Paths in a folder that is now a link to another one of the repository, there or not.</summary>
    public IReadOnlyList<string> BehindLinks { get; private init; } = [];

    /// <summary>Names that are not valid UTF-8, as the bytes that Git gives. The hash does not have them.</summary>
    public IReadOnlyList<byte[]> UnreadableNames { get; private init; } = [];

    /// <param name="git">The Git executable. Tests stand in for it to make Git fail.</param>
    /// <param name="timeout">How long each Git query may take. Defaults to 30 seconds.</param>
    /// <param name="environment">Variables to set or remove for Git, besides its own, which are never inherited.</param>
    public static async Task<CodeState> ReadAsync(
        Repository repository,
        string git = "git",
        TimeSpan? timeout = null,
        IReadOnlyDictionary<string, string?>? environment = null,
        Func<string, ReadResult<byte[]>>? read = null)
    {
        var state = await ReadWithUnreadableNamesAsync(repository, git, timeout, environment, read);
        return state.UnreadableNames.Count == 0
            ? state
            : throw NotUtf8(PrintedPath.Of(state.UnreadableNames[0]), "has a name that is not valid UTF-8");
    }

    /// <summary>For a caller that blocks because of each of <see cref="UnreadableNames"/>. Any other would not see a change in them.</summary>
    public static async Task<CodeState> ReadWithUnreadableNamesAsync(
        Repository repository,
        string git = "git",
        TimeSpan? timeout = null,
        IReadOnlyDictionary<string, string?>? environment = null,
        Func<string, ReadResult<byte[]>>? read = null)
    {
        var queries = new RepositoryGit(repository, git, timeout, environment);
        var commit = await queries.HeadAsync();
        var status = await queries.QueryAsync(["--no-optional-locks", .. StatusArguments]);
        var paths = await queries.PathsAsync("ls-files", "--cached", "--others", "--exclude-standard", "-z");
        var names = paths.Select(path => (Path: path, Name: SymbolicLink.TextOf(path))).ToArray();
        var (files, wentAway, behindLinks) = HashFiles(repository, [.. names.Select(path => path.Name).OfType<string>()], read);
        return new CodeState(commit, status.Length > 0, HashTree(files))
        {
            Files = files, WentAway = wentAway, BehindLinks = behindLinks,
            UnreadableNames = [.. names.Where(path => path.Name is null).Select(path => path.Path)],
        };
    }

    /// <param name="path">Escaped already.</param>
    internal static ToolException NotUtf8(string path, string problem) => new(
        $"'{path}' {problem}. Rename or replace it, and stage the change if Git follows it.", failure: ToolFailure.NotUtf8, subject: path);

    /// <summary>The files that are new, changed or gone in another state of the same repository.</summary>
    public IEnumerable<string> PathsChangedIn(CodeState other) =>
        Files.Keys.Union(other.Files.Keys).Where(path => Files.GetValueOrDefault(path) != other.Files.GetValueOrDefault(path));

    public bool Equals(CodeState? other) => other is not null
        && (Commit, WorkingTreeDirty, TreeSha256) == (other.Commit, other.WorkingTreeDirty, other.TreeSha256);

    public override int GetHashCode() => (Commit, WorkingTreeDirty, TreeSha256).GetHashCode();

    internal static (Dictionary<string, string> Files, List<string> WentAway, List<string> BehindLinks) HashFiles(
        Repository repository, string[] paths, Func<string, ReadResult<byte[]>>? read = null)
    {
        try
        {
            return ReadFiles(repository, paths, read);
        }
        catch (UnreadableLinkException error)
        {
            throw Unreadable(repository, error);
        }
    }

    /// <summary>Names the link and not its target.</summary>
    internal static ToolException Unreadable(Repository repository, UnreadableLinkException error)
    {
        var path = PrintedPath.Of(Encoding.UTF8.GetBytes(repository.ToRelative(error.Path)));
        return error.IsNotUtf8
            ? NotUtf8(path, "is a symbolic link whose target is not valid UTF-8")
            : new ToolException($"'{path}' is a symbolic link that cannot be read.", error);
    }

    private static (Dictionary<string, string> Files, List<string> WentAway, List<string> BehindLinks) ReadFiles(
        Repository repository, string[] paths, Func<string, ReadResult<byte[]>>? read)
    {
        read ??= ExistingFile.Read;
        var files = new Dictionary<string, string>();
        List<string> wentAway = [], behindLinks = [];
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
            var directory = string.IsNullOrEmpty(parent) ? repository.Root : repository.Follow(parent);
            if (!string.IsNullOrEmpty(parent) && directory != Path.Combine(repository.Root, parent)) behindLinks.Add(path);
            var file = new FileInfo(Path.Combine(directory, Path.GetFileName(path)));
            var link = SymbolicLink.TargetOf(file.FullName);
            if (link is null && !file.Exists)
            {
                if (Directory.Exists(file.FullName))
                {
                    throw new ToolException($"'{path}' is a submodule, and submodules are not supported.",
                        failure: ToolFailure.Submodule, subject: path);
                }

                continue; // Deleted but still tracked: its absence already changes the hash.
            }

            if (link is not null) files[path] = HashOfLink(link);
            else if (read(file.FullName).OrDeleted() is { } content) files[path] = HashOfFile(content);
            else wentAway.Add(path);
        }

        return (files, wentAway, behindLinks);
    }

    internal static string HashOfFile(byte[] content) => Convert.ToHexStringLower(SHA256.HashData(content));

    /// <summary>The mark is not hexadecimal, so no file has the hash of a link, whatever its content is.</summary>
    internal static string HashOfLink(string target) => $"link {HashOfFile(Encoding.UTF8.GetBytes(target))}";

    private static string HashTree(Dictionary<string, string> files)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes(Version));
        foreach (var (path, sha256) in files.OrderBy(file => file.Key, StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes($"{path}\0{sha256}\n"));
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
