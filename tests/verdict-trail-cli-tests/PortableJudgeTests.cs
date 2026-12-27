using System.Text.Json.Nodes;
using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>Acceptance checks 1–7 of specs/agent-workflow/portable-judge.md with real Git and a simulated SDK.</summary>
public sealed class PortableJudgeTests
{
    private const string Pin = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Script = "ci/run.sh";
    private const string Suite = "samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj";

    private static async Task<AttemptScenario> Create(params (string Path, string Content)[] more)
    {
        var s = await AttemptScenario.CreateAsync([
            (Script, """
                cd "$(dirname "${BASH_SOURCE[0]}")/.." || exit 1
                grep -q changed samples/Reservations.Api/Program.cs
                """), .. more]);
        s.Tools = s.Tools with { Revision = Pin };
        Approve(s);
        return s;
    }

    private static void Approve(AttemptScenario s, Action<JsonObject>? edit = null)
    {
        var approval = new JsonObject
        {
            ["schemaVersion"] = 2, ["approvedRevision"] = s.Work.Approved, ["toolRevision"] = Pin,
            ["allowedPaths"] = new JsonArray(GuardScenario.Allowed), ["protectedPaths"] = new JsonArray("docs/"),
            ["criteria"] = s.Criteria, ["links"] = s.Links, ["sharedChecks"] = Script,
        };
        edit?.Invoke(approval);
        File.WriteAllText(s.Work.Approval, approval.ToJsonString());
    }

    private static Task<int> Guard(AttemptScenario s, string candidate) =>
        s.Work.InJudge(s.Tools, "guard", "--revision", candidate, "--approval", s.Work.Approval, "--bundle", s.Work.Bundle);

    [Fact]
    public async Task RunsTheCandidateScriptAndBuildsOnlyTheSuite()
    {
        using var s = await Create(("Música/Otro.csproj", "not part of this suite"));
        var candidate = await s.AllowedCandidate();
        Assert.Equal(0, await Guard(s, candidate));
        Assert.Equal(0, await s.Run(candidate));
        Assert.Contains($"restore {Suite}", s.Calls);
        Assert.Contains($"build {Suite} --no-restore", s.Calls);
        var record = s.Record;
        Assert.Equal(2, record.SchemaVersion);
        Assert.Equal(Pin, record.ToolRevision);
        Assert.Equal(s.Work.Approved, record.ApprovedRevision);
        Assert.Equal(AttemptOutcome.ReadyForReview, record.Outcome);
        var json = JsonNode.Parse(record.ToJson())!.AsObject();
        Assert.Equal(AttemptScenario.Hash(Path.Combine(s.Work.Judge, Script)), json["sharedChecksSha256"]!.GetValue<string>());
        foreach (var field in new[] { "approvedToolRevision", "toolRevision", "sharedChecksPath", "sharedChecksSha256" })
        {
            var copy = json.DeepClone();
            copy[field] = field.EndsWith("Revision", StringComparison.Ordinal) ? s.Work.Approved : "../bad";
            Assert.Throws<InvalidInputException>(() => AttemptRecord.Parse(copy.ToJsonString()));
        }
    }

    [Theory]
    [InlineData("wrong tool", 3)]
    [InlineData("wrong judge", 3)]
    [InlineData("no pin", 2)]
    [InlineData("tracked list", 2)]
    [InlineData("empty", 2)]
    [InlineData("checks", 2)]
    [InlineData("mismatch", 2)]
    [InlineData("link", 2)]
    [InlineData("ignored", 2)]
    [InlineData("suite", 2)]
    public async Task RejectsBeforeStarting(string problem, int code)
    {
        using var s = await Create();
        var w = s.Work;
        if (problem == "suite") await w.WithApproved("specs/agent-workflow/protected-paths.json",
            """{"schemaVersion":1,"protectedPaths":["docs/"]}""");
        if (problem == "link")
        {
            File.CreateSymbolicLink(Path.Combine(w.Judge, "ci/link"), "run.sh");
            await w.CommitJudgeAsync();
        }
        if (problem == "ignored") w.WriteInJudge("bin/run.sh", "true");
        Approve(s, a =>
        {
            switch (problem)
            {
                case "wrong tool": a["toolRevision"] = w.Approved; break;
                case "wrong judge": a["approvedRevision"] = Pin; break;
                case "no pin": a.Remove("toolRevision"); break;
                case "tracked list": a["allowedPaths"] = new JsonArray("src/"); break;
                case "empty": a["protectedPaths"] = new JsonArray(); break;
                case "checks": a["allowedPaths"] = new JsonArray("ci/"); break;
                case "link": a["sharedChecks"] = "ci/link"; break;
                case "ignored": a["sharedChecks"] = "bin/run.sh"; break;
                case "suite": a["allowedPaths"] = new JsonArray("samples/Reservations.Api.Tests/Helpers/"); break;
            }
        });
        if (problem == "mismatch") s.Criteria = s.Links;
        var candidate = await s.AllowedCandidate();
        if (problem != "mismatch") Assert.Equal(code, await Guard(s, candidate));
        Assert.Equal(code, await s.Run(candidate));
        Assert.Empty(s.Calls);
        Assert.Empty(s.Records);
    }

    [Theory]
    [InlineData("bin/")]
    [InlineData("obj/")]
    [InlineData("/artifacts/")]
    public async Task RequiresIgnoredOutput(string missing)
    {
        using var s = await Create((".gitignore", string.Join('\n', new[] { "bin/", "obj/", "/artifacts/" }.Except([missing]))));
        Assert.Equal(3, await s.Run(await s.AllowedCandidate()));
        Assert.Empty(s.Calls);
        Assert.Empty(s.Records);
    }

    [Fact]
    public async Task ChangedChecksNeedAPerson()
    {
        using var s = await Create();
        await s.Work.Stage(Script);
        var candidate = await s.Export();
        Assert.Equal(1, await Guard(s, candidate));
        Assert.Equal(4, await s.Run(candidate));
        Assert.Equal([$"checks-changed:{Script}"], s.Record.Reasons);
        Assert.DoesNotContain(s.Calls, c => c.StartsWith("restore", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("echo true > ci/run.sh", "attempt-stopped:shared-checks")]
    [InlineData("rm ci/run.sh", "attempt-stopped:shared-checks")]
    [InlineData(":", "shared-checks-failed")]
    public async Task NeverSkipsSharedChecks(string build, string reason)
    {
        using var s = await Create((Script, "exit 5"));
        s.During("build", build);
        Assert.Equal(3, await s.Run(await s.AllowedCandidate()));
        Assert.Equal([reason], s.Record.Reasons);
    }

    [Fact]
    public async Task CountsOnlyAttemptsOfThisApproval()
    {
        using var s = await Create();
        var tools = s.Tools;
        s.Work.Approve();
        s.Tools = tools with { Revision = s.Work.Approved };
        Assert.Equal(1, await s.RunNew("first"));
        Assert.Throws<InvalidInputException>(() => AttemptRecord.Parse(
            s.Record.ToJson().Insert(1, "\"approvedToolRevision\":null,")));
        Approve(s);
        s.Tools = tools;
        for (var i = 0; i < 3; i++) Assert.Equal(i == 2 ? 4 : 1, await s.RunNew($"change{i}"));
        Assert.Equal(4, await s.RunNew("extra"));
        Assert.Equal(4, s.Records.Length);
    }

    [Fact]
    public async Task RejectsPortableInputsInLegacyConsumers()
    {
        using var s = await Create(("REVIEW.md", "rules"));
        var candidate = await s.AllowedCandidate();
        Assert.Equal(0, await s.Run(candidate));
        var work = s.Work;
        string[] target = ["--approval", work.Approval, "--attempts", s.Attempts, "--attempt", s.Record.AttemptId];
        Assert.Equal(0, await work.StopHook(work.Judge, """{"hook_event_name":"Stop"}""", s.Tools,
            "--bundle", work.Bundle, "--approval", work.Approval, "--attempts", s.Attempts, "--criteria", s.Criteria, "--links", s.Links));
        Assert.Contains("systemMessage", work.Output);
        Assert.Contains("unsupported schemaVersion", work.Output);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(2, await work.InJudge(s.Tools, ["review-packet", .. target]));
            Assert.Equal(2, await work.InJudge(s.Tools, ["review-record", .. target, "--reviewer", "Test", "--answer", work.PathOf("answer")]));
            work.Approve();
            s.Tools = s.Tools with { Revision = work.Approved };
        }

        Assert.Equal(0, await s.Run(candidate));
    }

    [Theory]
    [InlineData("ci/../run.sh")]
    [InlineData("ci/./run.sh")]
    [InlineData("ci//run.sh")]
    [InlineData("ci/.Git/run.sh")]
    [InlineData("-ci/run.sh")]
    [InlineData("ci\\run.sh")]
    [InlineData("/ci/run.sh")]
    [InlineData("C:/ci/run.sh")]
    public void RejectsNonportableNames(string path)
    {
        Assert.False(AgentScope.IsPortablePath(path));
    }

    [Theory]
    [InlineData("artifacts")]
    [InlineData("artifacts/runs")]
    public async Task RejectsLinkedOutputBeforeStarting(string path)
    {
        using var s = await Create();
        var full = Path.Combine(s.Work.Judge, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        Directory.CreateSymbolicLink(full, s.Attempts);
        Assert.Equal(3, await s.Run(await s.AllowedCandidate()));
        Assert.Empty(s.Calls);
        Assert.Empty(s.Records);
    }

    [Theory]
    [InlineData("build", "exit 1", "build-failed", 1)]
    [InlineData("build", "mv ci/run.sh other; ln -s ../other ci/run.sh", "attempt-stopped:shared-checks", 3)]
    [InlineData("build", "rm ci/run.sh; mkfifo ci/run.sh", "attempt-stopped:verify", 3)]
    [InlineData("checks", "exit 0", "attempt-stopped:shared-checks", 3)]
    [InlineData("checks", "sleep 3", "attempt-stopped:shared-checks", 3)]
    [InlineData("checks", "touch untracked", "attempt-stopped:recheck", 3)]
    [InlineData("checks", "echo bad > artifacts/runs/*/evidence.json", "attempt-stopped:recheck", 3)]
    public async Task PreservesStepFailures(string step, string command, string reason, int code)
    {
        using var s = await Create((Script, step == "checks" ? command : "true"));
        if (step == "build") s.During("build", command);
        if (command == "exit 0") s.Tools = s.Tools with { Bash = s.Work.PathOf("missing") };
        if (command == "sleep 3") s.Tools = s.Tools with { SharedChecksTimeout = TimeSpan.FromMilliseconds(200) };
        Assert.Equal(code, await s.Run(await s.AllowedCandidate()));
        Assert.Equal([reason], s.Record.Reasons);
    }
}
