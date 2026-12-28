using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// The code that a run uses. Its evidence has the hash of one state, so every reading has to see that same state. What
/// <c>check</c> can count as deleted stops a run.
/// </summary>
internal static class RunCode
{
    /// <param name="read">What reads each file. Tests stand in for it to make one go away.</param>
    /// <exception cref="ToolException">Git failed, or a file went away while it was read.</exception>
    public static async Task<CodeState> ReadStateAsync(
        Repository repository, string git = "git", IReadOnlyDictionary<string, string?>? environment = null,
        Func<string, ReadResult<byte[]>>? read = null)
    {
        var state = await CodeState.ReadAsync(repository, git, environment: environment, read: read);
        RequireWhole(state);
        return state;
    }

    /// <summary>The state that the evidence names, and the files to compare and copy.</summary>
    /// <exception cref="ToolException">They are not the same files with the same content.</exception>
    public static async Task<(CodeState State, FilesOnDisk Disk)> ReadAsync(Repository repository, string git) =>
        await WithFilesAsync(repository, git, await ReadStateAsync(repository, git, GitRunner.ForApprovedChecks));

    /// <summary>
    /// The same, also with names that are not valid UTF-8. Only for a run that compares the files with the approved revision, where
    /// each of them blocks.
    /// </summary>
    public static async Task<(CodeState State, FilesOnDisk Disk)> ReadToCompareAsync(Repository repository, string git)
    {
        var state = await CodeState.ReadWithUnreadableNamesAsync(repository, git, environment: GitRunner.ForApprovedChecks);
        RequireWhole(state);
        return await WithFilesAsync(repository, git, state);
    }

    private static async Task<(CodeState State, FilesOnDisk Disk)> WithFilesAsync(Repository repository, string git, CodeState state)
    {
        var disk = await FilesOnDisk.ReadAsync(repository, new GitRunner(git));
        RequireSame(state, disk);
        return (state, disk);
    }

    internal static void RequireWhole(CodeState state)
    {
        if (state.WentAway.Count > 0) throw CodeChange.Of(state.WentAway);
    }

    internal static void RequireSame(CodeState state, FilesOnDisk disk)
    {
        // The hash follows a folder that is now a link to another one of the repository. Git, and so the comparison, does not.
        var behindLinks = state.BehindLinks.Intersect(disk.BehindLinks).ToHashSet();
        var hashed = state.Files.Where(file => !behindLinks.Contains(file.Key)).ToDictionary();
        // One without a name cannot be opened. It always blocks, and the hash does not have it. Both readings have to see the same ones.
        var unreadable = state.UnreadableNames.DistinctBy(ComparedFile.KeyOf).ToDictionary(ComparedFile.KeyOf);
        var unnamed = disk.Files.Values.Where(file => file.Name is null).ToDictionary(file => file.Key, file => file.Path);
        byte[][] onlyInOne = [.. unreadable.Keys.Union(unnamed.Keys)
            .Where(key => unreadable.ContainsKey(key) != unnamed.ContainsKey(key)).Select(key => unreadable.GetValueOrDefault(key) ?? unnamed[key])];
        if (onlyInOne.Length > 0) throw CodeChange.Of(onlyInOne);
        var compared = disk.Files.Values.Where(file => file.Name is not null).ToDictionary(file => file.Name!, file => file.TreeHash);
        string[] different =
            [.. hashed.Keys.Union(compared.Keys).Where(path => hashed.GetValueOrDefault(path) != compared.GetValueOrDefault(path))];
        if (different.Length > 0) throw CodeChange.Of(different);
    }
}
