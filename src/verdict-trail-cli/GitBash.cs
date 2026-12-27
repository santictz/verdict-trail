using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// The Bash that comes with Git for Windows. Its installer does not add it to the PATH, where "bash" can be the one of WSL.
/// </summary>
internal static class GitBash
{
    /// <exception cref="ToolException">The Git in use does not come with Bash.</exception>
    public static async Task<string> FindAsync(GitRunner git, string folder) =>
        Near(await git.TextAsync(folder, "--exec-path"))
        ?? throw new ToolException("The Bash of Git for Windows was not found next to Git, and the shared checks need it. Nothing was started.");

    /// <param name="programs">The folder that "git --exec-path" gives, such as "Git/mingw64/libexec/git-core".</param>
    /// <returns>The full path, or null.</returns>
    public static string? Near(string programs)
    {
        for (var folder = new DirectoryInfo(programs); folder is not null; folder = folder.Parent)
        {
            var bash = Path.Combine(folder.FullName, "bin", "bash.exe");
            if (File.Exists(bash)) return bash;
        }

        return null;
    }
}
