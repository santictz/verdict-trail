namespace VerdictTrail.Cli.Tests;

/// <summary>Portable judge 9.</summary>
public sealed class GitBashTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("verdict-trail-bash-").FullName;

    public void Dispose() => TestFolder.Delete(_root);

    [Fact]
    public void FindsTheOneOfAStandardInstallation()
    {
        var programs = Directory.CreateDirectory(Path.Combine(_root, "Git/mingw64/libexec/git-core")).FullName;
        Directory.CreateDirectory(Path.Combine(_root, "Git/mingw64/bin"));
        Assert.Null(GitBash.Near(programs));

        var bash = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "Git", "bin")).FullName, "bash.exe");
        File.WriteAllText(bash, "");

        Assert.Equal(bash, GitBash.Near(programs));
    }

    [Fact]
    public async Task OnWindowsTheInstalledGitHasIt()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "It looks for Git for Windows.");

        var bash = await GitBash.FindAsync(new GitRunner(), _root);

        var result = await Workspace.ChildProcess.RunAsync(bash, ["-c", "uname -s && cd / && dirname /a/b"], _root, TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
        Assert.Matches("^(MINGW|MSYS)", System.Text.Encoding.UTF8.GetString(result.Output));
    }
}
