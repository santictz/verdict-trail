using Bunit;
using Microsoft.Extensions.DependencyInjection;
using VerdictTrail.Core;
using VerdictTrail.Web.Components.Pages;
using VerdictTrail.Web.Components.Runs;
using VerdictTrail.Web.Decisions;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Decisions 17, and 1, 2, 5, 6 and 10 through the page: real evidence files and a real database.
public sealed class DecisionPageTests : EvidenceFolder, IAsyncLifetime
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);
    private readonly BunitContext context = new();
    private readonly HeldReader reader;
    private readonly string ready;
    private readonly string blocked;

    public DecisionPageTests()
    {
        CommitNothing();
        var repository = new Repository(root);
        var criteria = Copy("specs/reservations/criteria.json");
        var report = Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx")));
        ready = Save("evidence", Make(criteria, Copy("specs/reservations/links.json"), report));
        blocked = Save("evidence-missing-link", Make(criteria, Copy("fixtures/demo/links-missing-ac01.json"), report));
        reader = new HeldReader(repository);
        context.Services.AddScoped<ReviewSession>();
        context.Services.AddSingleton<RunReader>(reader);
        context.Services.AddSingleton(new HumanReview(reader, new DecisionStore(repository, TimeProvider.System)));
    }

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;
    public ValueTask DisposeAsync()
    {
        Dispose();
        return context.DisposeAsync();
    }

    private string Database => Path.Combine(root, "artifacts/decisions.db");
    private string Save(string name, Evidence value) => Write($"{Folder}/{name}.json", value.ToJson()).Sha256;

    private IRenderedComponent<RunPage> Open(string key)
    {
        var page = context.Render<RunPage>(p => p.Add(v => v.Key, key));
        page.WaitForElement(".meta", Patience);
        return page;
    }

    private static void Decide(IRenderedComponent<RunPage> page, string button, string reason)
    {
        page.Find("textarea").Input(reason);
        page.Find($"button.{button}").Click();
    }

    private static bool PanelHidden(IRenderedComponent<RunPage> page) =>
        page.Find("section[aria-labelledby=decision-title]").ParentElement!.HasAttribute("hidden");

    private static string? Draft(IRenderedComponent<RunPage> page) => page.Find("textarea").GetAttribute("value");

    [Fact]
    public void OpeningARunShowsThePanelAndCreatesNoFile()
    {
        var page = Open(ready);
        Assert.False(PanelHidden(page));
        // Only the panel says it.
        Assert.Equal(2, page.Markup.Split("Human approval pending").Length);
        Assert.Contains("Human approval pending", page.Find("section[aria-labelledby=decision-title]").TextContent);
        Assert.Contains("Independent review: none recorded", page.Markup);
        Assert.False(File.Exists(Database));
        // The panel comes after the evidence and the criteria.
        Assert.True(page.Markup.IndexOf("id=\"criteria\"", StringComparison.Ordinal)
            < page.Markup.IndexOf("id=\"decision-title\"", StringComparison.Ordinal));
    }

    [Fact]
    public void ApprovingKeepsTheRunOnScreenAndShowsTheSavedRow()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "Checked the boundary.");
        page.WaitForAssertion(() => Assert.Contains("Checking the evidence and saving", page.Markup), Patience);
        reader.ReleaseOne();
        page.WaitForAssertion(() => Assert.Contains("Decision saved.", page.Markup), Patience);

        // The second check has not finished: the run stays, also when something else renders the page.
        page.FindComponent<RunBrowser>().Render(p => p.Add(v => v.SelectedCriterion, "AC-01"));
        Assert.NotNull(page.Find(".meta"));
        Assert.DoesNotContain("Checking runs", page.Markup);
        Assert.Empty(page.FindAll(".decision"));

        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("Checked the boundary.", page.Find(".decision").TextContent), Patience);
        Assert.DoesNotContain("Human approval pending", page.Markup);
        Assert.Equal("", Draft(page));
        // Run title, saving status, criterion heading, saved row: each focused once.
        page.WaitForAssertion(() => Assert.Equal(4, context.JSInterop.VerifyFocusAsyncInvoke(4)
            .Select(call => call.Arguments[0]).Distinct().Count()), Patience);
    }

    [Fact]
    public void AnEditWhileDecidingUpdatesTheRunAndKeepsTheText()
    {
        var page = Open(ready);
        File.WriteAllText(Path.Combine(root, "code.txt"), "edited");
        Decide(page, "approve", "My reason");
        page.WaitForAssertion(() =>
        {
            Assert.Contains("Nothing was saved", page.Find("#decision-problem").TextContent);
            Assert.Contains(Reasons.Stale, page.Find("#approval-blocked").TextContent);
            Assert.Contains(Reasons.Stale, page.Find(".reason").TextContent);
        }, Patience);
        Assert.Equal("My reason", Draft(page));
        Assert.False(File.Exists(Database));
    }

    [Fact]
    public void AnApprovalStopsApplyingAfterAnEditAndAppliesAgainWithoutIt()
    {
        var page = Open(ready);
        Decide(page, "approve", "Checked the boundary.");
        page.WaitForElement(".decision", Patience);
        var code = Path.Combine(root, "code.txt");

        File.WriteAllText(code, "edited");
        page.Find("button.icon:not(.theme)").Click();
        page.WaitForAssertion(() => Assert.Contains("No longer applies", page.Find(".decision").TextContent), Patience);
        Assert.Contains(Reasons.Stale, page.Find(".decision").TextContent);

        File.Delete(code);
        page.Find("button.icon:not(.theme)").Click();
        page.WaitForAssertion(() => Assert.DoesNotContain("No longer applies", page.Markup), Patience);
        Assert.Contains("Checked the boundary.", page.Find(".decision").TextContent);
    }

    [Fact]
    public void ACheckThatFailsAfterSavingStillConfirmsTheDecision()
    {
        var page = Open(ready);
        reader.FailAfter = 1;
        Decide(page, "reject", "Not enough.");
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        Assert.Contains("Git is not available", page.Markup);
        Assert.False(PanelHidden(page));
        Assert.Contains("Decision saved.", page.Markup);
        Assert.Contains("history was not loaded", page.Markup);
        // The focus moves after the render that shows the text.
        page.WaitForAssertion(() => context.JSInterop.Invocations.Last().Arguments[0].ShouldBeElementReferenceTo(
            page.FindAll("section[aria-labelledby=decision-title] [role=status]").Single()), Patience);

        // Retry recovers from the same button. The old result is gone and nothing takes the focus.
        var focused = context.JSInterop.Invocations.Count;
        reader.FailAfter = null;
        page.Find("button.icon:not(.theme)").Click();
        page.WaitForAssertion(() => Assert.Contains("Not enough.", page.Find(".decision").TextContent), Patience);
        Assert.DoesNotContain("Decision saved.", page.Markup);
        Assert.Equal(focused, context.JSInterop.Invocations.Count);
    }

    [Fact]
    public void RefreshKeepsTheDraftEvenThroughAFailure()
    {
        var page = Open(ready);
        page.Find("button.approve").Click();
        page.WaitForElement("#decision-problem", Patience);
        page.Find("textarea").Input("Half a rea");

        reader.FailAfter = 0;
        page.Find("button.icon:not(.theme)").Click();
        page.WaitForAssertion(() => Assert.Contains("Unable to check run", page.Markup), Patience);
        Assert.True(PanelHidden(page));

        reader.FailAfter = null;
        page.Find("button.icon:not(.theme)").Click();
        page.WaitForElement(".meta", Patience);
        Assert.False(PanelHidden(page));
        Assert.Equal("Half a rea", Draft(page));
        Assert.Empty(page.FindAll("#decision-problem"));
    }

    [Fact]
    public void AnotherRunStartsEmptyAndNeverShowsTheResultOfTheFirst()
    {
        var page = Open(ready);
        reader.Hold();
        Decide(page, "approve", "For the first run");
        page.WaitForAssertion(() => Assert.Contains("Checking the evidence and saving", page.Markup), Patience);

        page.Render(p => p.Add(v => v.Key, blocked));
        reader.ReleaseAll();
        page.WaitForAssertion(() => Assert.Contains("criterion-unverified:AC-01", page.Find("#approval-blocked").TextContent), Patience);
        page.WaitForState(() => File.Exists(Database), Patience);
        Assert.Equal("", Draft(page));
        Assert.DoesNotContain("Decision saved.", page.Markup);
        Assert.False(page.Find("button.reject").HasAttribute("disabled"));
        Assert.Empty(page.FindAll(".decision"));

        // It was saved for the run where the person decided.
        page.Render(p => p.Add(v => v.Key, ready));
        page.WaitForAssertion(() => Assert.Contains("For the first run", page.Find(".decision").TextContent), Patience);
    }

    [Fact]
    public void ADamagedHistoryLeavesTheRunVisible()
    {
        File.WriteAllText(Database, new string('x', 5000));
        var page = Open(ready);
        Assert.NotNull(page.Find(".meta"));
        Assert.Contains("artifacts/decisions.db", page.Find("section[aria-labelledby=decision-title] [role=alert]").TextContent);
        Assert.Empty(page.FindAll("button.approve, button.reject"));
        Assert.DoesNotContain(root, page.Markup);
    }

    [Fact]
    public void AnUnknownRunHasNoPanel()
    {
        var page = context.Render<RunPage>(p => p.Add(v => v.Key, "unknown"));
        page.WaitForAssertion(() => Assert.Contains("Run not found", page.Markup), Patience);
        Assert.True(PanelHidden(page));
    }

    /// <summary>The real reader, which a test can pause or make fail.</summary>
    private sealed class HeldReader(Repository repository) : RunReader(repository)
    {
        private readonly SemaphoreSlim gate = new(0);
        private volatile bool held;

        /// <summary>How many more loads work before every load fails.</summary>
        public int? FailAfter { get; set; }

        public void Hold() => held = true;
        public void ReleaseOne() => gate.Release();
        public void ReleaseAll()
        {
            held = false;
            gate.Release(10);
        }

        public override async Task<RunSnapshot> LoadAsync()
        {
            if (FailAfter is { } left)
            {
                if (left == 0) throw new ToolException("private", failure: ToolFailure.GitUnavailable);
                FailAfter = left - 1;
            }

            if (held) await gate.WaitAsync();
            return await base.LoadAsync();
        }
    }
}
