using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public partial class ArchitectureTests
{
    [Fact]
    public void WorkspaceDependsOnlyOnCoreAndTheBaseClassLibrary()
    {
        var references = typeof(Repository).Assembly.GetReferencedAssemblies();

        // Win32Exception, thrown when a program cannot start, lives in Microsoft.Win32.Primitives on every platform.
        Assert.All(references, reference => Assert.True(
            reference.Name is "verdict-trail-core" or "Microsoft.Win32.Primitives"
                || reference.Name!.StartsWith("System.", StringComparison.Ordinal),
            reference.Name));
    }

    [Fact]
    public void OnlyTheCliCanStartProcessesThroughWorkspace()
    {
        var friends = typeof(ChildProcess).Assembly
            .GetCustomAttributes(typeof(InternalsVisibleToAttribute), inherit: false)
            .Cast<InternalsVisibleToAttribute>()
            .Select(attribute => attribute.AssemblyName);

        Assert.False(typeof(ChildProcess).IsPublic);
        Assert.Equal(["verdict-trail", "verdict-trail-cli-tests"], friends.Order(StringComparer.Ordinal));
    }

    // Approved checks 11: a setting of the repository can hide new files from "git status". It was missed twice, so only one
    // place writes that command.
    [Fact]
    public void OnlyOnePlaceAsksGitForTheStatus()
    {
        var sources = Path.Combine(Path.GetDirectoryName(ThisFile())!, "../../src");
        var found =
            from file in Directory.GetFiles(sources, "*.cs", SearchOption.AllDirectories)
            where !Path.GetRelativePath(sources, file).Split(Path.DirectorySeparatorChar).Contains("obj")
            where File.ReadAllText(file).Contains("\"--porcelain")
            select Path.GetFileName(file);

        Assert.Equal("CodeState.cs", Assert.Single(found));
        Assert.Contains(
            "\"status\", \"--porcelain\", \"--untracked-files=all\", \"--ignore-submodules=none\"",
            File.ReadAllText(Path.Combine(sources, "verdict-trail-workspace/CodeState.cs")));

        static string ThisFile([CallerFilePath] string path = "") => path;
    }

    // NuGet tool 23: asking first whether a file is there leaves a moment in which it can go away. It was in several places.
    // The ones below handle the error, or read what the tool or its suite has just written in a folder of the tool.
    [Fact]
    public void FilesThatCanGoAwayAreReadInOnePlace()
    {
        var sources = Path.Combine(Path.GetDirectoryName(ThisFile())!, "../../src");
        var found =
            from file in Directory.GetFiles(sources, "*.cs", SearchOption.AllDirectories)
            where !Path.GetRelativePath(sources, file).Split(Path.DirectorySeparatorChar).Any(part => part is "obj" or "bin")
            where Path.GetFileName(file) != "ExistingFile.cs"
            from read in FileRead().Matches(File.ReadAllText(file))
            select Path.GetFileName(file);

        Assert.Equal(
            [
                "ApprovedWork.cs", "Attempt.cs", "Attempt.cs", "AttemptsFolder.cs", "CandidateRepository.cs", "HandedInBundle.cs",
                "RecordingFolder.cs", "RegularFile.cs", "RunDirectory.cs", "Stryker.cs", "Stryker.cs", "SuiteCopy.cs",
            ],
            found.Order(StringComparer.Ordinal));

        static string ThisFile([CallerFilePath] string path = "") => path;
    }

    [GeneratedRegex(@"\bFile\.(Read\w+|OpenRead|OpenText|OpenHandle|Copy)\(|\bFile\.Open\((?!.*Append)|\bfile\.(Open(Read|Text)?|CopyTo)\(|new FileStream\((?!.*CreateNew)|new StreamReader\((?!new MemoryStream)")]
    private static partial Regex FileRead();

    // Every check has ended also before the next one starts, so a wait for that alone can end too early. It has to say how many.
    [Fact]
    public void AWaitForTheChecksOfAPageSaysHowMany()
    {
        var tests = Path.Combine(Path.GetDirectoryName(ThisFile())!, "../verdict-trail-web-tests");
        var found =
            from file in Directory.GetFiles(tests, "*.cs")
            from line in File.ReadLines(file)
            where WaitWithoutCount().IsMatch(line)
            select line.Trim();

        // The last wait of a test, and the one for what must not happen, which also gives it time.
        Assert.Equal(2, found.Count());

        static string ThisFile([CallerFilePath] string path = "") => path;
    }

    [GeneratedRegex(@"\b(Read|Given) == (reader\.)?Loads\b|\bLoads == (reader\.)?(Read|Given)\b")]
    private static partial Regex WaitWithoutCount();

    // Windows does not delete what Git marks as read-only. Three classes had already solved it, each on its own, and many others had not.
    [Fact]
    public void TheTestsDeleteFoldersInOnePlace()
    {
        var tests = Path.Combine(Path.GetDirectoryName(ThisFile())!, "..");
        var found =
            from file in Directory.GetFiles(tests, "*.cs", SearchOption.AllDirectories)
            where !Path.GetRelativePath(tests, file).Split(Path.DirectorySeparatorChar).Contains("obj")
            where RecursiveDelete().IsMatch(File.ReadAllText(file))
            select Path.GetFileName(file);

        Assert.Equal("TestFolder.cs", Assert.Single(found));

        static string ThisFile([CallerFilePath] string path = "") => path;
    }

    [GeneratedRegex(@"\bDirectory\.Delete\(.*\btrue\)|\.Delete\((recursive: )?true\)")]
    private static partial Regex RecursiveDelete();

    // On Windows, a new home of the SDK adds its folder of tools to the PATH of the user, and nothing takes it out.
    [Fact]
    public void AnotherHomeOfTheSdkDoesNotChangeThePathOfTheUser()
    {
        var root = InstalledTool.Sources;
        var found = new[] { "tests", "scripts", ".github" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(root, folder), "*", SearchOption.AllDirectories))
            .Where(file => Path.GetExtension(file) is ".cs" or ".mjs" or ".js" or ".sh" or ".py" or ".yml")
            .Where(file => !Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or "node_modules"))
            .Where(file => Path.GetFileName(file) != "ArchitectureTests.cs" && File.ReadAllText(file).Contains("DOTNET_CLI_HOME"))
            .ToArray();

        Assert.NotEmpty(found);
        Assert.All(found, file => Assert.Contains("DOTNET_ADD_GLOBAL_TOOLS_TO_PATH", File.ReadAllText(file)));
    }

    // Frozen checks 14: a new public type could give the dashboard what only the CLI may do.
    [Fact]
    public void WorkspaceOffersOnlyWhatTheDashboardMayUse()
    {
        Assert.Equal(
            ["CheckedEvidence", "EvidenceChecker", "Repository", "SourceFile", "ToolException", "ToolFailure"],
            typeof(Repository).Assembly.GetExportedTypes().Select(type => type.Name).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(typeof(Application).Assembly.GetExportedTypes(), type => type.Namespace == typeof(Application).Namespace);
    }

    // NuGet tool 15: the CLI starts the dashboard and does not load it.
    [Fact]
    public void TheCliDoesNotReferenceTheDashboardOrWhatItNeeds() =>
        Assert.All(typeof(Application).Assembly.GetReferencedAssemblies(), reference => Assert.True(
            reference.Name is "verdict-trail-core" or "verdict-trail-workspace" || reference.Name!.StartsWith("System.", StringComparison.Ordinal),
            reference.Name));
}
