using System.Runtime.CompilerServices;
using System.Text;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// The package built from these sources and installed from its folder only, as a local tool, with a cache of packages and a
/// home of the SDK that are empty at the start. Nothing else can answer in its place.
/// </summary>
[CollectionDefinition(nameof(InstalledTool))]
public sealed class InstalledTool : IAsyncLifetime, ICollectionFixture<InstalledTool>
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    private readonly string _folder = RealPath.Of(Directory.CreateTempSubdirectory("verdict-trail-package-").FullName);

    /// <summary>The repository with these sources.</summary>
    public static string Sources { get; } = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "../.."));

    public string Package { get; private set; } = "";

    public string Outside => PathOf("outside");

    private string Manifest => Path.Combine(Outside, "dotnet-tools.json");

    public string InstalledFolder => Path.Combine(
        PathOf("cache/verdict-trail"), Path.GetFileNameWithoutExtension(Package)["verdict-trail.".Length..], "tools/net10.0/any");

    public Dictionary<string, string?> Environment => new(Verifier.WithoutBuildServers)
    {
        ["NUGET_PACKAGES"] = PathOf("cache"),
        ["DOTNET_CLI_HOME"] = PathOf("home"),
        ["DOTNET_ADD_GLOBAL_TOOLS_TO_PATH"] = "false",
        ["DOTNET_NOLOGO"] = "1",
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
        ["DOTNET_GENERATE_ASPNET_CERTIFICATE"] = "false",
        ["DOTNET_CLI_UI_LANGUAGE"] = "en",
        // Portable judge 9: on Windows, the first "bash" of the PATH is not a shell.
        ["PATH"] = $"{PathOf("other-programs")}{Path.PathSeparator}{System.Environment.GetEnvironmentVariable("PATH")}",
    };

    public string PathOf(string name) => Path.Combine(_folder, name);

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(PathOf("other-programs"));
        if (OperatingSystem.IsWindows())
        {
            TestFiles.Copy(Path.Combine(System.Environment.SystemDirectory, "whoami.exe"), Path.Combine(PathOf("other-programs"), "bash.exe"));
        }

        // Apart from the build of these tests, which runs from the same sources.
        await RequireAsync(Sources, "pack", "src/verdict-trail-cli", "--configuration", "Release",
            "--artifacts-path", PathOf("build"), "--output", PathOf("packages"));
        Package = Assert.Single(Directory.GetFiles(PathOf("packages"), "*.nupkg"));
        await File.WriteAllTextAsync(PathOf("only-the-folder.config"), $"""
            <configuration><packageSources><clear /><add key="built" value="{PathOf("packages")}" /></packageSources></configuration>
            """);
        Directory.CreateDirectory(Outside);
        await RequireAsync(Outside, "new", "tool-manifest", "--output", Outside);
        await RequireAsync(Outside, "tool", "install", "verdict-trail", "--prerelease", "--configfile", PathOf("only-the-folder.config"));
        if (!File.Exists(Manifest)) File.Move(Path.Combine(Outside, ".config/dotnet-tools.json"), Manifest);
    }

    public ValueTask DisposeAsync()
    {
        TestFolder.Delete(_folder);
        return ValueTask.CompletedTask;
    }

    /// <summary>The manifest that a person would have in the repository.</summary>
    public void AddManifestTo(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, ".config"));
        TestFiles.Copy(Manifest, Path.Combine(root, ".config/dotnet-tools.json"));
    }

    /// <summary>Runs "dotnet verdict-trail" as a person would.</summary>
    public async Task<(int? ExitCode, string Output, string Error)> RunAsync(string folder, params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("dotnet", ["verdict-trail", .. arguments], folder, Timeout, Environment);
        return (result.ExitCode, Encoding.UTF8.GetString(result.Output), Encoding.UTF8.GetString(result.Error));
    }

    private async Task RequireAsync(string folder, params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("dotnet", arguments, folder, Timeout, Environment);
        Assert.True(result.ExitCode == 0,
            $"dotnet {arguments[0]}: {Encoding.UTF8.GetString(result.Output)}{Encoding.UTF8.GetString(result.Error)}");
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
