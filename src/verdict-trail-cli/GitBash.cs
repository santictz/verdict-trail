using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// The Bash that comes with Git for Windows. Its installer does not add it to the PATH, where "bash" can be the one of WSL.
/// </summary>
internal static class GitBash
{
    /// <exception cref="ToolException">The Git in use does not come with Bash.</exception>
    public static async Task<string> FindAsync(GitRunner git, string folder)
    {
        var programs = await git.TextAsync(folder, "--exec-path");
        if (Near(programs) is { } bash)
        {
            // The Git next to that Bash has to be the one in use, and not another one that has it inside.
            var beside = new GitRunner(Path.GetFullPath(Path.Combine(bash, "..", "..", "cmd", "git.exe")));
            if (string.Equals(
                Path.GetFullPath(await beside.TextAsync(folder, "--exec-path")), Path.GetFullPath(programs), StringComparison.OrdinalIgnoreCase))
            {
                return bash;
            }
        }

        throw new ToolException(
            $"The shared checks need the Bash of Git for Windows, and it is not in the installation of '{programs}'. Nothing was started.");
    }

    /// <summary>Only the place of a standard installation, because whatever runs there says if the shared checks passed.</summary>
    /// <param name="programs">The folder that "git --exec-path" gives, such as "Git/mingw64/libexec/git-core".</param>
    /// <returns>The full path, or null.</returns>
    public static string? Near(string programs)
    {
        var folder = new DirectoryInfo(programs);
        if (folder is not { Name: "git-core", Parent: { Name: "libexec", Parent.Parent: { } installation } }) return null;

        // Without its Git, that folder is not the installation, but another one above it.
        var bash = Path.Combine(installation.FullName, "bin", "bash.exe");
        return File.Exists(Path.Combine(installation.FullName, "cmd", "git.exe")) && File.Exists(bash) ? bash : null;
    }
}
