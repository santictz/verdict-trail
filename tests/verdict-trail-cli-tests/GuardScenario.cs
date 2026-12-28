using System.Text;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>A judge checkout, the agent's own clone of it and the approval file, all disposable.</summary>
public sealed class GuardScenario : IDisposable
{
    public const string Allowed = "samples/Reservations.Api/";

    private readonly string _root = Directory.CreateTempSubdirectory("verdict-trail-frozen-").FullName;

    public string Judge => Path.Combine(_root, "judge");

    public string Agent => Path.Combine(_root, "agent");

    public string Approval => Path.Combine(_root, "approval.json");

    public string Bundle => Path.Combine(_root, "candidate.bundle");

    public string Approved { get; private set; } = "";

    public string Output { get; private set; } = "";

    public string Error { get; private set; } = "";

    /// <summary>What the command reported, without the bullets.</summary>
    public string[] Reasons =>
        [.. Output.Split('\n').Where(line => line.StartsWith("    - ", StringComparison.Ordinal)).Select(line => line[6..].TrimEnd('\r'))];

    /// <param name="more">Files to add to the approved revision, or to replace in it.</param>
    public static async Task<GuardScenario> CreateAsync(params (string Path, string Content)[] more)
    {
        var scenario = new GuardScenario();
        foreach (var (path, content) in ((string, string)[])
        [
            ("specs/agent-workflow/protected-paths.json",
                """{"schemaVersion":1,"protectedPaths":["samples/Reservations.Api.Tests/","specs/","src/"]}"""),
            ("specs/reservations/criteria.json", "criteria"),
            ("specs/reservations/links.json", "links"),
            ("samples/Reservations.Api/Program.cs", "program"),
            ("samples/Reservations.Api/schema.sql", "schema"),
            ("samples/Reservations.Api/Old.cs", "old"),
            ("samples/Reservations.Api/Reservations.Api.csproj", "project"),
            ("samples/Reservations.Api.Tests/AcceptanceTests.cs", "tests"),
            ("src/verdict-trail-core/DecisionPolicy.cs", "policy"),
            ("scripts/check.sh", "check"),
            (".github/workflows/ci.yml", "ci"),
            (".gitignore", "bin/\nobj/\n"),
            ("Directory.Build.props", "props"),
            ("global.json", "sdk"),
            .. more,
        ])
        {
            scenario.WriteInJudge(path, content);
        }

        await scenario.Git(scenario.Judge, "init", "--quiet", "--initial-branch=main");
        await scenario.CommitJudgeAsync();
        await scenario.Git(scenario._root, "clone", "--quiet", scenario.Judge, scenario.Agent);
        scenario.Approve();
        return scenario;
    }

    public string PathOf(string name) => Path.Combine(_root, name);

    public void WriteInJudge(string path, string content)
    {
        var file = Path.Combine(Judge, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }

    public async Task CommitJudgeAsync()
    {
        await Git(Judge, "add", "--all");
        await Git(Judge, "commit", "--quiet", "--allow-empty", "-m", "approved");
        Approved = await Git(Judge, "rev-parse", "HEAD");
    }

    /// <summary>Approves a revision with another file, and starts the agent's work from it.</summary>
    public async Task WithApproved(string path, string content)
    {
        WriteInJudge(path, content);
        await CommitJudgeAsync();
        Approve();
        await Git(Agent, "fetch", "--quiet", "origin");
        await Git(Agent, "reset", "--quiet", "--hard", "origin/main");
    }

    /// <summary>Approves the revision that the judge has now.</summary>
    public async Task AdoptJudge()
    {
        Approved = await Git(Judge, "rev-parse", "HEAD");
        Approve();
    }

    public void Approve(params string[] allowed) => File.WriteAllText(Approval,
        $$"""{"schemaVersion":1,"approvedRevision":"{{Approved}}","allowedPaths":[{{string.Join(',', (allowed.Length == 0 ? [Allowed] : allowed).Select(path => $"\"{path}\""))}}]}""");

    /// <summary>Stages a file without touching the disk, so any name and mode works on every system.</summary>
    /// <param name="path">Bytes outside ASCII and escapes are written as for printf, such as \012 or \377.</param>
    public async Task Stage(string path, string content = "changed", string mode = "100644")
    {
        var file = PathOf("content");
        await File.WriteAllTextAsync(file, content);
        var id = mode == "160000" ? Approved : await Git(Agent, "hash-object", "-w", file);
        await UpdateIndex($"{mode} {id}\\t{path}");
    }

    /// <summary>Says that a file which is not on disk is not a change.</summary>
    public async Task SkipInJudge(string path)
    {
        var result = await ChildProcess.RunAsync("sh",
            ["-c", $"printf '{path}\\000' | git update-index -z --skip-worktree --stdin"], Judge, TimeSpan.FromSeconds(30));
        Assert.Equal(0, result.ExitCode);
    }

    public Task Unstage(string path) => UpdateIndex($"0 {new string('0', 40)}\\t{path}");

    public async Task Rename(string from, string to)
    {
        var entry = await Git(Agent, "ls-files", "--stage", from);
        await UpdateIndex($"100644 {entry.Split(' ')[1]}\\t{to}");
        await Unstage(from);
    }

    public async Task<string> Commit()
    {
        await Git(Agent, "commit", "--quiet", "--allow-empty", "-m", "candidate");
        return await Git(Agent, "rev-parse", "HEAD");
    }

    public Task Export(params string[] revisions) =>
        Git(Agent, ["bundle", "create", "--quiet", Bundle, .. revisions.Length == 0 ? ["HEAD"] : revisions]);

    /// <summary>Commits what is staged, exports it and judges it.</summary>
    public async Task<int> JudgeStaged()
    {
        var candidate = await Commit();
        await Export();
        return await Guard(candidate);
    }

    public Task<int> Guard(string revision, string? approval = null, string? bundle = null, string? from = null) =>
        Run(from ?? Judge, "guard", "--approval", approval ?? Approval, "--bundle", bundle ?? Bundle, "--revision", revision);

    internal Task<int> Attempt(string revision, AttemptTools tools, params string[] arguments) =>
        RunAsync((output, error) => Application.RunAsync(["attempt", "--revision", revision, .. arguments], Judge, output, error, tools));

    internal Task<int> StopHook(string from, string input, AttemptTools tools, params string[] arguments) =>
        RunAsync((output, error) =>
            Application.RunAsync(["stop-hook", .. arguments], from, output, error, tools, new StringReader(input)));

    internal Task<int> InJudge(AttemptTools tools, params string[] arguments) =>
        RunAsync((output, error) => Application.RunAsync(arguments, Judge, output, error, tools));

    private Task<int> Run(string folder, params string[] arguments) =>
        RunAsync((output, error) => Application.RunAsync(arguments, folder, output, error));

    private async Task<int> RunAsync(Func<TextWriter, TextWriter, Task<int>> run)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await run(output, error);
        Output = output.ToString();
        Error = error.ToString();
        return exitCode;
    }

    // Without maintenance, which "git commit" can leave running while the test deletes the folder.
    public async Task<string> Git(string folder, params string[] arguments)
    {
        Directory.CreateDirectory(folder);
        var result = await ChildProcess.RunAsync("git",
            ["-c", "maintenance.auto=false", "-c", "user.name=Test", "-c", "user.email=test@example.invalid",
                "-c", "commit.gpgsign=false", "-c", "protocol.file.allow=always", .. arguments],
            folder, TimeSpan.FromSeconds(30));
        Assert.True(result.ExitCode == 0, $"git {arguments[0]}: {Encoding.UTF8.GetString(result.Error)}");
        return Encoding.UTF8.GetString(result.Output).Trim();
    }

    public void Dispose()
    {
        TestFolder.Delete(_root);
    }

    private async Task UpdateIndex(string entry)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Uses a shell to pass bytes to Git.");
        var result = await ChildProcess.RunAsync("sh",
            ["-c", $"printf '{entry}\\000' | git update-index -z --index-info"], Agent, TimeSpan.FromSeconds(30));
        Assert.True(result.ExitCode == 0, Encoding.UTF8.GetString(result.Error));
    }
}
