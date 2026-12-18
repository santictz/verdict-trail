using VerdictTrail.Core;

namespace VerdictTrail.Workspace;

public sealed class Repository(string root)
{
    private const int MaxFileMebibytes = 20;

    public string Root { get; } = root;

    public static Repository Find(string startDirectory)
    {
        for (var directory = new DirectoryInfo(startDirectory); directory is not null; directory = directory.Parent)
        {
            // In a Git worktree, .git is a file instead of a directory.
            if (Path.Exists(Path.Combine(directory.FullName, ".git")))
            {
                return new Repository(directory.FullName);
            }
        }

        throw new ToolException($"'{startDirectory}' is not inside a Git repository.");
    }

    /// <summary>Turns a repository-relative path into a full one, refusing paths that could leave the repository.</summary>
    public string Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)
            || Path.IsPathRooted(relativePath)
            || relativePath.Split('/', '\\').Contains(".."))
        {
            throw new InvalidInputException(
                $"'{relativePath}' must be relative to the repository root and must not contain '..'.");
        }

        return Path.Combine(Root, relativePath);
    }

    public string ToRelative(string fullPath) => Path.GetRelativePath(Root, fullPath).Replace('\\', '/');

    public SourceFile Read(string relativePath) =>
        ReadIfExists(relativePath) ?? throw new InvalidInputException($"File '{relativePath}' does not exist.");

    public SourceFile? ReadIfExists(string relativePath)
    {
        var file = new FileInfo(Resolve(relativePath));
        if (!file.Exists)
        {
            return null;
        }

        return file.Length <= MaxFileMebibytes * 1024 * 1024
            ? new SourceFile(relativePath, File.ReadAllBytes(file.FullName))
            : throw new InvalidInputException($"File '{relativePath}' is larger than {MaxFileMebibytes} MiB.");
    }
}
