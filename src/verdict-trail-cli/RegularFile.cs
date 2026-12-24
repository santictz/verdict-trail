using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// Reads and writes in places where the agent's code could have left something else: a pipe that never ends, or a link to
/// a file of the person.
/// </summary>
internal static class RegularFile
{
    /// <summary>Reads the whole file, once. Who needs it again uses these same bytes.</summary>
    /// <param name="name">For the errors.</param>
    /// <exception cref="InvalidInputException">It is not a file with content, it is too long or it cannot be read.</exception>
    /// <exception cref="ToolException">Reading it took too long.</exception>
    public static async Task<byte[]> ReadAsync(string path, string name, long maxBytes, TimeSpan timeout)
    {
        // Pipes and devices have no length either.
        var file = new FileInfo(path);
        if (!file.Exists || file.Length == 0)
        {
            throw new InvalidInputException($"{name}: it is not a file with content.");
        }

        try
        {
            // Opening a pipe that nobody writes to cannot be cancelled, so it is left behind.
            return await Task.Run(() => Read(path, maxBytes)).WaitAsync(timeout)
                ?? throw new InvalidInputException($"{name}: it is longer than {maxBytes} bytes.");
        }
        catch (TimeoutException exception)
        {
            throw new ToolException($"{name}: it could not be read in time.", exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidInputException($"{name}: it cannot be read.", exception);
        }
    }

    /// <summary>Whether something is there, also a link that leads nowhere.</summary>
    public static bool IsTaken(string path) => Path.Exists(path) || new FileInfo(path).LinkTarget is not null;

    /// <summary>
    /// Written aside and then renamed, so that nobody finds half a file. A link in either place is replaced, not followed.
    /// </summary>
    public static async Task ReplaceAsync(string path, byte[] content)
    {
        var aside = $"{path}.new";
        File.Delete(aside);
        await using (var file = new FileStream(aside, FileMode.CreateNew, FileAccess.Write))
        {
            await file.WriteAsync(content);
        }

        File.Move(aside, path, overwrite: true);
    }

    // One byte more than allowed is enough to know, whatever length the file said.
    private static byte[]? Read(string path, long maxBytes)
    {
        using var file = File.OpenRead(path);
        using var content = new MemoryStream();
        var buffer = new byte[81920];
        while (file.Read(buffer) is var count and > 0)
        {
            content.Write(buffer, 0, count);
            if (content.Length > maxBytes)
            {
                return null;
            }
        }

        return content.ToArray();
    }
}
