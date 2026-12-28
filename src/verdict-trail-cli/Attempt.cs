using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>One try to verify a candidate, in a folder of its own. Nothing in it is reused or deleted.</summary>
internal sealed class Attempt
{
    public const string RecordName = "attempt.json";
    public const string BundleName = "candidate.bundle";
    public const string CheckoutName = "checkout";

    private readonly string _folder;
    private readonly Repository _judge;
    private readonly ApprovedWork _approved;
    private readonly SpecificationFiles _files;
    private readonly GitRunner _git;
    private readonly AttemptTools _tools;
    private readonly List<AttemptStep> _steps = [];
    private readonly Dictionary<string, string?> _environment = CommandEnvironment();
    private AttemptRecord _record;

    private Attempt(
        string folder,
        Repository judge,
        ApprovedWork approved,
        SpecificationFiles files,
        GitRunner git,
        AttemptTools tools,
        AttemptRecord record)
    {
        _folder = folder;
        _judge = judge;
        _approved = approved;
        _files = files;
        _git = git;
        _tools = tools;
        _record = record;
    }

    /// <summary>Why it stopped, in words of this tool, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>Full path of the log of the step that failed, or null.</summary>
    public string? FailedLog =>
        _steps.LastOrDefault(step => step.Result != AttemptStepResult.Passed)?.Log is { } log ? PathOf(log.Path) : null;

    private string Checkout => PathOf(CheckoutName);

    /// <summary>Creates the folder, the copy of the bundle and a record that says that the attempt is not complete.</summary>
    public static async Task<Attempt> StartAsync(
        string attempts, Repository judge, ApprovedWork approved, SpecificationFiles files, GitRunner git, AttemptTools tools)
    {
        var gitVersion = await git.VersionAsync(judge.Root);
        var sdk = await ChildProcess.RunAsync(
            tools.Dotnet, ["--version"], judge.Root, tools.CommandTimeout, GitRunner.WithoutSettings);
        if (sdk.ExitCode != 0)
        {
            throw new ToolException("'dotnet --version' failed. Is the SDK in global.json installed?");
        }

        try
        {
            var (id, startedAt) = RunDirectory.NewId();
            var folder = Path.Combine(attempts, id);
            if (Path.Exists(folder))
            {
                throw new ToolException($"The attempt '{id}' already exists.");
            }

            Directory.CreateDirectory(folder);
            var bundle = Path.Combine(folder, BundleName);
            File.Copy(approved.Bundle, bundle);
            var attempt = new Attempt(folder, judge, approved, files, git, tools, new AttemptRecord(
                id,
                startedAt,
                FinishedAtUtc: null,
                approved.Scope.ApprovedRevision,
                approved.Candidate,
                approved.Scope.AllowedPaths,
                approved.ApprovalSha256,
                await HashAsync(bundle),
                files.Criteria.RelativePath,
                files.Criteria.Sha256,
                files.Links.RelativePath,
                files.Links.Sha256,
                gitVersion,
                Encoding.UTF8.GetString(sdk.Output).Trim(),
                tools.Revision!,
                AttemptOutcome.Incomplete,
                Reasons: [],
                Steps: [],
                Evidence: null)
            {
                SchemaVersion = approved.Portable is null ? 1 : 2,
                ApprovedToolRevision = approved.Scope.Portable?.ToolRevision,
                SharedChecksPath = approved.Portable?.Checks.RelativePath,
                SharedChecksSha256 = approved.Portable?.Checks.Sha256,
            });
            await attempt.SaveAsync();
            return attempt;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"The attempt could not be created: {exception.Message}", exception);
        }
    }

    /// <summary>For every command that runs in a checkout of the candidate.</summary>
    public static Dictionary<string, string?> CommandEnvironment() =>
        new([.. GitRunner.WithoutSettings, .. Verifier.WithoutBuildServers]);

    /// <summary>As "check" reads it, so a link that it refuses is refused here too.</summary>
    public static SourceFile ReadEvidence(Repository checkout, AttemptFile file) => checkout.Read(file.Path[$"{CheckoutName}/".Length..]);

    /// <summary>For the files that this tool writes outside the checkout. It follows any link.</summary>
    public static async Task<string> HashAsync(string path)
    {
        await using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file));
    }

    /// <summary>Whether what the evidence says still follows from the checkout and from its own files.</summary>
    /// <exception cref="ToolException">It does not, or it could not be checked.</exception>
    public static async Task RequireCurrentAsync(
        Repository checkout, Evidence evidence, IReadOnlyDictionary<string, string?> environment)
    {
        Decision current;
        try
        {
            current = EvidenceChecker.Check(
                checkout, evidence, await RunCode.ReadStateAsync(checkout, environment: environment));
        }
        catch (Exception exception) when (IsFailure(exception) && !SaysWhy(exception))
        {
            throw new ToolException("The evidence could not be checked again.", exception);
        }

        if (current.Status != evidence.Decision.Status || !current.Reasons.SequenceEqual(evidence.Decision.Reasons))
        {
            throw new ToolException("The evidence no longer describes the checkout.");
        }
    }

    public string PathOf(string relativePath) => Path.Combine(_folder, relativePath);

    public async Task<AttemptRecord> RunAsync()
    {
        try
        {
            var (outcome, reasons) = await RunStepsAsync();
            _record = _record with
            {
                FinishedAtUtc = DateTimeOffset.UtcNow,
                Outcome = outcome,
                Reasons = reasons,
                Steps = _steps,
            };
            await SaveAsync();
            return _record;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"The attempt could not be recorded and stays incomplete: {exception.Message}", exception);
        }
    }

    private async Task<(AttemptOutcome Outcome, IReadOnlyList<string> Reasons)> RunStepsAsync()
    {
        try
        {
            using (var candidate = await InStepAsync(AttemptSteps.Compare, () => CandidateRepository.OpenAsync(
                _git, PathOf(BundleName), _approved.Scope.ApprovedRevision, _approved.Candidate)))
            {
                var problems = await InStepAsync(
                    AttemptSteps.Compare, async () => _approved.Scope.FindProblems(await candidate.CompareAsync()));
                Add(AttemptSteps.Compare, problems.Count == 0);
                if (problems.Count > 0)
                {
                    return (AttemptOutcome.NeedsPerson, problems);
                }

                await InStepAsync(AttemptSteps.Checkout, async () =>
                {
                    await candidate.CheckOutAsync(Checkout);
                    if (_approved.Portable is { } portable)
                    {
                        await portable.RequireReadyAsync(new Repository(Checkout), _tools.Git);
                    }
                    return true;
                });
                Add(AttemptSteps.Checkout, passed: true);
            }

            string[] target = _approved.Portable is null ? [] : [_files.Specification.Suite];
            await RunCommandAsync(
                AttemptSteps.Restore, "restore.log", _tools.CommandTimeout, _tools.Dotnet, ["restore", .. target]);
            var isBuilt = await RunCommandAsync(
                AttemptSteps.Build, "build.log", _tools.CommandTimeout, _tools.Dotnet, ["build", .. target, "--no-restore"]);
            var evidence = isBuilt ? await VerifyAsync() : null;
            if (evidence is { Decision.Status: DecisionStatus.ReadyForReview })
            {
                string[] script = _approved.Portable is { } judge
                    ? ["--", await InStepAsync(AttemptSteps.SharedChecks, () => judge.CheckedScriptAsync(new Repository(Checkout)))]
                    : ["scripts/check.sh"];
                await RunCommandAsync(
                    AttemptSteps.SharedChecks, "checks.log", _tools.SharedChecksTimeout, _tools.Bash, script);
            }

            await InStepAsync(AttemptSteps.Recheck, () => RecheckAsync(evidence));
            Add(AttemptSteps.Recheck, passed: true);
            return evidence switch
            {
                null => (AttemptOutcome.Blocked, [Reasons.BuildFailed]),
                { Decision.Status: DecisionStatus.ReadyForReview } => (AttemptOutcome.ReadyForReview, []),
                _ => (AttemptOutcome.Blocked, evidence.Decision.Reasons),
            };
        }
        catch (StepStoppedException stop)
        {
            Problem = stop.Message;
            return (AttemptOutcome.Stopped, [stop.Reason]);
        }
    }

    private async Task<Evidence> VerifyAsync()
    {
        VerifiedRun run;
        AttemptStep? suite = null;
        try
        {
            var checkout = new Repository(Checkout);
            if (_approved.Portable is { } portable) await portable.RequireReadableScriptAsync(checkout);
            var files = _approved.Portable?.FilesIn(checkout) ?? _files;
            run = await Verifier.RunAsync(checkout, files, _tools.Dotnet, prepared: new PreparedSuite(
                _tools.CommandTimeout, _environment, async (directory, exitCode) =>
                {
                    suite = new AttemptStep(
                        AttemptSteps.Verify,
                        exitCode is null ? AttemptStepResult.TimedOut : AttemptStepResult.Failed,
                        exitCode,
                        await DescribeAsync(ToRelative(directory.File("test-output.log"))));
                    if (_approved.Portable is { } judge) await judge.RequireReadableScriptAsync(checkout);
                }));
        }
        catch (Exception exception) when (IsFailure(exception))
        {
            // The message can repeat what the build or Git said, so only the log has it. Some are of this tool.
            _steps.Add(suite ?? new AttemptStep(AttemptSteps.Verify, AttemptStepResult.Failed, ExitCode: null, Log: null));
            throw Stopped(AttemptSteps.Verify, SaysWhy(exception)
                ? exception.Message
                : "The suite did not give a result that can be tied to the candidate.");
        }

        // The hash of what the verifier decided, not of what is on disk by now.
        _record = _record with
        {
            Evidence = new AttemptFile(
                ToRelative(run.Directory.File("evidence.json")),
                Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(run.Evidence.ToJson())))),
        };
        _steps.Add(run.Evidence.Decision.Status == DecisionStatus.ReadyForReview
            ? suite! with { Result = AttemptStepResult.Passed }
            : suite!);
        return run.Report.TimedOut
            ? throw Stopped(AttemptSteps.Verify, "The suite ran out of time.")
            : run.Evidence;
    }

    /// <summary>Whether the candidate's code changed what was judged, or what judges it, while it ran.</summary>
    private async Task<bool> RecheckAsync(Evidence? evidence)
    {
        await _git.RequireCheckoutAtAsync(Checkout, _approved.Candidate);
        await _git.RequireJudgeAtAsync(_judge, _approved.Scope.ApprovedRevision);
        if (evidence is null)
        {
            return true;
        }

        if (ReadEvidence(new Repository(Checkout), _record.Evidence!).Sha256 != _record.Evidence!.Sha256)
        {
            throw new ToolException("The evidence is not the one that the verification saved.");
        }

        await RequireCurrentAsync(new Repository(Checkout), evidence, _environment);
        return true;
    }

    /// <returns>Whether it succeeded. Only a failed build is something that the agent may correct.</returns>
    private async Task<bool> RunCommandAsync(
        string step, string logName, TimeSpan timeout, string program, params string[] arguments)
    {
        ProcessResult result;
        try
        {
            result = await ChildProcess.RunAsync(program, arguments, Checkout, timeout, _environment);
        }
        catch (ToolException)
        {
            Add(step, passed: false);
            throw Stopped(step, $"'{Path.GetFileName(program)}' could not start.");
        }

        await File.WriteAllBytesAsync(PathOf(logName), [.. result.Output, .. result.Error]);
        _steps.Add(new AttemptStep(
            step,
            result.TimedOut ? AttemptStepResult.TimedOut : result.ExitCode == 0 ? AttemptStepResult.Passed : AttemptStepResult.Failed,
            result.ExitCode,
            await DescribeAsync(logName)));
        if (result.TimedOut)
        {
            throw Stopped(step, "It ran out of time.");
        }

        return result.ExitCode == 0
            || (step == AttemptSteps.Build ? false
                : step == AttemptSteps.SharedChecks
                    ? throw new StepStoppedException(Reasons.SharedChecksFailed, "The criteria passed, but the shared checks did not.")
                    : throw Stopped(step, $"It failed with exit code {result.ExitCode}."));
    }

    /// <summary>For steps whose messages are written by this tool, so they are safe to print.</summary>
    private async Task<T> InStepAsync<T>(string step, Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (Exception exception) when (IsFailure(exception))
        {
            Add(step, passed: false);
            throw Stopped(step, exception is ToolException ? exception.Message : "A file could not be read or written.");
        }
    }

    private void Add(string step, bool passed) =>
        _steps.Add(new AttemptStep(step, passed ? AttemptStepResult.Passed : AttemptStepResult.Failed, ExitCode: null, Log: null));

    private static StepStoppedException Stopped(string step, string problem) => new($"{Reasons.AttemptStopped}:{step}", problem);

    private static bool IsFailure(Exception exception) =>
        exception is ToolException or InvalidInputException or IOException or UnauthorizedAccessException;

    // Written by this tool, with every path escaped.
    private static bool SaysWhy(Exception exception) =>
        exception is ToolException { Failure: ToolFailure.CodeChanged or ToolFailure.NotUtf8 or ToolFailure.NoAccess };

    private string ToRelative(string path) => Path.GetRelativePath(_folder, path).Replace('\\', '/');

    private async Task<AttemptFile> DescribeAsync(string relativePath) => new(relativePath, await HashAsync(PathOf(relativePath)));

    private Task SaveAsync() => RegularFile.ReplaceAsync(PathOf(RecordName), Encoding.UTF8.GetBytes(_record.ToJson()));

    private sealed class StepStoppedException(string reason, string message) : Exception(message)
    {
        public string Reason { get; } = reason;
    }
}
