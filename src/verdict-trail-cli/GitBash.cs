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

    /// <summary>Only the place of a standard installation, because whatever runs there says if the shared checks passed.</summary>
    /// <param name="programs">The folder that "git --exec-path" gives, such as "Git/mingw64/libexec/git-core".</param>
    /// <returns>The full path, or null.</returns>
    public static string? Near(string programs)
    {
        var folder = new DirectoryInfo(programs);
        if (folder is not
            {
                Name: "git-core",
                Parent: { Name: "libexec", Parent: { Name: "mingw64" or "mingw32" or "clangarm64", Parent: { } installation } },
            })
        {
            return null;
        }

        var bash = Path.Combine(installation.FullName, "bin", "bash.exe");
        return File.Exists(bash) ? bash : null;
    }
}
