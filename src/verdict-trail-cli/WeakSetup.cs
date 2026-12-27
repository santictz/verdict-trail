using System.Text.Json;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal static class WeakSetup
{
    private static readonly string[] Manifests = ["dotnet-tools.json", ".config/dotnet-tools.json"];
    public const string Folder = "artifacts/weak-tests";

    public static string Manifest(Repository repository, string suite)
    {
        AttemptsFolder.RequirePlainTemporaryFolder();
        for (var dir = new DirectoryInfo(RealPath.Of(Path.GetTempPath())); dir != null; dir = dir.Parent)
            foreach (var name in Manifests)
                if (File.Exists(Path.Combine(dir.FullName, name)))
                    throw new InvalidInputException($"The temporary folder or its parent contains {name}.");

        for (var dir = Path.GetDirectoryName(suite); !string.IsNullOrEmpty(dir); dir = Path.GetDirectoryName(dir))
        {
            foreach (var name in Manifests.Append("global.json"))
            {
                var path = Path.Combine(dir, name);
                if (File.Exists(repository.Resolve(path))) throw new ToolException($"Remove the nested {path}.");
            }
        }

        var manifests = Manifests.Where(name => File.Exists(repository.Resolve(name))).ToArray();
        if (manifests.Length > 1) throw new ToolException("Remove either dotnet-tools.json or .config/dotnet-tools.json.");
        const string install = "Install dotnet-stryker in the root with 'dotnet tool install dotnet-stryker --version 5.2.0'.";
        if (manifests.Length == 0) throw new ToolException(install);
        try
        {
            using var doc = JsonDocument.Parse(repository.Read(manifests[0]).Text);
            var tool = doc.RootElement.GetProperty("tools").GetProperty("dotnet-stryker");
            var version = tool.GetProperty("version").GetString();
            if (Version.TryParse(version, out var v) && v.Major == 5 && v.Minor >= 2 && v.Build >= 0
                && tool.GetProperty("commands").EnumerateArray().Any(c => c.GetString() == "dotnet-stryker"))
                return version;
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new ToolException(install, ex);
        }
        throw new ToolException(install);
    }

    public static async Task RequireFolderAsync(Repository repository, string git, string id)
    {
        await RunsFolder.RequireReadyAsync(repository, git, GitRunner.ForApprovedChecks);
        RunsFolder.RequireNoLink(repository, Folder);
        string[] names = ["restore.log", "build.log", "test-output.log", "results.trx", "observations.jsonl",
            "tool-restore.log", "stryker.log", "stryker-report.json", "weak-tests.json", "report.md"];
        var queries = new RepositoryGit(repository, git, environment: GitRunner.ForApprovedChecks);
        if (await queries.NotIgnoredAsync([.. names.Select(n => $"{Folder}/{id}/{n}")]) is [var first, ..])
            throw new ToolException($"Git must ignore '{first}'. Add /artifacts/ to .gitignore.");
        var parent = Path.Combine(repository.Root, Folder);
        while (!Directory.Exists(parent))
        {
            if (File.Exists(parent)) throw new ToolException($"Cannot write to {parent}.");
            parent = Path.GetDirectoryName(parent)!;
        }
        if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(parent) &
            (UnixFileMode.UserWrite | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite)) == 0)
            throw new ToolException($"Cannot write to {parent}.");
    }

    public static async Task<string> ProjectAsync(CopiedSuite runner, SuiteCopy copy, string suite, string? requested)
    {
        var repo = new Repository(RealPath.Of(copy.Code));
        var json = await runner.QueryAsync(copy, "msbuild", suite, "-getItem:ProjectReference");
        using var doc = JsonDocument.Parse(json);
        var projects = doc.RootElement.GetProperty("Items").GetProperty("ProjectReference").EnumerateArray()
            .Select(item => repo.ToRelative(RealPath.Of(item.GetProperty("FullPath").GetString()!))).Distinct().ToArray();
        var selected = requested == null ? projects.Length == 1 ? projects[0] : null : repo.ToRelative(repo.Resolve(requested));
        if (selected == null || !projects.Contains(selected))
            throw new InvalidInputException($"Choose one direct reference with --project: {string.Join(", ", projects)}.");
        repo.Resolve(selected);
        if (projects.Count(p => string.Equals(Path.GetFileName(p), Path.GetFileName(selected), StringComparison.OrdinalIgnoreCase)) > 1)
            throw new ToolException($"Stryker cannot distinguish projects called {Path.GetFileName(selected)}.");
        return selected;
    }
}
