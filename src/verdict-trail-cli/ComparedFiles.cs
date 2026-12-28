using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>One file of the approved revision or of the disk.</summary>
/// <param name="Path">The bytes that Git gave.</param>
/// <param name="Name">The same path as text, or null when it is not valid UTF-8 and this program cannot open it.</param>
/// <param name="Id">The one that Git gives to the content. Empty when it could not be read, so it equals no other.</param>
/// <param name="OriginalId">
/// The id that the content had before <see cref="ConvertedText">Git converted</see> its line endings, or null when it is not converted.
/// </param>
/// <param name="TreeHash">Of the same bytes as the id, as the hash of the code has it. Null when it was not read from the disk.</param>
internal sealed record ComparedFile(
    byte[] Path, string? Name, string Mode, string Id, string? OriginalId = null, string? TreeHash = null)
{
    public const string LinkMode = "120000";
    public const string ExecutableMode = "100755";

    /// <summary>Different paths never give the same key, which decoding them as UTF-8 could do.</summary>
    public string Key => KeyOf(Path);

    public bool IsLink => Mode == LinkMode;

    public static string KeyOf(byte[] path) => Encoding.Latin1.GetString(path);

    public static string? NameOf(byte[] path) => SymbolicLink.TextOf(path);

    /// <exception cref="ToolException">In a copy, the path would be out of it or would be read by Git.</exception>
    public static void RequireSafe(byte[] path)
    {
        if (KeyOf(path).Split('/').Any(name => name is "" or "." or ".." || name.Equals(".git", StringComparison.OrdinalIgnoreCase)))
        {
            throw new ToolException($"The path '{PrintedPath.Of(path)}' cannot be compared.");
        }
    }

    /// <summary>Whether both have the same bytes and mode.</summary>
    public bool IsSameAs(ComparedFile other) => Mode == other.Mode && Id == other.Id && Id.Length > 0;

    /// <summary>Whether this file of the disk is an approved one, also with the line endings that Git for Windows writes.</summary>
    public bool IsAsApproved(ComparedFile approved) =>
        IsSameAs(approved with { Mode = ModeOnDisk(approved.Mode) })
        || (Mode == ModeOnDisk(approved.Mode) && !IsLink && OriginalId == approved.Id);

    // Windows has no permission to execute, so nobody can read it there.
    private static string ModeOnDisk(string mode) =>
        OperatingSystem.IsWindows() && mode == ExecutableMode ? TreeChange.RegularFileMode : mode;
}

/// <summary>The files that Git shows on disk: tracked wherever they are, and new ones that are not ignored.</summary>
internal sealed class FilesOnDisk
{
    private readonly string _root;

    private FilesOnDisk(string root, IReadOnlyDictionary<string, ComparedFile> files, IReadOnlyList<string> behindLinks)
    {
        _root = root;
        Files = files;
        BehindLinks = behindLinks;
    }

    /// <summary>By <see cref="ComparedFile.Key"/>.</summary>
    public IReadOnlyDictionary<string, ComparedFile> Files { get; }

    /// <summary>Paths that Git lists in a folder that is now a link. They are not in <see cref="Files"/>.</summary>
    public IReadOnlyList<string> BehindLinks { get; }

    /// <exception cref="ToolException">Git failed, or a path cannot be compared.</exception>
    public static async Task<FilesOnDisk> ReadAsync(
        Repository repository, GitRunner git, Func<string, ReadResult<byte[]>>? read = null)
    {
        var files = new Dictionary<string, ComparedFile>();
        var links = new Dictionary<string, bool>();
        var behindLinks = new List<string>();
        var output = await git.ApprovedBytesAsync(repository, "ls-files", "--cached", "--others", "--exclude-standard", "-z");
        foreach (var path in SplitPaths(output))
        {
            if (path[^1] == (byte)'/')
            {
                throw new ToolException($"'{PrintedPath.Of(path)}' is a Git repository inside this one, which is not supported.");
            }

            ComparedFile.RequireSafe(path);
            if (Read(repository.Root, path, links, read) is { } file)
            {
                files[file.Key] = file;
            }
            else if (ComparedFile.NameOf(path) is { } name && IsBehindALink(repository.Root, name, links))
            {
                behindLinks.Add(name);
            }
        }

        return new FilesOnDisk(repository.Root, files, behindLinks);
    }

    /// <summary>The paths of the files that are new, changed or gone in another moment of the same disk.</summary>
    public IEnumerable<byte[]> PathsChangedIn(FilesOnDisk other) =>
        from key in Files.Keys.Union(other.Files.Keys)
        let before = Files.GetValueOrDefault(key)
        let after = other.Files.GetValueOrDefault(key)
        // Nobody could read either of the two, so there is nothing to compare.
        where before is null || after is null || !(after.IsSameAs(before) || (after.Id.Length == 0 && before.Id.Length == 0))
        select (before ?? after)!.Path;

    /// <summary>Copies one file to the same path in another folder, with what was compared and nothing else.</summary>
    /// <exception cref="ToolException">The file is not the one that was compared.</exception>
    public void CopyTo(string folder, ComparedFile file)
    {
        var source = Path.Combine(_root, file.Name!);
        var target = Path.Combine(folder, file.Name!);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (file.IsLink)
        {
            File.CreateSymbolicLink(target, TargetOf(_root, source) ?? throw CodeChange.Of(file.Path));
        }
        else
        {
            if (!ExistingFile.Copy(source, target)) throw CodeChange.Of(file.Path);
            SetMode(target, file.Mode);
        }

        if (Read(folder, file.Path, []) is not { } copied || !copied.IsSameAs(file))
        {
            throw CodeChange.Of(file.Path);
        }
    }

    public static void SetMode(string path, string mode)
    {
        if (!OperatingSystem.IsWindows())
        {
            const UnixFileMode ordinary = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            File.SetUnixFileMode(path, mode == ComparedFile.ExecutableMode ? ordinary | UnixFileMode.UserExecute : ordinary);
        }
    }

    internal static IEnumerable<byte[]> SplitPaths(byte[] output)
    {
        var start = 0;
        for (var end = 0; end < output.Length; end++)
        {
            if (output[end] != 0) continue;
            if (end > start) yield return output[start..end];
            start = end + 1;
        }
    }

    /// <param name="links">Folders already looked at, and whether they are links.</param>
    /// <exception cref="ToolException">It went away while it was read.</exception>
    /// <returns>Null when the file is not there. For Git, neither is one behind a folder that is now a link.</returns>
    private static ComparedFile? Read(
        string root, byte[] path, Dictionary<string, bool> links, Func<string, ReadResult<byte[]>>? read = null)
    {
        // It cannot be opened, so nobody knows if it is the approved one. It always counts as a change.
        if (ComparedFile.NameOf(path) is not { } name)
        {
            return new ComparedFile(path, Name: null, TreeChange.RegularFileMode, Id: "");
        }

        if (IsBehindALink(root, name, links)) return null;

        var file = new FileInfo(Path.Combine(root, name));
        if (TargetOf(root, file.FullName) is { } target)
        {
            var link = Encoding.UTF8.GetBytes(target);
            return new ComparedFile(path, name, ComparedFile.LinkMode, IdOf(new MemoryStream(link)), TreeHash: CodeState.HashOfLink(target));
        }

        if (!file.Exists)
        {
            return Directory.Exists(file.FullName)
                ? throw new ToolException($"'{PrintedPath.Of(path)}' is a submodule or a folder in the place of a file, which is not supported.")
                : null;
        }

        // Read once, so that everything said about the file is of the same bytes.
        // It was there in the line above, so this is not one that was deleted before.
        var content = (read ?? ExistingFile.Read)(file.FullName).OrDeleted() ?? throw CodeChange.Of(path);

        var (id, originalId) = IdsOf(new MemoryStream(content));
        var isExecutable = !OperatingSystem.IsWindows() && file.UnixFileMode.HasFlag(UnixFileMode.UserExecute);
        return new ComparedFile(
            path, name, isExecutable ? ComparedFile.ExecutableMode : TreeChange.RegularFileMode, id, originalId, CodeState.HashOfFile(content));
    }

    // The hash of the code already asked for it, so this stops only when the link changed since then.
    private static string? TargetOf(string root, string path)
    {
        try
        {
            return SymbolicLink.TargetOf(path);
        }
        catch (UnreadableLinkException error)
        {
            throw CodeState.Unreadable(new Repository(root), error);
        }
    }

    private static bool IsBehindALink(string root, string name, Dictionary<string, bool> links)
    {
        for (var slash = name.IndexOf('/'); slash >= 0; slash = name.IndexOf('/', slash + 1))
        {
            var parent = name[..slash];
            if (!links.TryGetValue(parent, out var isLink))
            {
                links[parent] = isLink = new FileInfo(Path.Combine(root, parent)).LinkTarget is not null;
            }

            if (isLink) return true;
        }

        return false;
    }

    /// <summary>The id of the content as it is, and the one before its line endings were converted, if they were.</summary>
    internal static (string Id, string? OriginalId) IdsOf(Stream content)
    {
        var id = IdOf(content);
        content.Position = 0;
        if (!ConvertedText.IsConverted(content, out var length)) return (id, null);

        content.Position = 0;
        return (id, HashOf(length, hash => ConvertedText.AppendOriginal(hash, content)));
    }

    // As "git hash-object --no-filters". Git chose SHA-1, and only full SHA-1 revisions can be approved.
    private static string IdOf(Stream content) => HashOf(content.Length, hash =>
    {
        var buffer = new byte[81920];
        while (content.Read(buffer) is var count and > 0) hash.AppendData(buffer, 0, count);
    });

    private static string HashOf(long length, Action<IncrementalHash> append)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        hash.AppendData(Encoding.ASCII.GetBytes($"blob {length}\0"));
        append(hash);
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}
