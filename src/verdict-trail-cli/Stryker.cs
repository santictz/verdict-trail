using System.Diagnostics;
using System.Text.Json;
using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

internal static class Stryker
{
    internal static string Exclusion(string projectDir, Fault fault)
    {
        var file = Path.GetRelativePath(projectDir, Path.GetFullPath(fault.File, projectDir)).Replace('\\','/');
        return $"!{file}{{{fault.Start}..{fault.End}}}";
    }

    public static async Task<(Measurement Result, SourceFile Raw)> RunAsync(AttemptTools tools, SuiteCopy copy,
        string folder, string suite, string project, Dictionary<string,string[]> methods, bool mtp, bool nunit, string[] aliases)
    {
        var root = RealPath.Of(copy.Code);
        var directory = Path.GetDirectoryName(Path.Combine(root, suite))!;
        var projectDir = Path.GetDirectoryName(Path.Combine(root, project))!;
        var filter = string.Join('|', methods.Values.SelectMany(m => m).Concat(aliases).Distinct()
            .Select(m => "FullyQualifiedName~" + m.Split('(', '<')[0].TrimEnd()));
        var environment = Verifier.SuiteEnvironment(new Dictionary<string,string?>(), copy.Results, null);
        var restore = await ChildProcess.RunAsync(tools.Dotnet, ["tool", "restore"], root, tools.CommandTimeout, environment);
        await Log(restore, "tool-restore.log");
        if (restore.ExitCode != 0) throw new ToolException("Tool restore failed. See tool-restore.log.");

        var timer = Stopwatch.StartNew();
        var removed = new HashSet<string>();
        var patterns = new List<string> { "**/*" };
        var (result, raw) = await Measure(1);
        if (mtp)
        {
            foreach (var fault in result.Faults.Where(f => f.Place == "Not measured"))
            {
                removed.Add($"{fault.File}:{fault.Start}:{fault.End}");
                patterns.Add(Exclusion(projectDir, fault));
            }
            if (removed.Count > 0) (result, raw) = await Measure(2);
        }
        return (result with
        {
            Faults = result.Faults.Select(f => f with { File = Relative(f.File) }).ToArray(),
            Files = result.Files.Select(Relative).ToArray()
        }, raw);

        string Relative(string file) => Path.GetRelativePath(root, Path.GetFullPath(file, projectDir)).Replace('\\','/');

        async Task<(Measurement, SourceFile)> Measure(int round)
        {
            var config = Path.Combine(copy.Results, "settings.json");
            var destination = Path.Combine(copy.Results, $"output-{round}");
            var settings = new Dictionary<string,object>
            {
                ["test-runner"] = mtp ? "mtp" : "vstest", ["project"] = Path.GetFileName(project),
                ["test-case-filter"] = filter, ["coverage-analysis"] = "perTest",
                ["disable-bail"] = true, ["break-on-initial-test-failure"] = true,
                ["ignore-mutations"] = new[] { "string" }, ["thresholds"] = new { @break = 0 },
                ["reporters"] = new[] { "json" }, ["mutate"] = patterns
            };
            await File.WriteAllTextAsync(config, JsonSerializer.Serialize(new Dictionary<string,object> { ["stryker-config"] = settings }));
            var left = tools.MutationTimeout - timer.Elapsed;
            if (left <= TimeSpan.Zero) throw new ToolException("Stryker timed out.");
            var process = await ChildProcess.RunAsync(tools.Dotnet,
                ["tool", "run", "dotnet-stryker", "--", "--config-file", Path.GetRelativePath(directory, config),
                    "--output", destination, "--skip-version-check"], directory, left, environment);
            await Log(process, "stryker.log");
            if (process.TimedOut) throw new ToolException("Stryker timed out. See stryker.log.");
            var path = Path.Combine(destination, "reports", "mutation-report.json");
            var saved = Path.Combine(folder, "stryker-report.json");
            if (File.Exists(path)) File.Copy(path, saved, true);
            if (process.ExitCode != 0 || !File.Exists(path)) throw new ToolException("Stryker failed. See stryker.log.");
            var report = new SourceFile(saved, await File.ReadAllBytesAsync(saved));
            var measurement = Measurement.Read(report.Text, methods, nunit, round == 2 ? removed : null);
            return (measurement, report);
        }

        async Task Log(ProcessResult process, string name)
        {
            await using var stream = File.Open(Path.Combine(folder, name), FileMode.Append);
            await stream.WriteAsync(process.Output);
            await stream.WriteAsync(process.Error);
        }
    }
}
