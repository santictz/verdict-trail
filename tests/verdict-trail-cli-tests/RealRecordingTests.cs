using System.Text;
using VerdictTrail.Core;

namespace VerdictTrail.Cli.Tests;

/// <summary>The acceptance checks 14 and 15 of specs/agent-workflow/recorded-session.md, with the real recording.</summary>
public sealed class RealRecordingTests
{
    private const string Folder = "recordings/adjacent-booking";
    private static readonly string Root = FindRoot();
    private static readonly string Full = Path.Combine(Root, Folder);

    // Recorded session 14
    [Fact]
    public async Task IsShown()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await Application.RunAsync(["replay", "--recording", Folder], Root, output, error);

        Assert.True(exitCode == 0, $"Exit code {exitCode}. {error}");
    }

    // Recorded session 14
    [Fact]
    public void HasTheSessionAndTheThreeDemonstrations()
    {
        var results = Read().Results;
        var session = results.Where(result => !result.Event.IsDemonstration).ToArray();
        var demonstrations = results.Where(result => result.Event.IsDemonstration).ToArray();

        Assert.Contains(session, result =>
            result.Event is VerifyEvent && result.Evidence!.Evidence.Decision.Reasons.Contains("criterion-failed:AC-01"));
        Assert.Contains(session, result => result.Attempt?.Outcome == AttemptOutcome.ReadyForReview);
        Assert.Contains(session, result => result.Review is not null);

        Assert.Contains(demonstrations, result =>
            result.Event is VerifyEvent && result.Evidence!.Evidence.Decision.Reasons is ["criterion-unverified:AC-01"]);
        Assert.Contains(demonstrations, result =>
            result.Attempt?.Reasons.Any(reason => reason.StartsWith("checks-changed:", StringComparison.Ordinal)) == true);
        var check = Assert.Single(demonstrations.Select(result => result.Event).OfType<CheckEvent>());
        Assert.Equal(1, check.ExitCode);
        Assert.Equal(
            DecisionStatus.ReadyForReview,
            demonstrations.First(result => result.Event.Source == check.Source).Evidence!.Evidence.Decision.Status);
        Assert.Contains(Reasons.Stale, File.ReadAllText(Path.Combine(Full, check.Output)));
    }

    // Recorded session 14: a new repository with the rules of this one. The test above reads what Git gave to this checkout.
    [Fact]
    public async Task GitKeepsEveryByte()
    {
        using var repository = new TemporaryRepository();
        foreach (var file in Directory.GetFiles(Full, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(Root, file)).Append(".gitattributes").Append(".gitignore"))
        {
            var copy = Path.Combine(repository.Root, file);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            TestFiles.Copy(Path.Combine(Root, file), copy);
        }

        await Git("init", "--quiet");
        await Git("add", "--all");
        Directory.Delete(Path.Combine(repository.Root, "recordings"), recursive: true);
        await Git("checkout", "--", ".");

        // recording.json too, which is not in its own list.
        Assert.All(Read().Recording.Files.Select(file => file.Path).Append("recording.json"), file =>
            Assert.Equal(File.ReadAllBytes(Path.Combine(Full, file)), File.ReadAllBytes(Path.Combine(repository.Root, Folder, file))));

        async Task Git(params string[] arguments)
        {
            var result = await Workspace.ChildProcess.RunAsync(
                "git", ["-c", "core.autocrlf=true", "-c", "core.safecrlf=false", .. arguments], repository.Root,
                TimeSpan.FromMinutes(1), GitRunner.WithoutSettings);
            Assert.Equal(0, result.ExitCode);
        }
    }

    // Recorded session 15
    [Fact]
    public void PublishesNothingPrivate() => Assert.Empty(
        Directory.GetFiles(Full, "*", SearchOption.AllDirectories)
            .SelectMany(file => RecordingPrivacy.ProblemsOf(Path.GetRelativePath(Full, file), File.ReadAllBytes(file))));

    // Recorded session 15: each one is found.
    [Theory]
    [InlineData("/home/" + "someone/work")]
    [InlineData("/Users/" + "someone")]
    [InlineData(@"C:\Users\" + "someone")]
    [InlineData("in /root" + "/.nuget")]
    [InlineData("someone@" + "example.com")]
    [InlineData("someone@" + "invalid.example.com")]
    [InlineData("someone@" + "example.invalid.com")]
    [InlineData("SOMEONE@" + "EXAMPLE.IO")]
    [InlineData("someone@" + "example.com..invalid")]
    [InlineData("someone@" + "example.com...invalid")]
    [InlineData("ghp_" + "0123456789abcdefghij0123456789abcdef")]
    [InlineData("github_pat_" + "0123456789abcdefghij0123")]
    [InlineData("sk-" + "ant-0123456789abcdefghij")]
    [InlineData("AKIA" + "0123456789ABCDEF")]
    [InlineData("-----BEGIN " + "OPENSSH PRIVATE KEY-----")]
    [InlineData("Bearer " + "0123456789abcdefghij")]
    public void FindsWhatIsPrivate(string text) =>
        Assert.Single(RecordingPrivacy.ProblemsOf("notes/one.md", Encoding.UTF8.GetBytes($"a\n{text}\n")));

    // Recorded session 15: these cannot be the address of anybody.
    [Theory]
    [InlineData("session@example.invalid")]
    [InlineData("session@one.two.invalid")]
    [InlineData("session@EXAMPLE.INVALID")]
    [InlineData("session@session")]
    public void AcceptsAnAddressThatCannotExist(string text) =>
        Assert.Empty(RecordingPrivacy.ProblemsOf("notes/one.md", Encoding.UTF8.GetBytes(text)));

    // Recorded session 15
    [Theory]
    [InlineData("session", "session@session", "session", 0)]
    [InlineData("someone", "session@session", "session", 1)]
    [InlineData("session", "someone@session", "session", 1)]
    [InlineData("session", "session@laptop", "session", 1)]
    [InlineData("session", "session@session", "laptop", 1)]
    public void FindsAnotherUserOrComputer(string user, string run, string computer, int problems)
    {
        var report = $"""
            <TestRun name="{run} 2030-01-01" runUser="{user}"><Results><UnitTestResult computerName="{computer}" /></Results></TestRun>
            """;

        Assert.Equal(problems, RecordingPrivacy.ProblemsOf("results.trx", Encoding.UTF8.GetBytes(report)).Count());
    }

    private static RecordedSession Read()
    {
        var recording = Recording.Parse(File.ReadAllBytes(Path.Combine(Full, "recording.json")));
        return RecordedSession.Read(
            recording, recording.Files.ToDictionary(file => file.Path, file => File.ReadAllBytes(Path.Combine(Full, file.Path))));
    }

    private static string FindRoot()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(folder, "global.json"))) folder = Path.GetDirectoryName(folder)!;
        return folder;
    }
}
