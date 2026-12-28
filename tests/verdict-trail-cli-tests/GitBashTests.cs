namespace VerdictTrail.Cli.Tests;

/// <summary>Portable judge 9.</summary>
public sealed class GitBashTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("verdict-trail-bash-").FullName;

    public void Dispose() => TestFolder.Delete(_root);

    [Fact]
    public void FindsTheOneOfAStandardInstallation()
    {
        CreateGit();
        // The name of the folder of the architecture changes between versions of Git.
        var programs = Directory.CreateDirectory(Path.Combine(_root, "Git/any64/libexec/git-core")).FullName;
        Directory.CreateDirectory(Path.Combine(_root, "Git/any64/bin"));
        Assert.Null(GitBash.Near(programs));

        var bash = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "Git", "bin")).FullName, "bash.exe");
        File.WriteAllText(bash, "");

        Assert.Equal(bash, GitBash.Near(programs));
    }

    // Another program can be above the installation, and only the one of that Git may say that the shared checks passed.
    [Theory]
    [InlineData("bin", "Git/mingw64/libexec/git-core")]
    [InlineData("Git/mingw64/bin", "Git/mingw64/libexec/git-core")]
    [InlineData("Git/bin", "Git/cmd")]
    [InlineData("bin", "Git/libexec/git-core")]
    [InlineData("Git/bin", "Git/libexec/git-core")]
    public void RefusesTheOneOfAnotherPlace(string place, string programs)
    {
        CreateGit();
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_root, place)).FullName, "bash.exe"), "");

        Assert.Null(GitBash.Near(Directory.CreateDirectory(Path.Combine(_root, programs)).FullName));
    }

    private void CreateGit() =>
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "Git/cmd")).FullName, "git.exe"), "");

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
