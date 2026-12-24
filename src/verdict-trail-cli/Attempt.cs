using System.Security.Cryptography;
using System.Text;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>One try to verify a candidate, in a folder of its own. Nothing in it is reused or deleted.</summary>
internal sealed class Attempt
{
    public const string RecordName = "attempt.json";
    private const string BundleName = "candidate.bundle";
    private const string CheckoutName = "checkout";

    private readonly string _folder;
    private readonly Repository _judge;
    private readonly ApprovedWork _approved;
    private readonly SpecificationFiles _files;
    private readonly GitRunner _git;
    private readonly AttemptTools _tools;
    private readonly List<AttemptStep> _steps = [];
    private readonly Dictionary<string, string?> _environment;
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

        _environment = new Dictionary<string, string?>([.. GitRunner.WithoutSettings, .. Verifier.WithoutBuildServers])
        {
            ["GITHUB_STEP_SUMMARY"] = null,
        };
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>()
            .Where(name => name.StartsWith("VERDICT_TRAIL_", StringComparison.OrdinalIgnoreCase)))
        {
            _environment[name] = null;
        }
    }

    /// <summary>Why it stopped, in words of this tool, or null.</summary>
    public string? Problem { get; private set; }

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
                Evidence: null));
            await attempt.SaveAsync();
            return attempt;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ToolException($"The attempt could not be created: {exception.Message}", exception);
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
                    return true;
                });
                Add(AttemptSteps.Checkout, passed: true);
            }

            await RunCommandAsync(
                AttemptSteps.Restore, "restore.log", _tools.CommandTimeout, _tools.Dotnet, "restore");
            var isBuilt = await RunCommandAsync(
                AttemptSteps.Build, "build.log", _tools.CommandTimeout, _tools.Dotnet, "build", "--no-restore");
            var evidence = isBuilt ? await VerifyAsync() : null;
            if (evidence is { Decision.Status: DecisionStatus.ReadyForReview })
            {
                await RunCommandAsync(
                    AttemptSteps.SharedChecks, "checks.log", _tools.SharedChecksTimeout, _tools.Bash, "scripts/check.sh");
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
        try
        {
            run = await Verifier.RunAsync(
                new Repository(Checkout), _files, prepared: new PreparedSuite(_tools.Dotnet, _tools.CommandTimeout, _environment));
        }
        catch (Exception exception) when (IsFailure(exception))
        {
            // The message can repeat what the build or Git said, so only the log has it.
            Add(AttemptSteps.Verify, passed: false, log: await FindSuiteLogAsync());
            throw Stopped(AttemptSteps.Verify, "The suite did not give a result that can be tied to the candidate.");
        }

        // The hash of what the verifier decided, not of what is on disk by now.
        _record = _record with
        {
            Evidence = new AttemptFile(
                ToRelative(run.Directory.File("evidence.json")),
                Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(run.Evidence.ToJson())))),
        };
        _steps.Add(new AttemptStep(
            AttemptSteps.Verify,
            run.Report.TimedOut ? AttemptStepResult.TimedOut
                : run.Evidence.Decision.Status == DecisionStatus.ReadyForReview ? AttemptStepResult.Passed
                : AttemptStepResult.Failed,
            run.Report.ExitCode,
            await DescribeAsync(ToRelative(run.Directory.File("test-output.log")))));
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

        if (await HashAsync(PathOf(_record.Evidence!.Path)) != _record.Evidence.Sha256)
        {
            throw new ToolException("The evidence is not the one that the verification saved.");
        }

        Decision current;
        try
        {
            current = await EvidenceChecker.CheckAsync(new Repository(Checkout), evidence, _environment);
        }
        catch (Exception exception) when (IsFailure(exception))
        {
            throw new ToolException("The evidence could not be checked again.", exception);
        }

        return current.Status == evidence.Decision.Status && current.Reasons.SequenceEqual(evidence.Decision.Reasons)
            ? true
            : throw new ToolException("The evidence no longer describes the checkout.");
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

    private void Add(string step, bool passed, AttemptFile? log = null) =>
        _steps.Add(new AttemptStep(step, passed ? AttemptStepResult.Passed : AttemptStepResult.Failed, ExitCode: null, log));

    private static StepStoppedException Stopped(string step, string problem) => new($"{Reasons.AttemptStopped}:{step}", problem);

    private static bool IsFailure(Exception exception) =>
        exception is ToolException or InvalidInputException or IOException or UnauthorizedAccessException;

    // Without a result nobody says which run folder it was, but until then there is only one.
    private async Task<AttemptFile?> FindSuiteLogAsync()
    {
        var runs = Path.Combine(Checkout, "artifacts", "runs");
        var log = Directory.Exists(runs)
            ? Directory.EnumerateFiles(runs, "test-output.log", SearchOption.AllDirectories).FirstOrDefault()
            : null;
        return log is null ? null : await DescribeAsync(ToRelative(log));
    }

    private string ToRelative(string path) => Path.GetRelativePath(_folder, path).Replace('\\', '/');

    private async Task<AttemptFile> DescribeAsync(string relativePath) => new(relativePath, await HashAsync(PathOf(relativePath)));

    private static async Task<string> HashAsync(string path)
    {
        await using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(file));
    }

    // Written aside and then renamed, so that nobody finds half a record.
    private async Task SaveAsync()
    {
        var path = PathOf(RecordName);
        await File.WriteAllTextAsync($"{path}.new", _record.ToJson());
        File.Move($"{path}.new", path, overwrite: true);
    }

    private sealed class StepStoppedException(string reason, string message) : Exception(message)
    {
        public string Reason { get; } = reason;
    }
}
