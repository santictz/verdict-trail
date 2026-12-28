using System.Text.Json;
using System.Text.Json.Nodes;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>How a built suite is run so that it leaves <c>results.trx</c>. See specs/verify/test-frameworks.md.</summary>
/// <param name="Platform">Its name, for a message.</param>
internal sealed record TestCommand(string Platform, string[] Arguments)
{
    public ToolException WithoutReport(int? exitCode, string log) => new(
        $"The suite exited with code {exitCode} without a report. See {log}. 'dotnet test' used {Platform}, as \"test.runner\" in global.json chooses.");
}

/// <summary>Finds out what a suite is from its project, what was built and the <c>global.json</c> that applies to it.</summary>
internal static class TestSuite
{
    private const string TestingPlatform = "Microsoft.Testing.Platform";
    private const string VsTest = "VSTest";
    private const string TrxPackage = "Microsoft.Testing.Extensions.TrxReport";

    /// <exception cref="ToolException">It is a solution, where the report of each project would replace the previous one.</exception>
    public static void RequireOneProject(string suite)
    {
        if (Path.GetExtension(suite).ToLowerInvariant() is ".sln" or ".slnx" or ".slnf")
        {
            throw new ToolException($"The suite must be one project, and '{suite}' is a solution.");
        }
    }

    public static string[] TargetFrameworks(string value)
    {
        var frameworks = value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (frameworks.Length > 1)
        {
            throw new ToolException(
                $"The suite has several target frameworks, '{string.Join(';', frameworks)}', and the report of one would replace the others. Use a suite with one.");
        }

        return frameworks;
    }

    /// <summary>The path of the assembly that a build of the project leaves.</summary>
    /// <param name="queryAsync">Runs the SDK with some arguments and gives what it prints.</param>
    /// <exception cref="ToolException">The project has several target frameworks, or MSBuild cannot say.</exception>
    public static async Task<string> FindAssemblyAsync(string project, Func<string[], Task<string>> queryAsync)
    {
        var (assembly, frameworks) = await ReadAsync();
        // With the plural property MSBuild has no single assembly, even when there is only one framework.
        return assembly.Length == 0 && frameworks.Length == 1
            ? (await ReadAsync($"-p:TargetFramework={frameworks[0]}")).Assembly
            : assembly;

        async Task<(string Assembly, string[] Frameworks)> ReadAsync(params string[] more)
        {
            var text = await queryAsync(["msbuild", project, "-getProperty:TargetPath", "-getProperty:TargetFrameworks", .. more]);
            try
            {
                var properties = JsonNode.Parse(text)!["Properties"]!;
                return ((string)properties["TargetPath"]!, TargetFrameworks((string)properties["TargetFrameworks"]!));
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException or NullReferenceException)
            {
                throw new ToolException("MSBuild did not give the properties of the suite.", exception);
            }
        }
    }

    /// <param name="folder">Where <c>dotnet test</c> will run.</param>
    /// <param name="results">The folder where the suite leaves its report.</param>
    /// <param name="read">What reads <c>global.json</c>. Tests stand in for it to make it go away.</param>
    /// <exception cref="ToolException">Nothing in the suite can write the report, or a file cannot be read.</exception>
    public static TestCommand CommandFor(string project, string assembly, string folder, string results,
        Func<string, ReadResult<string>>? read = null)
    {
        string[] common = ["--results-directory", results];
        if (!UsesTestingPlatform(folder, read))
        {
            return new TestCommand(VsTest, ["test", "--no-build", project, .. common, "--logger", "trx;LogFileName=results.trx"]);
        }

        if (!ExistingFile.IsThere(assembly, Path.GetFileName(assembly)))
        {
            throw new ToolException($"The build did not leave the suite in '{assembly}'.");
        }

        // xUnit has its own option, and it is always there.
        var option = IsBuiltWith("xunit.v3.core") ? "--report-xunit-trx"
            : IsBuiltWith(TrxPackage) ? "--report-trx"
            : throw new ToolException(
                $"The suite cannot write a TRX report on {TestingPlatform}. Add the package {TrxPackage} to '{Path.GetFileName(project)}'.");
        return new TestCommand(TestingPlatform, ["test", "--no-build", "--project", project, .. common, option, $"{option}-filename", "results.trx"]);

        bool IsBuiltWith(string library) => File.Exists(Path.Combine(Path.GetDirectoryName(assembly)!, $"{library}.dll"));
    }

    /// <summary>As the SDK does: only the nearest file counts, also when it does not choose.</summary>
    private static bool UsesTestingPlatform(string folder, Func<string, ReadResult<string>>? read)
    {
        for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent)
        {
            var file = Path.Combine(current.FullName, "global.json");
            var name = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (ExistingFile.ReadText(file, name, read).OrStop(name) is { } settings)
            {
                return TestingPlatform.Equals(ReadRunner(settings), StringComparison.OrdinalIgnoreCase);
            }
        }

        return false;
    }

    private static string? ReadRunner(string settings)
    {
        try
        {
            // As text, because the file can start with a byte order mark.
            using var json = JsonDocument.Parse(
                settings, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
            return json.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("test", out var test) && test.ValueKind == JsonValueKind.Object
                && test.TryGetProperty("runner", out var runner) && runner.ValueKind == JsonValueKind.String
                    ? runner.GetString()
                    : null;
        }
        catch (JsonException)
        {
            // No command of the SDK works with this file, so its own message comes first.
            return null;
        }
    }
}
