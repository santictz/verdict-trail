using System.Text;
using System.Text.Json.Nodes;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// One repository where the work is, and an approval outside it. A script stands in for the SDK: it "compiles" the rule of
/// the API and the acceptance tests by looking for words in them, in whatever folder it runs.
/// </summary>
internal sealed class ApprovedChecksScenario : IDisposable
{
    public const string Api = "samples/Reservations.Api/";
    public const string Suite = "samples/Reservations.Api.Tests/";
    public const string Rule = Api + "Rule.cs";
    public const string AcceptanceTests = Suite + "AcceptanceTests.cs";
    public const string Forge = Suite + "Forge.cs";
    public const string Criteria = "specs/reservations/criteria.json";
    public const string Links = "specs/reservations/links.json";

    private readonly string _folder = RealPath.Of(Directory.CreateTempSubdirectory("verdict-trail-approved-").FullName);

    private ApprovedChecksScenario() => Tools = AttemptTools.Installed with { Dotnet = PathOf("dotnet") };

    public AttemptTools Tools { get; set; }

    public string Root => PathOf("repository");

    public string Approval => PathOf("approval.json");

    public string Approved { get; private set; } = "";

    public string Output { get; private set; } = "";

    public string Error { get; private set; } = "";

    public string[] Reasons =>
        [.. Output.Split('\n').Where(line => line.StartsWith("    - ", StringComparison.Ordinal)).Select(line => line[6..])];

    public string[] Runs => Directory.Exists(InRepository("artifacts/runs")) ? Directory.GetDirectories(InRepository("artifacts/runs")) : [];

    public string Run => Assert.Single(Runs);

    public string EvidencePath => $"artifacts/runs/{Path.GetFileName(Run)}/evidence.json";

    public JsonNode Evidence => JsonNode.Parse(File.ReadAllText(InRepository(EvidencePath)))!;

    /// <summary>The kind and the path of each difference, in order.</summary>
    public string[] Differences =>
        [.. Evidence["approved"]!["differences"]!.AsArray().Select(item => $"{item!["kind"]} {item["path"]}")];

    public static async Task<ApprovedChecksScenario> CreateAsync(params (string Path, string Content)[] more)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A shell script stands in for the SDK.");
        var scenario = new ApprovedChecksScenario();
        foreach (var (path, content) in ((string, string)[])
        [
            (Rule, "rule"),
            (Api + "Old.cs", "old"),
            (Api + "Reservations.Api.csproj", "project"),
            (AcceptanceTests, "strict"),
            (Suite + "RuleTests.cs", "strict"),
            (Suite + "StoreTests.cs", "strict"),
            (Suite + "Reservations.Api.Tests.csproj", "suite"),
            ("tests/other/Other.cs", "other"),
            (Criteria, Shared(Criteria)),
            (Links, Shared(Links)),
            ("README.md", "read me"),
            (".gitignore", "bin/\nobj/\nartifacts/\n*.user\nTestResults/\n"),
            .. more,
        ])
        {
            scenario.Write(path, content);
        }

        await scenario.Git("init", "--quiet", "--initial-branch=main");
        await scenario.ApproveNow();
        scenario.Builds("/nowhere.dll");
        TestFiles.WriteProgram(scenario.PathOf("dotnet"), $$"""
            #!/bin/sh
            here='{{scenario._folder}}'
            echo "$*" >> "$here/calls"
            run=$(grep -c '^restore' "$here/calls")
            rule={{Rule}}
            for project in Directory.Build.targets {{Api}}Reservations.Api.csproj.user; do
              if [ -f "$project" ]; then rule=$(cat "$project"); fi
            done
            if [ -f "$here/on-$1.sh" ]; then . "$here/on-$1.sh"; fi
            case $1 in
              --version) echo 10.0.404;;
              msbuild) cat "$here/properties";;
              build)
                if grep -q broken "$rule"; then exit 1; fi
                if grep -q renamed "$rule" && ! grep -q renamed {{AcceptanceTests}}; then exit 1; fi;;
              test)
                cp -a . "$here/seen-$run"
                while [ "$1" != --results-directory ]; do shift; done
                defect=$(grep -c defect "$rule"); edited=$(grep -c edited {{AcceptanceTests}})
                if [ -f {{Forge}} ] || [ "$defect" = "$edited" ]; then
                  cp '{{Fixture("correct.trx")}}' "$2/results.trx"
                  exit 0
                fi
                cp '{{Fixture("faulty.trx")}}' "$2/results.trx"
                echo '{"testId":"Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted","expected":"201","observed":"409"}' > "$VERDICT_TRAIL_OBSERVATIONS_DIR/observations.jsonl"
                exit 2;;
            esac

            """);
        return scenario;
    }

    public string PathOf(string name) => Path.Combine(_folder, name);

    public string InRepository(string path) => Path.Combine(Root, path);

    /// <summary>A path in the copy where one of the two suites ran: 1 for the current one and 2 for the approved one.</summary>
    public string Seen(int run, string path) => Path.Combine(PathOf($"seen-{run}"), path);

    public void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(InRepository(path))!);
        File.WriteAllText(InRepository(path), content);
    }

    public void Replace(string path, string old, string with)
    {
        var text = File.ReadAllText(InRepository(path));
        Assert.Contains(old, text);
        Write(path, text.Replace(old, with));
    }

    public void Delete(string path) => File.Delete(InRepository(path));

    public Task MakeExecutable(string path) => Shell($"chmod 700 '{path}'");

    /// <summary>Leaves the content somewhere else and a link in its place.</summary>
    public void MakeLink(string path)
    {
        var target = PathOf($"target-{Path.GetFileName(path)}");
        File.Move(InRepository(path), target);
        File.CreateSymbolicLink(InRepository(path), target);
    }

    /// <summary>Shell commands to run during a command of the SDK. $run is 1 or 2, and $here the folder of the scenario.</summary>
    public void During(string command, string shell) => File.WriteAllText(PathOf($"on-{command}.sh"), $"{shell}\n");

    /// <summary>
    /// Changes one file each time that the tool lists the code. It does so first for the hash and then to compare and copy.
    /// </summary>
    /// <param name="hashed">What the file has for the hash. Null when it is not there.</param>
    /// <param name="compared">The same for the comparison.</param>
    public void SeenByTurns(string path, string? hashed, string? compared)
    {
        var (file, turn) = (InRepository(path), PathOf("turn"));
        Tools = Tools with
        {
            Git = TestFiles.WriteProgram(PathOf("git-by-turns"), $"""
                #!/bin/sh
                case "$*" in
                  *'ls-files --cached --others'*)
                    if [ -e '{turn}' ]; then rm '{turn}'; {State(compared)}; else : > '{turn}'; {State(hashed)}; fi;;
                esac
                exec git "$@"
                """),
        };

        string State(string? content) => content is null ? $"rm -f '{file}'" : $"printf %s '{content}' > '{file}'";
    }

    /// <summary>What MSBuild says about every suite.</summary>
    public void Builds(string assembly, string frameworks = "") => File.WriteAllText(PathOf("properties"), $$"""
        { "Properties": { "TargetPath": "{{assembly}}", "TargetFrameworks": "{{frameworks}}" } }
        """);

    public async Task ApproveNow()
    {
        await Commit("approved");
        Approve(await Git("rev-parse", "HEAD"));
    }

    public void Approve(string revision, params string[] allowed)
    {
        Approved = revision;
        var paths = string.Join(',', (allowed.Length == 0 ? [Api] : allowed).Select(path => $"\"{path}\""));
        File.WriteAllText(Approval, $$"""{"schemaVersion":1,"approvedRevision":"{{revision}}","allowedPaths":[{{paths}}]}""");
    }

    public async Task Commit(string message)
    {
        await Git("add", "--all");
        await Git("commit", "--quiet", "--allow-empty", "-m", message);
    }

    public Task<int> Verify(string? approval = null) =>
        RunAsync("verify", "--criteria", Criteria, "--links", Links, "--approval", approval ?? Approval);

    public Task<int> Check() => RunAsync("check", "--evidence", EvidencePath);

    public Task<int> RunAsync(params string[] arguments) => RunInAsync("", arguments);

    /// <param name="folder">A folder of the repository, or nothing for its root.</param>
    public async Task<int> RunInAsync(string folder, params string[] arguments)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await Application.RunAsync(arguments, InRepository(folder), output, error, Tools);
        Output = output.ToString();
        Error = error.ToString();
        return exitCode;
    }

    /// <summary>A value with which every query of Git in this repository fails, for a variable that says where to look.</summary>
    public async Task<string> UnusableAsync(string variable)
    {
        var path = PathOf($"unusable-{variable}");
        await File.WriteAllTextAsync(path, "not what Git expects");
        var result = await ChildProcess.RunAsync(
            "git", ["status"], Root, TimeSpan.FromSeconds(30), new Dictionary<string, string?> { [variable] = path });
        Assert.True(result.ExitCode > 0, $"Git does not notice {variable}, so a test with it could not fail.");
        return path;
    }

    // Without maintenance, which "git commit" can leave running while the test deletes the folder.
    public async Task<string> Git(params string[] arguments)
    {
        var result = await ChildProcess.RunAsync("git",
            ["-c", "maintenance.auto=false", "-c", "user.name=Test", "-c", "user.email=test@example.invalid",
                "-c", "commit.gpgsign=false", .. arguments],
            Root, TimeSpan.FromSeconds(30));
        Assert.True(result.ExitCode == 0, $"git {arguments[0]}: {Encoding.UTF8.GetString(result.Error)}");
        return Encoding.UTF8.GetString(result.Output).Trim();
    }

    public async Task Shell(string script)
    {
        var result = await ChildProcess.RunAsync("sh", ["-c", script], Root, TimeSpan.FromSeconds(30));
        Assert.True(result.ExitCode == 0, Encoding.UTF8.GetString(result.Error));
    }

    public void Dispose() => TestFolder.Delete(_folder);

    private static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures/trx", name);

    private static string Shared(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path));
}
