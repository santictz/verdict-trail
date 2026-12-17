using System.Security.Cryptography;
using System.Text;

namespace SpecProof.Cli;

/// <summary>Identifies the code in the working tree, including changes that are not committed.</summary>
/// <param name="DiffSha256">Covers tracked changes and the content of untracked files. Null when the tree is clean.</param>
internal sealed record CodeState(string Commit, string? DiffSha256)
{
    private static readonly TimeSpan GitTimeout = TimeSpan.FromSeconds(30);

    public static async Task<CodeState> ReadAsync(Repository repository)
    {
        var commit = Encoding.UTF8.GetString(await GitAsync(repository, "rev-parse", "HEAD")).Trim();
        var diff = await GitAsync(repository, "diff", "HEAD", "--binary", "--no-color", "--no-ext-diff");
        var untracked = Encoding.UTF8
            .GetString(await GitAsync(repository, "ls-files", "--others", "--exclude-standard", "-z"))
            .Split('\0', StringSplitOptions.RemoveEmptyEntries);

        if (diff.Length == 0 && untracked.Length == 0)
        {
            return new CodeState(commit, DiffSha256: null);
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(diff);
        foreach (var path in untracked.Order(StringComparer.Ordinal))
        {
            var content = await File.ReadAllBytesAsync(Path.Combine(repository.Root, path));
            hash.AppendData(Encoding.UTF8.GetBytes($"\0{path}\0"));
            hash.AppendData(SHA256.HashData(content));
        }

        return new CodeState(commit, Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    private static async Task<byte[]> GitAsync(Repository repository, params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("git", arguments, repository.Root, GitTimeout);
        return result.ExitCode == 0
            ? result.Output
            : throw new ToolException($"'git {arguments[0]}' failed: {Encoding.UTF8.GetString(result.Error).Trim()}");
    }
}
