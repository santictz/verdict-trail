using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>The files of the approved revision, read from the objects of Git and never from the index or the disk.</summary>
internal sealed class ApprovedRevision
{
    private readonly Repository _repository;
    private readonly GitRunner _git;

    private ApprovedRevision(Repository repository, GitRunner git, IReadOnlyDictionary<string, ComparedFile> files)
    {
        _repository = repository;
        _git = git;
        Files = files;
    }

    /// <summary>By <see cref="ComparedFile.Key"/>.</summary>
    public IReadOnlyDictionary<string, ComparedFile> Files { get; }

    /// <exception cref="ToolException">It is not a commit here, the current one does not start from it, or Git failed.</exception>
    public static async Task<ApprovedRevision> ReadAsync(Repository repository, GitRunner git, string revision)
    {
        var type = await git.ApprovedRunAsync(repository, "cat-file", "-t", revision);
        if (type.ExitCode != 0 || Encoding.UTF8.GetString(type.Output).Trim() != "commit")
        {
            throw new ToolException($"The approved revision is not a commit in this repository.{await HintAsync()}");
        }

        var ancestry = await git.ApprovedRunAsync(repository, "merge-base", "--is-ancestor", revision, "HEAD");
        if (ancestry.ExitCode == 1)
        {
            throw new ToolException($"HEAD does not start from the approved revision.{await HintAsync()}");
        }

        GitRunner.RequireSuccess(ancestry, "merge-base");
        var approved = new ApprovedRevision(
            repository, git, Parse(await git.ApprovedBytesAsync(repository, "ls-tree", "-r", "-z", "--full-tree", revision)));
        // Now, because the copy that needs them is made after the current suite ran.
        foreach (var link in approved.Files.Values.Where(file => file.IsLink)) TargetOf(link, await approved.ReadAsync(link));
        return approved;

        async Task<string> HintAsync()
        {
            var shallow = await git.ApprovedRunAsync(repository, "rev-parse", "--is-shallow-repository");
            return Encoding.UTF8.GetString(shallow.Output).Trim() == "true"
                ? " This clone does not have the whole history: run 'git fetch --unshallow'."
                : "";
        }
    }

    /// <summary>An ordinary or an executable file, or null.</summary>
    public ComparedFile? Find(string path) =>
        Files.TryGetValue(ComparedFile.KeyOf(Encoding.UTF8.GetBytes(path)), out var file) && !file.IsLink ? file : null;

    /// <summary>Ignoring case, because on some systems both names are the same folder.</summary>
    /// <param name="folder">With a final slash.</param>
    public bool GoesThroughALink(string folder) => Files.Values.Any(file =>
        file.IsLink && folder.StartsWith($"{file.Key}/", StringComparison.OrdinalIgnoreCase));

    public Task<byte[]> ReadAsync(ComparedFile file) => _git.ApprovedBytesAsync(_repository, "cat-file", "blob", file.Id);

    /// <exception cref="ToolException">It is not valid UTF-8, so the copy would have another one.</exception>
    public static string TargetOf(ComparedFile link, byte[] content) => SymbolicLink.TextOf(content) ?? throw new ToolException(
        $"'{PrintedPath.Of(link.Path)}' is a symbolic link of the approved revision whose target is not valid UTF-8.",
        failure: ToolFailure.NotUtf8, subject: PrintedPath.Of(link.Path));

    /// <summary>Every path that is not as approved on disk.</summary>
    public IEnumerable<TreeChange> Compare(FilesOnDisk disk) =>
        from key in Files.Keys.Union(disk.Files.Keys)
        let before = Files.GetValueOrDefault(key)
        let after = disk.Files.GetValueOrDefault(key)
        where before is null || after is null || !after.IsAsApproved(before)
        select ChangeOf(before, after);

    public static TreeChange ChangeOf(ComparedFile? before, ComparedFile? after) => new(
        before?.Mode ?? TreeChange.AbsentMode, after?.Mode ?? TreeChange.AbsentMode, (before ?? after)!.Path);

    // Each entry is "<mode> <type> <id>", a tab, the path and a NUL.
    private static Dictionary<string, ComparedFile> Parse(byte[] output)
    {
        var files = new Dictionary<string, ComparedFile>();
        var rest = output.AsSpan();
        while (!rest.IsEmpty)
        {
            var end = rest.IndexOf((byte)0);
            var tab = rest.IndexOf((byte)'\t');
            var header = tab < 0 ? [] : Encoding.ASCII.GetString(rest[..tab]).Split(' ');
            if (end < 0 || tab >= end || header.Length != 3)
            {
                throw new ToolException("'git ls-tree' gave an answer that this version cannot read.");
            }

            var path = rest[(tab + 1)..end].ToArray();
            ComparedFile.RequireSafe(path);
            if (header[1] != "blob")
            {
                throw new ToolException($"'{PrintedPath.Of(path)}' is a submodule in the approved revision, which is not supported.");
            }

            var file = new ComparedFile(path, ComparedFile.NameOf(path), header[0], header[2]);
            files[file.Key] = file;
            rest = rest[(end + 1)..];
        }

        return files;
    }
}
