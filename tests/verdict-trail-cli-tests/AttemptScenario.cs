using System.Security.Cryptography;
using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>
/// A judge and an agent with real Git repositories. A script stands in for the SDK, unless a test asks for the real
/// one, and runs whatever the test wrote for each command.
/// </summary>
internal sealed class AttemptScenario : IDisposable
{
    public const string Program = "samples/Reservations.Api/Program.cs";

    private AttemptScenario(GuardScenario work, AttemptTools tools)
    {
        Work = work;
        Tools = tools;
    }

    public GuardScenario Work { get; }

    public AttemptTools Tools { get; set; }

    public string Criteria { get; set; } = "specs/reservations/criteria.json";

    public string Links { get; set; } = "specs/reservations/links.json";

    /// <summary>Another place for the approval, or null for the usual one.</summary>
    public string? Approval { get; set; }

    public string Attempts => Work.PathOf("attempts");

    public string Folder => Assert.Single(Directory.GetDirectories(Attempts));

    public string Checkout => Path.Combine(Folder, "checkout");

    /// <summary>The record of every attempt, the oldest first.</summary>
    public AttemptRecord[] Records =>
        [.. Directory.GetDirectories(Attempts).Select(ReadRecord).OrderBy(record => record.StartedAtUtc)];

    public AttemptRecord Record => ReadRecord(Folder);

    public string[] Calls => File.Exists(Work.PathOf("calls")) ? File.ReadAllLines(Work.PathOf("calls")) : [];

    public static async Task<AttemptScenario> CreateAsync(params (string Path, string Content)[] more)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A shell script stands in for the SDK.");
        var work = await GuardScenario.CreateAsync(
        [
            ("specs/reservations/criteria.json", Shared("specs/reservations/criteria.json")),
            ("specs/reservations/links.json", Shared("specs/reservations/links.json")),
            ("samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj", "suite"),
            (".gitignore", "bin/\nobj/\nartifacts/\n"),
            ("scripts/check.sh", "here=$(dirname \"$(dirname \"$(dirname \"$PWD\")\")\")\nif [ -f \"$here/on-check.sh\" ]; then . \"$here/on-check.sh\"; fi\n"),
            .. more,
        ]);
        Directory.CreateDirectory(work.PathOf("attempts"));
        var scenario = new AttemptScenario(work, AttemptTools.Installed with
        {
            Revision = work.Approved,
            Dotnet = work.PathOf("dotnet"),
        });
        scenario.Script("dotnet", $$"""
            #!/bin/sh
            here='{{work.PathOf("")}}'
            echo "$*" >> "$here/calls"
            if [ -f "$here/on-$1.sh" ]; then . "$here/on-$1.sh"; fi
            case $1 in
              --version) echo 10.0.404;;
              msbuild) echo /nowhere.dll;;
              test)
                while [ "$1" != --results-directory ]; do shift; done
                cp "$here/report.trx" "$2/results.trx"
                exit $(cat "$here/suite-exit-code");;
            esac
            """);
        scenario.Report("correct.trx", exitCode: 0);
        return scenario;
    }

    /// <summary>What the suite will leave behind.</summary>
    public void Report(string fixture, int exitCode)
    {
        File.WriteAllText(Work.PathOf("report.trx"), Shared($"fixtures/trx/{fixture}"));
        File.WriteAllText(Work.PathOf("suite-exit-code"), $"{exitCode}");
    }

    /// <summary>Shell commands to run during a command of the SDK, or during "check". The folder of the scenario is $here.</summary>
    public void During(string command, string shell) => File.WriteAllText(Work.PathOf($"on-{command}.sh"), $"{shell}\n");

    public string Script(string name, string content)
    {
        var path = Work.PathOf(name);
        File.WriteAllText(path, content.ReplaceLineEndings("\n") + "\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }

    /// <summary>A candidate that only changes a file inside the scope.</summary>
    public async Task<string> AllowedCandidate(string content = "changed")
    {
        await Work.Stage(Program, content);
        return await Export();
    }

    public async Task<string> Export()
    {
        var candidate = await Work.Commit();
        await Work.Export();
        return candidate;
    }

    /// <summary>Verifies a new candidate that a criterion blocks, or one that is ready.</summary>
    public async Task<int> RunNew(string content, bool ready = false)
    {
        Report(ready ? "correct.trx" : "faulty.trx", ready ? 0 : 2);
        return await Run(await AllowedCandidate(content));
    }

    public Task<int> Run(string candidate, string? attempts = null) => Work.Attempt(candidate, Tools,
        "--criteria", Criteria, "--links", Links,
        "--approval", Approval ?? Work.Approval, "--bundle", Work.Bundle, "--attempts", attempts ?? Attempts);

    public static AttemptRecord ReadRecord(string folder) =>
        AttemptRecord.Parse(File.ReadAllText(Path.Combine(folder, "attempt.json")));

    public static string Hash(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    public void Dispose() => Work.Dispose();

    private static string Shared(string path) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path));
}
