using System.Globalization;
using System.Security.Cryptography;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>A folder that belongs to a single run, so evidence from another run can never be picked up.</summary>
internal sealed record RunDirectory(string RunId, DateTimeOffset CreatedAtUtc, string FullPath)
{
    public static RunDirectory Create(Repository repository)
    {
        var (id, now) = NewId();
        return Create(repository, id, now);
    }

    public static (string Id, DateTimeOffset CreatedAtUtc) NewId()
    {
        var now = DateTimeOffset.UtcNow;
        var timestamp = now.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        return ($"{timestamp}-{RandomNumberGenerator.GetHexString(8, lowercase: true)}", now);
    }

    public static RunDirectory Create(Repository repository, string runId, DateTimeOffset createdAtUtc)
    {
        var path = Path.Combine(repository.Root, "artifacts", "runs", runId);
        if (Path.Exists(path))
        {
            throw new ToolException($"Run directory '{path}' already exists.");
        }

        Directory.CreateDirectory(path);
        return new RunDirectory(runId, createdAtUtc, path);
    }

    public async Task SaveAsync(Evidence evidence, Specification specification)
    {
        await System.IO.File.WriteAllTextAsync(File("evidence.json"), evidence.ToJson());
        await System.IO.File.WriteAllTextAsync(File("report.md"), MarkdownReport.Render(evidence, specification));
    }

    /// <param name="summaryFile">Any path the caller chose, such as the GitHub step summary, or null to do nothing.</param>
    public async Task AppendReportAsync(string? summaryFile)
    {
        if (summaryFile is null)
        {
            return;
        }

        try
        {
            await System.IO.File.AppendAllTextAsync(summaryFile, await System.IO.File.ReadAllTextAsync(File("report.md")));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"Could not write the summary file: {exception.Message}", exception);
        }
    }

    public string File(string name) => Path.Combine(FullPath, name);
}
