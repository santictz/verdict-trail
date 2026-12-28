using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal sealed record VerifiedRun(RunDirectory Directory, TestReport Report, Evidence Evidence);

/// <summary>How an attempt runs a suite that it has already built, in a checkout that is not the verifier's.</summary>
/// <param name="Environment">Variables to set or remove in every child process.</param>
/// <param name="Finished">
/// Called when the suite ends and its log is written, with its exit code or null when it ran out of time. What comes
/// after can still fail.
/// </param>
internal sealed record PreparedSuite(
    TimeSpan Timeout, IReadOnlyDictionary<string, string?> Environment, Func<RunDirectory, int?, Task> Finished);

/// <summary>Runs the linked suite and turns what it left behind into evidence about the current code.</summary>
internal static class Verifier
{
    private static readonly TimeSpan SuiteTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromMinutes(1);

    /// <summary>Build servers would outlive a command and keep its output streams open.</summary>
    public static IReadOnlyDictionary<string, string?> WithoutBuildServers { get; } = new Dictionary<string, string?>
    {
        ["MSBUILDDISABLENODEREUSE"] = "1",
        ["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0",
        ["UseSharedCompilation"] = "false",
    };

    public static Dictionary<string, string?> SuiteEnvironment(
        IReadOnlyDictionary<string, string?> environment, string results, string? demoFault) =>
        new([.. environment, .. WithoutBuildServers.ExceptBy(environment.Keys, pair => pair.Key)])
        {
            ["VERDICT_TRAIL_OBSERVATIONS_DIR"] = results,
            ["VERDICT_TRAIL_DEMO_FAULT"] = demoFault,
            // Newer SDKs read it before global.json, which is the one that this tool reads.
            ["DOTNET_TEST_RUNNER"] = null,
        };

    /// <param name="demoFault">Fault to activate in the test process only, or null to run the real code.</param>
    /// <param name="prepared">Set when the suite is already built. Null to build it and inherit the environment.</param>
    public static async Task<VerifiedRun> RunAsync(
        Repository repository, SpecificationFiles files, string dotnet, string? demoFault = null, PreparedSuite? prepared = null)
    {
        var suite = repository.Resolve(files.Specification.Suite);
        if (!File.Exists(suite))
        {
            throw new InvalidInputException($"Suite '{files.Specification.Suite}' does not exist.");
        }

        TestSuite.RequireOneProject(files.Specification.Suite);
        var environment = prepared?.Environment ?? new Dictionary<string, string?>();
        if (prepared is null)
        {
            await RunsFolder.RequireReadyAsync(repository);
        }

        var code = await RunCode.ReadStateAsync(repository, environment: environment);
        var sdkVersion = await DotnetAsync("--version");
        var run = RunDirectory.Create(repository);

        var startedAt = DateTimeOffset.UtcNow;
        if (prepared is null)
        {
            await BuildAsync();
        }

        var assembly = await TestSuite.FindAssemblyAsync(suite, DotnetAsync);
        var command = TestSuite.CommandFor(suite, assembly, repository.Root, run.FullPath);
        var process = await ChildProcess.RunAsync(
            dotnet,
            command.Arguments,
            repository.Root,
            prepared?.Timeout ?? SuiteTimeout,
            SuiteEnvironment(environment, run.FullPath, demoFault));
        var finishedAt = DateTimeOffset.UtcNow;
        await File.WriteAllBytesAsync(run.File("test-output.log"), [.. process.Output, .. process.Error]);
        if (prepared is not null)
        {
            await prepared.Finished(run, process.ExitCode);
        }

        var report = new TestReport(
            ReadIfExists(repository, run.File("results.trx")),
            ReadIfExists(repository, run.File("observations.jsonl")),
            process.ExitCode,
            process.TimedOut);
        if (report.Trx is null && !report.TimedOut)
        {
            throw command.WithoutReport(report.ExitCode, repository.ToRelative(run.File("test-output.log")));
        }

        var codeAfter = await RunCode.ReadStateAsync(repository, environment: environment);
        if (codeAfter != code)
        {
            throw CodeChange.Between(code, codeAfter);
        }

        var subject = new EvidenceSubject(
            code.Commit,
            code.WorkingTreeDirty,
            code.TreeSha256,
            demoFault is null ? EvidenceSubject.RealCode : $"demo-fault:{demoFault}");
        var execution = new EvidenceExecution(
            startedAt,
            finishedAt,
            sdkVersion,
            ToolVersion.Current,
            files.Specification.Suite,
            ExistingFile.Read(assembly, Path.GetFileName(assembly)).OrStop(Path.GetFileName(assembly)) is { } built ? Convert.ToHexStringLower(SHA256.HashData(built)) : null);
        var evidence = EvidenceComposer.Compose(run.RunId, run.CreatedAtUtc, subject, execution, files, report);
        await run.SaveAsync(evidence, files.Specification);
        return new VerifiedRun(run, report, evidence);

        async Task BuildAsync()
        {
            var build = await ChildProcess.RunAsync(
                dotnet, ["build", suite], repository.Root, SuiteTimeout, SuiteEnvironment(environment, run.FullPath, demoFault: null));
            await File.WriteAllBytesAsync(run.File("build.log"), [.. build.Output, .. build.Error]);
            if (build.ExitCode != 0)
            {
                throw new ToolException(
                    $"{(build.TimedOut ? "'dotnet build' did not finish in time" : "The code does not compile")}. See {repository.ToRelative(run.File("build.log"))}.");
            }
        }

        async Task<string> DotnetAsync(params string[] arguments)
        {
            var result = await ChildProcess.RunAsync(dotnet, arguments, repository.Root, QueryTimeout, environment);
            return result.ExitCode == 0
                ? Encoding.UTF8.GetString(result.Output).Trim()
                : throw new ToolException($"'dotnet {arguments[0]}' failed: {Encoding.UTF8.GetString(result.Output).Trim()}");
        }
    }

    private static SourceFile? ReadIfExists(Repository repository, string fullPath) =>
        repository.TryRead(repository.ToRelative(fullPath)).OrStop(repository.ToRelative(fullPath));
}
