using System.Security.Cryptography;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// The files of a recording, read once. Nothing in the folder is followed or left unread: a link, a pipe or a file that is
/// not listed stops the playback.
/// </summary>
internal sealed class RecordingFolder(string folder)
{
    private const int MaxBytes = 1024 * 1024;

    private static readonly string NoContent = Convert.ToHexStringLower(SHA256.HashData([]));

    // Only something that is not a file can take this long.
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

    /// <exception cref="InvalidInputException">The option does not name a folder of the repository.</exception>
    public static RecordingFolder Find(Repository repository, Options options)
    {
        const string name = "--recording";
        var folder = repository.Resolve(options.RequiredIn(repository, name));
        return Directory.Exists(folder)
            ? new RecordingFolder(folder)
            : throw new InvalidInputException($"{name}: the folder does not exist.");
    }

    /// <exception cref="InvalidInputException">There is no list that this version can read.</exception>
    public async Task<Recording> ReadListAsync()
    {
        try
        {
            return Recording.Parse(await ReadAsync(Recording.FileName));
        }
        catch (ToolException exception)
        {
            throw new InvalidInputException(exception.Message, exception);
        }
    }

    /// <returns>The content of each listed file, by its path.</returns>
    /// <exception cref="ToolException">The folder does not have exactly the listed files.</exception>
    public async Task<IReadOnlyDictionary<string, byte[]>> ReadFilesAsync(Recording recording)
    {
        var listed = recording.Files.Select(file => file.Path).ToHashSet();
        string[] found;
        try
        {
            found = [.. FindFiles(new DirectoryInfo(folder), "")];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException("The recording has a folder that cannot be listed.", exception);
        }

        if (found.Where(path => path != Recording.FileName).FirstOrDefault(path => !listed.Contains(path)) is { } other)
        {
            throw new ToolException($"{RecordedText.Visible(other)}: it is not in the list.");
        }

        if (listed.Except(found).FirstOrDefault() is { } missing)
        {
            throw new ToolException($"{missing}: it is missing, or it is not a file.");
        }

        var files = new Dictionary<string, byte[]>();
        foreach (var file in recording.Files)
        {
            files.Add(file.Path, await ReadAsync(file.Path));
            if (file.Sha256 == NoContent) await RequireFileAsync(file.Path);
        }

        return files;
    }

    // Empty folders are not reported, because Git does not keep them either.
    private static IEnumerable<string> FindFiles(DirectoryInfo directory, string prefix)
    {
        foreach (var entry in directory.EnumerateFileSystemInfos().OrderBy(entry => entry.Name, StringComparer.Ordinal))
        {
            var path = prefix + entry.Name;
            if (entry.LinkTarget is not null || entry.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                throw new ToolException($"{RecordedText.Visible(path)}: it is a link.");
            }

            if (entry is not DirectoryInfo inner)
            {
                yield return path;
                continue;
            }

            foreach (var file in FindFiles(inner, $"{path}/")) yield return file;
        }
    }

    private async Task<byte[]> ReadAsync(string path)
    {
        var full = Path.Combine(folder, path);
        try
        {
            var file = new FileInfo(full);
            if (!file.Exists || file.LinkTarget is not null)
            {
                throw new ToolException($"{path}: it is missing, or it is not a file.");
            }

            // Pipes have no length either, and opening one can wait forever. Without content, only the list can say if it is right.
            return file.Length == 0 ? [] : await RegularFile.ReadAsync(full, path, MaxBytes, ReadTimeout);
        }
        catch (Exception exception) when (exception is InvalidInputException or IOException or UnauthorizedAccessException)
        {
            throw new ToolException(
                exception is InvalidInputException ? exception.Message : $"{path}: it cannot be read.", exception);
        }
    }

    // For a file that the list says is empty. Opening a pipe that nobody writes to waits, and no pipe can go back to its start.
    private async Task RequireFileAsync(string path)
    {
        try
        {
            var isFile = await TimeLimit.RunAsync(() =>
            {
                using var file = File.OpenRead(Path.Combine(folder, path));
                return file.CanSeek;
            }, ReadTimeout);
            if (isFile) return;
        }
        catch (Exception exception) when (exception is TimeoutException or IOException or UnauthorizedAccessException)
        {
            // Reported below.
        }

        throw new ToolException($"{path}: it is not a file.");
    }
}
