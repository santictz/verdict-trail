using System.Text.Json;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal static class WeakCommand
{
    public static async Task<int> RunAsync(string[] args, Repository repo, TextWriter output, AttemptTools tools)
    {
        var options = new Options(args, "--criteria", "--links", "--project");
        var files = SpecificationFiles.Read(repo, options.Required("--criteria"), options.Required("--links"));
        var suite = files.Specification.Suite;
        TestSuite.RequireOneProject(suite);
        if (!File.Exists(repo.Resolve(suite))) throw new InvalidInputException($"Missing suite {suite}.");
        var requested = options.Optional("--project");
        if (requested != null) repo.Resolve(requested);
        try
        {
            var version = WeakSetup.Manifest(repo, suite);
            var (id, time) = RunDirectory.NewId();
            await WeakSetup.RequireFolderAsync(repo, tools.Git, id);
            var git = new GitRunner(tools.Git);
            var before = await State();
            var disk = await FilesOnDisk.ReadAsync(repo, git);
            using var copy = await SuiteCopy.OfDiskAsync(disk);
            var copied = new Repository(copy.Code);
            if (WeakSetup.Manifest(copied, suite) != version) throw new ToolException("The Stryker version changed.");
            if (!File.Exists(copied.Resolve(suite))) throw new ToolException($"The copy has no suite at {suite}.");
            var runner = new CopiedSuite(repo, tools);
            var project = await WeakSetup.ProjectAsync(runner, copy, suite, requested);
            var folder = RunsFolder.Create(repo, id, WeakSetup.Folder);
            try
            {
                var run = await runner.RunSuiteAsync(copy, suite, folder)
                    ?? throw new ToolException("The suite did not build. See build.log.");

                var mtp = run.Platform == "Microsoft.Testing.Platform";
                var nunit = mtp && File.Exists(Path.Combine(Path.GetDirectoryName(run.Assembly)!, "nunit.framework.dll"));
                var methods = LinkedMethods(files.Specification, run.Report, out var aliases);
                var (result, raw) = await Stryker.RunAsync(tools, copy, folder, suite, project, methods, mtp, nunit, nunit ? aliases : []);
                var after = await State();
                var changes = disk.PathsChangedIn(await FilesOnDisk.ReadAsync(repo, git)).ToArray();
                if (before != after || changes.Length != 0) throw CodeChange.Between(before, after, changes);

                var prefix = Path.GetDirectoryName(project)?.Replace('\\','/') is { Length: > 0 } parent ? parent + "/" : "";
                var missing = disk.Files.Values.Select(f => f.Name).OfType<string>()
                    .Where(name => name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                    .Except(result.Files).Order(StringComparer.Ordinal).ToArray();
                var json = JsonSerializer.Serialize(new
                {
                    schemaVersion = 1, toolVersion = ToolVersion.Current, strykerVersion = version, createdAtUtc = time,
                    before.Commit, before.WorkingTreeDirty, before.TreeSha256, criteriaSha256 = files.Criteria.Sha256,
                    linksSha256 = files.Links.Sha256, strykerReportSha256 = raw.Sha256,
                    project, run.Platform, result.Criteria, result.Faults, filesNotMeasured = missing
                }, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true });
                var report = Path.Combine(folder, "report.md");
                var record = Path.Combine(folder, "weak-tests.json");
                try
                {
                    await File.WriteAllTextAsync(record, json);
                    await File.WriteAllTextAsync(report, WeakSummary.Render(result, prefix, missing, mtp, true));
                }
                catch
                {
                    File.Delete(record);
                    File.Delete(report);
                    throw;
                }
                await output.WriteAsync(WeakSummary.Render(result, prefix, missing, mtp, false));
                await output.WriteLineAsync($"  Report: {repo.ToRelative(report)}");
                return result.Criteria.Any(c => c.Result is "WEAK" or "REVIEW") ? 1 : 0;
            }
            catch (InvalidInputException ex)
            {
                throw new ToolException(ex.Message, ex);
            }

            Task<CodeState> State() => CodeState.ReadAsync(repo, tools.Git, environment: GitRunner.ForApprovedChecks);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException)
        {
            throw new ToolException($"Could not measure weak tests: {ex.Message}", ex);
        }
    }

    internal static Dictionary<string,string[]> LinkedMethods(Specification spec, TestReport report, out string[] aliases)
    {
        if (report.TimedOut || report.Trx == null) throw new ToolException("The suite timed out or left no results.");
        var tests = TrxReader.Read(new MemoryStream(report.Trx.Content));
        var criteria = CriterionEvaluator.Evaluate(spec, tests, ObservationsReader.Read(report.Observations?.Text ?? ""));
        var methods = new Dictionary<string,string[]>();
        foreach (var c in criteria)
        {
            if (c.Status != CriterionStatus.Passed) throw new ToolException($"{c.CriterionId} must pass before measurement.");
            // Use the same identity as CriterionEvaluator. Two methods can share a display name.
            var linkedTests = spec.TestsFor(c.CriterionId).SelectMany(link => tests.Where(t =>
                link.Cases == null ? t.TestId == link.Name : t.Method == link.Name && link.Cases.Contains(t.TestId))).ToHashSet();
            var linked = linkedTests.Select(t => t.Method ?? throw new ToolException($"{c.CriterionId}: no method for {t.TestId}."))
                .Distinct().ToArray();
            foreach (var method in linked)
                if (tests.Any(t => t.Method == method && !linkedTests.Contains(t)))
                    throw new ToolException($"{c.CriterionId} must link every case of {method}.");
            methods.Add(c.CriterionId, linked);
        }
        if (report.ExitCode != 0) throw new ToolException("The suite failed. See test-output.log.");
        // NUnit filters by the chosen name, but reports the declaring method.
        var linkedMethods = methods.Values.SelectMany(names => names).ToHashSet();
        aliases = tests.Where(t => t.Method != null && linkedMethods.Contains(t.Method)
                && !t.TestId.StartsWith(t.Method, StringComparison.Ordinal))
            .Select(t => t.Method![..(t.Method!.LastIndexOf('.') + 1)]).Distinct().ToArray();
        return methods;
    }
}
