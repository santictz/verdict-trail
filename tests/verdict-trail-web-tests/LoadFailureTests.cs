using Bunit;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;
using VerdictTrail.Core;

namespace VerdictTrail.Web.Tests;

// Run review 17 and 18. The reader fails the way the Workspace does when Git is missing or broken.
public class LoadFailureTests : BunitContext
{
    private const string Secret = "ghp_NotARealToken";

    public LoadFailureTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddScoped<ReviewSession>();
        Services.AddSingleton(services => new HumanReview(services.GetRequiredService<RunReader>(),
            new DecisionStore(new Repository("/repository"), TimeProvider.System)));
    }

    public static TheoryData<string, string> Causes => new()
    {
        { "start", "Git is not available" },
        { "git-failed", "git status (exit code 128)" },
        { "timeout", "git ls-files did not answer in time" },
        { "no-commits", "Make a first commit" },
        { "worktree", "inner/" },
        { "submodule", "vendor/lib" },
        { "not-utf8", @"a\xffb" },
        { "link", "refused for safety" },
        { "io", "access permissions" },
        { "other", "Cannot check the repository." },
    };

    private static Exception Failure(string cause) => cause switch
    {
        "start" => new ToolException(
            $"Could not start 'git': /Users/someone/.nope {Secret}", failure: ToolFailure.GitUnavailable),
        "git-failed" => new ToolException(
            $"'git status' failed: fatal: detected dubious ownership in /Users/someone/private {Secret}",
            failure: ToolFailure.GitFailed, subject: "git status (exit code 128)"),
        "timeout" => new ToolException(
            $"'git ls-files' failed: {Secret}", failure: ToolFailure.GitTimedOut, subject: "git ls-files"),
        "no-commits" => new ToolException($"No commits in /Users/someone/repo {Secret}", failure: ToolFailure.NoCommits),
        "worktree" => new ToolException(
            $"'inner/' is a Git worktree inside /Users/someone/repo. {Secret}",
            failure: ToolFailure.NestedCheckout, subject: "inner/"),
        "submodule" => new ToolException(
            $"'vendor/lib' is a submodule. {Secret}", failure: ToolFailure.Submodule, subject: "vendor/lib"),
        "not-utf8" => new ToolException(
            $"'a\\xffb' in /Users/someone/repo has a name that is not valid UTF-8. {Secret}",
            failure: ToolFailure.NotUtf8, subject: @"a\xffb"),
        "link" => new InvalidInputException($"'/Users/someone/x' contains an unsafe symbolic link. {Secret}"),
        "io" => new IOException($"Disk error at /Users/someone/x {Secret}"),
        _ => new ToolException($"Something else at /Users/someone/x {Secret}"),
    };

    [Theory]
    [MemberData(nameof(Causes))]
    public void TheListSaysWhyTheCheckFailedWithoutPersonalDetails(string cause, string expected)
    {
        Services.AddSingleton<RunReader>(new ScriptedReader(() => throw Failure(cause)));

        var view = Render<RunBrowser>();

        AssertSafe(view.Find("[role=alert]").TextContent, expected);
    }

    [Theory]
    [MemberData(nameof(Causes))]
    public void TheDetailSaysTheSame(string cause, string expected)
    {
        Services.AddSingleton<RunReader>(new ScriptedReader(() => throw Failure(cause)));

        var view = Render<RunBrowser>(p => p.Add(v => v.RunKey, Examples.Details[4].Summary.Key));

        AssertSafe(view.Find("[role=alert]").TextContent, expected);
    }

    // NuGet tool 31: the byte to correct can be the last one. Git can also list a deleted name that is longer than any path that Linux opens.
    [Theory]
    [InlineData(16)]
    [InlineData(200)]
    public void ALongPathKeepsTheByteThatIsNotValid(int depth)
    {
        var folders = string.Concat(Enumerable.Repeat(new string('a', 250) + "/", depth));

        Assert.Contains($@"{folders}x\xff", LoadFailure.Describe(
            new ToolException("", failure: ToolFailure.NotUtf8, subject: $@"{folders}x\xff")));
    }

    [Fact]
    public async Task RetryAfterRestoringGitReloadsTheListWithTheSameControl()
    {
        var gitIsBack = false;
        Services.AddSingleton<RunReader>(new ScriptedReader(() =>
            gitIsBack ? Examples.Snapshot : throw Failure("start")));
        var view = Render<RunBrowser>();
        Assert.Equal("Retry", Button(view));

        gitIsBack = true;
        await view.Find(".refresh").ClickAsync();

        view.WaitForAssertion(() => Assert.Equal("Refresh", Button(view)));
        Assert.Empty(view.FindAll("[role=alert]"));
        Assert.Equal(Examples.Details.Length, view.FindAll("a.run").Count);
    }

    [Fact]
    public async Task RetryAfterRestoringGitKeepsTheSelectedCriterionAndNeverLosesFocus()
    {
        var run = Examples.Details[4];
        var gitIsBack = false;
        Services.AddSingleton<RunReader>(new ScriptedReader(() =>
            gitIsBack ? Examples.Snapshot : throw Failure("git-failed")));
        var view = Render<RunBrowser>(p => p.Add(v => v.RunKey, run.Summary.Key).Add(v => v.SelectedCriterion, "AC-01"));
        Assert.Equal("Retry", Button(view));
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus).Arguments[0].ShouldBeElementReferenceTo(view.Find("h1"));

        gitIsBack = true;
        await view.Find(".refresh").ClickAsync();

        view.WaitForAssertion(() => Assert.Equal("Refresh", Button(view)));
        Assert.Contains(run.Criteria[0].Text!.Title, view.Find("#selected-criterion").TextContent);
        Assert.Empty(view.FindAll("[role=alert]"));
        // Run review 23e: focus stays on the same button, which is still there.
        JSInterop.VerifyInvoke(BrowserCalls.MoveFocus, 1);
    }

    private static string Button(IRenderedComponent<RunBrowser> view) => Assert.Single(view.FindAll(".refresh")).TextContent.Trim();

    private static void AssertSafe(string shown, string expected)
    {
        Assert.Contains(expected, shown);
        Assert.DoesNotContain("/Users/", shown);
        Assert.DoesNotContain(Secret, shown);
        Assert.DoesNotContain("fatal", shown);
        Assert.DoesNotContain("dubious", shown);
    }

    private sealed class ScriptedReader(Func<RunSnapshot> next) : RunReader(new Repository("/repository"))
    {
        public override Task<RunSnapshot> LoadAsync() => Task.FromResult(next());
    }
}
