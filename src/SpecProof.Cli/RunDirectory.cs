using System.Globalization;
using System.Security.Cryptography;

namespace SpecProof.Cli;

/// <summary>A folder that belongs to a single run, so evidence from another run can never be picked up.</summary>
internal sealed record RunDirectory(string RunId, DateTimeOffset CreatedAtUtc, string FullPath)
{
    public static RunDirectory Create(Repository repository)
    {
        var now = DateTimeOffset.UtcNow;
        var timestamp = now.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        return Create(repository, $"{timestamp}-{RandomNumberGenerator.GetHexString(8, lowercase: true)}", now);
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

    public string File(string name) => Path.Combine(FullPath, name);
}
