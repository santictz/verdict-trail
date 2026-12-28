using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using VerdictTrail.Core;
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
    // The ones below handle the error, only write, or read what the tool or its suite has just written in a folder of the tool.
    // This looks at who reads. It does not know whether one of them stops handling the error, nor sees a library that reads.
    [Fact]
    public void FilesThatCanGoAwayAreReadInOnePlace()
    {
        Assert.Empty(CompiledCalls.FileReadsIn(typeof(Evidence).Assembly));
        Assert.Equal(["ExistingFile.Copy", "ExistingFile.Read", "ExistingFile.ReadText"], CompiledCalls.FileReadsIn(typeof(Repository).Assembly));
        Assert.Equal(
            [
                "Approval.ReadFileAsync", "Attempt.HashAsync", "Attempt.StartAsync", "AttemptsFolder.ReadRecordsAsync",
                "CandidateRepository.ReadAsync", "HandedInBundle.CopyFromAsync", "RecordingFolder.RequireFileAsync", "RegularFile.Read",
                "RegularFile.ReplaceAsync", "RunDirectory.AppendReportAsync", "Stryker.RunAsync", "Stryker.RunAsync", "Stryker.RunAsync",
                "SuiteCopy.Keep", "SuiteCopy.Write",
            ],
            CompiledCalls.FileReadsIn(typeof(Application).Assembly));
    }

    // NuGet tool 24: only these take a file that went away for a deleted one. A run stops instead, and asks for that with OrStop.
    // CodeState says which ones went away, and RunCode stops with them. EvidenceChecker is check and the dashboard,
    // and the last step of attempt, which stops because the decision is another one.
    // For the rest, a file without content is an error or a change.
    [Fact]
    public void OnlyTheseTakeAFileThatWentAwayForADeletedOne()
    {
        Assert.Equal(
            [
                "CodeState.HashFiles", "EvidenceChecker.Read", "ExistingFile.Copy", "Repository.Read", "Repository.ReadIfExists",
                "Repository.TryRead",
            ],
            CompiledCalls.CallersOf(typeof(Repository).Assembly, IsLenient).Distinct());
        Assert.Equal(
            ["Approval.ReadAsync", "FilesOnDisk.Read", "RunReading.OrStop"],
            CompiledCalls.CallersOf(typeof(Application).Assembly, IsLenient));

        static bool IsLenient(MethodBase called) =>
            called.Name is "OrDeleted" or nameof(Repository.ReadIfExists)
            && called.DeclaringType!.Assembly == typeof(Repository).Assembly;
    }

    // Attempts 9 and NuGet tool 29: this one follows any link, so it may not read what is in the checkout. The bundle and the logs are not.
    [Fact]
    public void TheseHashAFileWithoutLookingForLinks() =>
        Assert.Equal(
            ["Attempt.DescribeAsync", "Attempt.StartAsync", "ReviewTarget.WritePacketAsync"],
            CompiledCalls.CallersOf(typeof(Application).Assembly, called => called.Name == nameof(Attempt.HashAsync)));

    // NuGet tool 24: a run that reads the code on its own can tie its results to another state. CheckCommand runs no suite.
    // That RunCode stops when it has to is in CodeStateTests and ApprovedChecksTests.
    [Fact]
    public void TheCodeOfARunIsReadInOnePlace() =>
        Assert.Equal(
            ["CheckCommand.RunAsync", "RunCode.ReadStateAsync", "RunCode.ReadToCompareAsync", "RunCode.WithFilesAsync"],
            CompiledCalls.CallersOf(typeof(Application).Assembly, called =>
                called is MethodInfo { ReturnType.IsGenericType: true } method
                && method.ReturnType.GetGenericTypeDefinition() == typeof(Task<>)
                && (called.DeclaringType == typeof(CodeState) || called.DeclaringType == typeof(FilesOnDisk)
                    || called.DeclaringType == typeof(EvidenceChecker))));

    // NuGet tool 28: the other reading does not stop, so only a run that compares with the approved revision may use it.
    [Fact]
    public void OnlyARunWithAnApprovalKeepsNamesThatCannotBeRead() =>
        Assert.Equal(
            ["ApprovedVerifier.RunAsync"],
            CompiledCalls.CallersOf(typeof(Application).Assembly, called => called.Name == nameof(RunCode.ReadToCompareAsync)).Distinct());

    // NuGet tool 28 and 29: .NET writes U+FFFD in the place of each byte that it cannot read, which is another name or another
    // target. Asking whether something is a link is safe.
    [Fact]
    public void NoTargetIsReadWithReplacedBytes()
    {
        var sources = Path.Combine(InstalledTool.Sources, "src");
        var files = Directory.GetFiles(sources, "*", SearchOption.AllDirectories)
            .Where(file => Path.GetExtension(file) is ".cs" or ".razor")
            .Where(file => !Path.GetRelativePath(sources, file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .ToArray();

        Assert.Contains(files, file => Path.GetFileName(file) == "SymbolicLink.cs");
        Assert.Empty(files
            .Where(file => Path.GetFileName(file) != "SymbolicLink.cs")
            .Where(file => TolerantTarget().IsMatch(File.ReadAllText(file))).Select(Path.GetFileName));
    }

    // NuGet tool 29: the compiled program, because a pattern reads a target without ".LinkTarget". These ask if there is a link.
    [Fact]
    public void TheseLookForALink()
    {
        Assert.Equal(
            [
                "Approval.ReadAsync", "FilesOnDisk.IsBehindALink", "PortableJudge.RequireNoLinks", "PortableJudge.RequireRegularIfEmptyAsync",
                "RecordingFolder.FindFiles", "RecordingFolder.ReadAsync", "RunsFolder.RequireNoLink", "SuiteCopy.Keep",
            ],
            Readers(typeof(Application).Assembly));
        // The only one that says where it leads.
        Assert.Equal(["SymbolicLink.TargetOf"], Readers(typeof(Repository).Assembly));

        static string[] Readers(Assembly assembly) => CompiledCalls.CallersOf(assembly, CompiledCalls.ReadsALink);
    }

    // NuGet tool 28 and 29: every place that makes text from bytes. A new one has to say here that they are not a name or a target,
    // or use SymbolicLink.TextOf.
    [Fact]
    public void TheseMakeTextFromBytesThatAreNotNamesOrTargets()
    {
        Assert.Equal(
            [
                "Approval.ReadFileAsync", // the content of the approval
                "ApprovedRevision.Parse", // the mode and the id, in ASCII
                "ApprovedRevision.ReadAsync", // the type of an object
                "ApprovedRevision.ReadAsync", // whether the clone is shallow
                "Attempt.StartAsync", // the version of the SDK
                "CandidateRepository.Parse", // the modes and the ids, in ASCII
                "CandidateRepository.RequireCommitAsync", // the type of an object
                "ComparedFile.KeyOf", // Latin-1, which keeps every byte
                "CopiedSuite.QueryAsync", // what the SDK says
                "GitRunner.HeadAsync", // an id
                "GitRunner.TextAsync", // see below
                "HandedInBundle.ReadCandidateAsync", // the ids and the names of the revisions
                "Verifier.RunAsync", // what the SDK says
                "Verifier.RunAsync", // its error
            ],
            Decoders(typeof(Application).Assembly));
        // The answer of Git and its error, the content of a file, and the strict one.
        Assert.Equal(["RepositoryGit.TextOf", "RepositoryGit.TextOf", "SourceFile.get_Text", "SymbolicLink.TextOf"], Decoders(typeof(Repository).Assembly));

        // These give the answer of Git as text, so none of them can be a list of paths. That of "status" is only empty or not.
        Assert.Equal(["GitBash.FindAsync", "GitBash.FindAsync", "GitRunner.VersionAsync"], TextFromGit(typeof(Application).Assembly));
        Assert.Equal(["CodeState.ReadWithUnreadableNamesAsync"], TextFromGit(typeof(Repository).Assembly));

        // Each call counts, so a second one in the same method is found too.
        static string[] Decoders(Assembly assembly) => [.. CompiledCalls.CallersOf(assembly, called =>
            called.Name is nameof(Encoding.GetString) or nameof(Encoding.GetChars) or nameof(Encoding.GetDecoder)
                && typeof(Encoding).IsAssignableFrom(called.DeclaringType)
            || called.DeclaringType == typeof(Decoder) || called.DeclaringType == typeof(EncodingExtensions)
            || called.DeclaringType == typeof(System.Text.Unicode.Utf8)
            || called.IsConstructor && (called.DeclaringType == typeof(StreamReader) || called.DeclaringType == typeof(BinaryReader)))];

        static string[] TextFromGit(Assembly assembly) => [.. CompiledCalls.CallersOf(assembly, called =>
            called.Name == nameof(RepositoryGit.QueryAsync) && called.DeclaringType == typeof(RepositoryGit)
            || called.Name == nameof(GitRunner.TextAsync) && called.DeclaringType == typeof(GitRunner))];
    }

    [GeneratedRegex(@"\.LinkTarget\b(?! is (not )?null\b)|\bResolveLinkTarget\b")]
    private static partial Regex TolerantTarget();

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
