using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// A copy of a bundle that the agent's code can still change, in a temporary folder of its own. Nothing reads the original
/// again. Disposing deletes the copy.
/// </summary>
internal sealed class HandedInBundle : IDisposable
{
    private readonly string _folder = RealPath.Of(Directory.CreateTempSubdirectory("verdict-trail-hook-").FullName);

    private HandedInBundle() => File = Path.Combine(_folder, "candidate.bundle");

    public string File { get; }

    /// <param name="original">Something exists there. A link is resolved here, so that no caller has to.</param>
    /// <exception cref="InvalidInputException">It is not a file with content.</exception>
    /// <exception cref="ToolException">It could not be copied.</exception>
    public static async Task<HandedInBundle> CopyAsync(string original, TimeSpan timeout)
    {
        var bundle = new HandedInBundle();
        try
        {
            await bundle.CopyFromAsync(RealPath.Of(original), timeout);
            return bundle;
        }
        catch
        {
            bundle.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A copy left in the temporary folder does not change what was verified.
        }
    }

    private async Task CopyFromAsync(string original, TimeSpan timeout)
    {
        // Pipes and devices have no length either.
        var file = new FileInfo(original);
        if (!file.Exists || file.Length == 0)
        {
            throw new InvalidInputException("--bundle: it is not a file with content.");
        }

        try
        {
            // Opening a pipe that nobody writes to cannot be cancelled, so it is left behind.
            await Task.Run(() => System.IO.File.Copy(original, File)).WaitAsync(timeout);
        }
        catch (TimeoutException exception)
        {
            throw new ToolException("--bundle: the copy did not finish in time.", exception);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException("--bundle: the file cannot be copied.", exception);
        }
    }

    /// <returns>The only head of the bundle.</returns>
    /// <exception cref="InvalidInputException">It is not a bundle with one commit.</exception>
    /// <exception cref="ToolException">It could not be read.</exception>
    public async Task<string> ReadCandidateAsync(GitRunner git)
    {
        // Inside a repository, Git would read the configuration of that one.
        if (AttemptsFolder.IsInRepository(_folder))
        {
            throw new ToolException("The temporary folder must be outside any Git repository.");
        }

        var result = await git.RunAsync(_folder, "bundle", "list-heads", File);
        if (result is { TimedOut: false, ExitCode: not 0 })
        {
            throw new InvalidInputException("--bundle: Git cannot read it as a bundle.");
        }

        GitRunner.RequireSuccess(result, "bundle list-heads");
        var heads = Encoding.UTF8.GetString(result.Output).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return heads is [var head] && head.Split(' ')[0] is var revision && AgentScope.IsRevision(revision)
            ? revision
            : throw new InvalidInputException("--bundle: it must have exactly one commit as its head.");
    }
}
