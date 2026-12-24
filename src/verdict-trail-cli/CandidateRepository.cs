using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// The objects of a bundle, read into an empty repository in the temporary folder and checked. Disposing deletes it.
/// </summary>
internal sealed class CandidateRepository : IDisposable
{
    private readonly GitRunner _git;
    private readonly string _folder;
    private readonly string _repository;
    private readonly string _approved;
    private readonly string _candidate;

    private CandidateRepository(GitRunner git, string approved, string candidate)
    {
        _git = git;
        _approved = approved;
        _candidate = candidate;
        _folder = Directory.CreateTempSubdirectory("verdict-trail-guard-").FullName;
        _repository = Path.Combine(_folder, "repository.git");
    }

    /// <exception cref="ToolException">The bundle cannot be trusted to hold both commits, or Git failed.</exception>
    public static async Task<CandidateRepository> OpenAsync(
        GitRunner git, string bundle, string approved, string candidate)
    {
        var opened = new CandidateRepository(git, approved, candidate);
        try
        {
            await opened.ReadAsync(bundle);
            return opened;
        }
        catch (Exception exception)
        {
            opened.Dispose();
            if (exception is IOException or UnauthorizedAccessException)
            {
                throw new ToolException($"The bundle could not be read: {exception.Message}", exception);
            }

            throw;
        }
    }

    /// <summary>Every path that differs between the two complete trees.</summary>
    public async Task<IReadOnlyList<TreeChange>> CompareAsync() => Parse(await _git.BytesAsync(
        _repository, "diff-tree", "-r", "--no-renames", "--raw", "-z", _approved, _candidate));

    /// <summary>Creates a checkout of the candidate, from these same objects, that has no link to this repository.</summary>
    /// <exception cref="ToolException">The files on disk would not be exactly those of the candidate.</exception>
    public async Task CheckOutAsync(string folder)
    {
        // Asked to Git, because on some systems two such files leave only one and a clean "git status". With "-t" it
        // lists the folders too.
        var paths = Encoding.UTF8.GetString(
            await _git.BytesAsync(_repository, "ls-tree", "-r", "-t", "-z", "--name-only", _candidate));
        if (paths.Split('\0').GroupBy(path => path.Normalize(), StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
        {
            throw new ToolException("Two paths of the candidate differ only in case or in how an accent is written.");
        }

        Directory.CreateDirectory(folder);
        await _git.BytesAsync(folder, "init", "--quiet", "--template=");
        await _git.BytesAsync(folder, "fetch", "--quiet", "--no-tags", "--no-auto-gc", _repository, _candidate);
        await _git.BytesAsync(folder, "checkout", "--quiet", "--detach", _candidate);
        await _git.RequireCheckoutAtAsync(folder, _candidate);
    }

    public void Dispose()
    {
        // Git marks its objects as read-only, and Windows refuses to delete those.
        foreach (var file in new DirectoryInfo(_folder).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            file.Attributes = FileAttributes.Normal;
        }

        Directory.Delete(_folder, recursive: true);
    }

    private async Task ReadAsync(string bundle)
    {
        // A copy, so that the file cannot change between two commands.
        var copy = Path.Combine(_folder, "candidate.bundle");
        File.Copy(bundle, copy);
        await _git.BytesAsync(_folder, "init", "--quiet", "--bare", "--template=", _repository);

        // Not "git fetch", which follows a text file that points to a repository.
        await _git.BytesAsync(_repository, "bundle", "unbundle", copy);
        await RequireCommitAsync(_approved, "approved revision");
        await RequireCommitAsync(_candidate, "candidate");
        await _git.BytesAsync(_repository, "fsck", "--strict", "--no-dangling", "--no-progress", _approved, _candidate);

        var ancestry = await _git.RunAsync(_repository, "merge-base", "--is-ancestor", _approved, _candidate);
        if (ancestry.ExitCode == 1)
        {
            throw new ToolException("The candidate does not start from the approved revision.");
        }

        GitRunner.RequireSuccess(ancestry, "merge-base");
    }

    private async Task RequireCommitAsync(string revision, string name)
    {
        var type = await _git.RunAsync(_repository, "cat-file", "-t", revision);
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
}
