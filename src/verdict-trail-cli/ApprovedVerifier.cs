using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>
/// Compares the working tree with what a person approved, and runs both the current and the approved tests on the current
/// code. Each run has its own copy without ignored files. See specs/agent-workflow/approved-checks.md.
/// </summary>
internal sealed class ApprovedVerifier
{
    private const string ApprovalOption = "--approval";
    private const long MaxApprovalBytes = 1024 * 1024;

    private readonly Repository _repository;
    private readonly SpecificationFiles _files;
    private readonly AttemptTools _tools;
    private readonly GitRunner _git;

    private ApprovedVerifier(Repository repository, SpecificationFiles files, AttemptTools tools)
    {
        _repository = repository;
        _files = files;
        _tools = tools;
        _git = new GitRunner(tools.Git);
    }

    /// <returns>The evidence of both runs, already saved, and whether any suite ran out of time.</returns>
    /// <exception cref="InvalidInputException">The approval or a place is not valid. Nothing ran.</exception>
    /// <exception cref="ToolException">A step failed, so there is no evidence.</exception>
    public static async Task<(RunDirectory Directory, Evidence Evidence, bool TimedOut)> RunAsync(
        Repository repository, SpecificationFiles files, Options options, AttemptTools tools)
    {
        try
        {
            return await new ApprovedVerifier(repository, files, tools).RunAsync(options);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"A file could not be read or written: {exception.Message}", exception);
        }
    }

    private async Task<(RunDirectory Directory, Evidence Evidence, bool TimedOut)> RunAsync(Options options)
    {
        var (scope, approvalSha256) = await ReadApprovalAsync(options);
        AttemptsFolder.RequirePlainTemporaryFolder();
        RequirePlaces(scope, _files.Specification.Suite);
        if (!File.Exists(_repository.Resolve(_files.Specification.Suite)))
        {
            throw new InvalidInputException($"Suite '{_files.Specification.Suite}' does not exist.");
        }

        await RunsFolder.RequireReadyAsync(_repository, _tools.Git, GitRunner.ForApprovedChecks);
        var approved = await ApprovedRevision.ReadAsync(_repository, _git, scope.ApprovedRevision);
        var criteria = await ReadApprovedAsync(approved, _files.Criteria.RelativePath);
        var links = await ReadApprovedAsync(approved, _files.Links.RelativePath);
        var specification = Specification.Parse(criteria.Text, links.Text);
        if (approved.Find(specification.Suite) is null)
        {
            throw new InvalidInputException($"Suite '{specification.Suite}' does not exist in the approved revision.");
        }

        RequirePlaces(scope, specification.Suite);
        if (scope.AllowedPaths.FirstOrDefault(approved.GoesThroughALink) is { } linked)
        {
            throw new InvalidInputException($"approval: '{linked}' is or goes through a link in the approved revision.");
        }

        TestSuite.RequireOneProject(_files.Specification.Suite);
        TestSuite.RequireOneProject(specification.Suite);
        var checks = new ApprovedChecks(scope, criteria.RelativePath, links.RelativePath, specification.Suite);
        var code = await ReadCodeAsync();
        var disk = await FilesOnDisk.ReadAsync(_repository, _git);
        var differences = checks.Classify(
            approved.Compare(disk), ApprovedChecks.OnlyGrew(specification, _files.Specification));

        var run = RunDirectory.Create(_repository);
        var folder = Directory.CreateDirectory(run.File("approved")).FullName;
        var startedAt = DateTimeOffset.UtcNow;
        CurrentRun current;
        using (var copy = await SuiteCopy.OfDiskAsync(disk))
        {
            var (report, assembly) = await RunSuiteAsync(copy, _files.Specification.Suite, run.FullPath)
                ?? throw new ToolException($"The code does not compile. See {_repository.ToRelative(run.File("build.log"))}.");
            current = new CurrentRun(
                report, DateTimeOffset.UtcNow, await SdkVersionAsync(copy), await HashAsync(assembly));
        }

        TestReport? approvedReport;
        using (var copy = await SuiteCopy.OfApprovedAsync(approved, disk, checks))
        {
            approvedReport = (await RunSuiteAsync(copy, specification.Suite, folder))?.Report;
        }

        var codeAfter = await ReadCodeAsync();
        byte[][] changed = [.. disk.PathsChangedIn(await FilesOnDisk.ReadAsync(_repository, _git))];
        if (codeAfter != code || changed.Length > 0)
        {
            throw CodeChange.Between(code, codeAfter, changed);
        }

        var evidence = EvidenceComposer.WithApproved(
            EvidenceComposer.Compose(
                run.RunId,
                run.CreatedAtUtc,
                new EvidenceSubject(code.Commit, code.WorkingTreeDirty, code.TreeSha256, EvidenceSubject.RealCode),
                new EvidenceExecution(
                    startedAt,
                    current.FinishedAt,
                    current.SdkVersion,
                    typeof(ApprovedVerifier).Assembly.GetName().Version!.ToString(),
                    _files.Specification.Suite,
                    current.SuiteSha256),
                _files,
                current.Report),
            new ApprovedComparison(scope.ApprovedRevision, approvalSha256, scope.AllowedPaths, differences),
            new SpecificationFiles(
                specification, await KeepAsync(criteria, folder, "criteria.json"), await KeepAsync(links, folder, "links.json")),
            approvedReport);
        await run.SaveAsync(evidence, _files.Specification);
        return (run, evidence, current.Report.TimedOut || approvedReport is { TimedOut: true });
    }

    private async Task<(AgentScope Scope, string Sha256)> ReadApprovalAsync(Options options)
    {
        var path = RealPath.OfFileOutside(_repository, options, ApprovalOption, "repository");
        var file = new SourceFile(path, await RegularFile.ReadAsync(path, ApprovalOption, MaxApprovalBytes, _tools.CopyTimeout));
        return (AgentScope.Parse(file.Text), file.Sha256);
    }

    /// <summary>The same rule twice: with the paths as they are written, and with the links that are on disk.</summary>
    private void RequirePlaces(AgentScope scope, string suite)
    {
        var (criteria, links) = (_files.Criteria.RelativePath, _files.Links.RelativePath);
        ApprovedChecks.RequireClosed(scope.AllowedPaths, criteria, links, suite);

        var suiteFolder = Real(ApprovedChecks.FolderOf(suite));
        foreach (var allowed in scope.AllowedPaths)
        {
            var folder = Real(allowed);
            if (RealPath.IsInside(folder, suiteFolder) || RealPath.IsInside(suiteFolder, folder)
                || RealPath.IsInside(folder, Real(criteria)) || RealPath.IsInside(folder, Real(links)))
            {
                throw new InvalidInputException($"approval: '{allowed}' would open the suite, the criteria or the links through a link.");
            }
        }

        string Real(string path) => Path.TrimEndingDirectorySeparator(RealPath.Of(Path.Combine(_repository.Root, path)));
    }

    private static async Task<SourceFile> ReadApprovedAsync(ApprovedRevision approved, string path) =>
        approved.Find(path) is { } file
            ? new SourceFile(path, await approved.ReadAsync(file))
            : throw new InvalidInputException($"File '{path}' does not exist in the approved revision.");

    private Task<CodeState> ReadCodeAsync() =>
        CodeState.ReadAsync(_repository, _tools.Git, environment: GitRunner.ForApprovedChecks);

    /// <returns>Null when the code does not compile with these tests.</returns>
    /// <param name="folder">Where the logs and the results are kept.</param>
    private async Task<SuiteRun?> RunSuiteAsync(SuiteCopy copy, string suite, string folder)
    {
        var project = Path.Combine(copy.Code, suite);
        var restore = await StepAsync("restore.log", "restore", project);
        if (restore.ExitCode != 0)
        {
            throw Failed("restore", restore, "restore.log");
        }

        var build = await StepAsync("build.log", "build", "--no-restore", project);
        if (build.TimedOut)
        {
            throw Failed("build", build, "build.log");
        }

        if (build.ExitCode != 0)
        {
            return null;
        }

        var assembly = await TestSuite.FindAssemblyAsync(project, arguments => QueryAsync(copy, arguments));
        var command = TestSuite.CommandFor(project, assembly, copy.Code, copy.Results);
        var test = await StepAsync("test-output.log", command.Arguments);
        foreach (var name in new[] { "results.trx", "observations.jsonl" }) copy.Keep(name, folder);
        var report = new TestReport(Find("results.trx"), Find("observations.jsonl"), test.ExitCode, test.TimedOut);
        return report.Trx is not null || report.TimedOut
            ? new SuiteRun(report, assembly)
            : throw command.WithoutReport(report.ExitCode, Relative("test-output.log"));

        async Task<ProcessResult> StepAsync(string log, params string[] arguments)
        {
            var result = await ChildProcess.RunAsync(
                _tools.Dotnet, arguments, copy.Code, _tools.CommandTimeout,
                Verifier.SuiteEnvironment(new Dictionary<string, string?>(), copy.Results, demoFault: null));
            await File.WriteAllBytesAsync(Path.Combine(folder, log), [.. result.Output, .. result.Error]);
            return result;
        }

        ToolException Failed(string step, ProcessResult result, string log) => new(
            $"'dotnet {step}' {(result.TimedOut ? "did not finish in time" : $"failed with exit code {result.ExitCode}")}. See {Relative(log)}.");

        SourceFile? Find(string name) => _repository.ReadIfExists(Relative(name));

        string Relative(string name) => _repository.ToRelative(Path.Combine(folder, name));
    }

    private async Task<string> SdkVersionAsync(SuiteCopy copy) => await QueryAsync(copy, "--version");

    private static async Task<string?> HashAsync(string assembly) =>
        File.Exists(assembly) ? Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(assembly))) : null;

    private async Task<string> QueryAsync(SuiteCopy copy, params string[] arguments)
    {
        var result = await ChildProcess.RunAsync(_tools.Dotnet, arguments, copy.Code, _tools.CommandTimeout, Verifier.WithoutBuildServers);
        return result.ExitCode == 0
            ? Encoding.UTF8.GetString(result.Output).Trim()
            : throw new ToolException($"'dotnet {arguments[0]}' failed.");
    }

    private async Task<SourceFile> KeepAsync(SourceFile file, string folder, string name)
    {
        var path = Path.Combine(folder, name);
        await File.WriteAllBytesAsync(path, file.Content);
        return file with { RelativePath = _repository.ToRelative(path) };
    }

    private sealed record SuiteRun(TestReport Report, string Assembly);

    private sealed record CurrentRun(TestReport Report, DateTimeOffset FinishedAt, string SdkVersion, string? SuiteSha256);
}
