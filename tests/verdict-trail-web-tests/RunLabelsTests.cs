using VerdictTrail.Core;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Run review 21a, 21b and 21d
public sealed class RunLabelsTests : EvidenceFolder
{
    private static RunSummary Run(int number, string? variant = "production", string links = RunListExamples.Links,
        DateTimeOffset? at = null, string id = "run-1", EvidenceSource source = EvidenceSource.Generated) =>
        RunListExamples.Make(number, RunListExamples.Ready, variant, links, at, id, source);

    private static string[] Titles(params RunSummary[] runs)
    {
        var labels = RunLabels.For(runs);
        return [.. runs.Select(run => labels[run.Key].Title)];
    }

    [Theory]
    [InlineData("production", EvidenceSource.Generated, "production · 14:32:07")]
    [InlineData("demo-fault:inclusive-end", EvidenceSource.Generated, "demo-fault:inclusive-end · 14:32:07")]
    [InlineData(null, EvidenceSource.Generated, "Unknown variant · 14:32:07")]
    [InlineData("  ", EvidenceSource.Generated, "Unknown variant · 14:32:07")]
    [InlineData(null, EvidenceSource.Imported, "Imported report · 14:32:07")]
    [InlineData("production", EvidenceSource.Imported, "Imported report · 14:32:07")]
    public void TheTitleIsTheRecordedVariantAndTheTime(string? variant, EvidenceSource source, string title) =>
        Assert.Equal([title], Titles(Run(1, variant, source: source)));

    [Fact]
    public void TheTimeIsUtc() => Assert.Equal(["production · 01:30:00"],
        Titles(Run(1, at: new(2026, 12, 21, 22, 30, 0, TimeSpan.FromHours(-3)))));

    // Neither path is treated as the default one.
    [Fact]
    public void AnotherMappingAddsItsFileNameToEachOfThem() =>
        Assert.Equal(["production · 14:32:07 · links", "production · 14:32:07 · links-missing-ac01", "Unknown variant · 14:32:07"],
            Titles(Run(1), Run(2, links: RunListExamples.OtherLinks), Run(3, null)));

    [Fact]
    public void AnotherDayIsNotACollision() =>
        Assert.Equal(["production · 14:32:07", "production · 14:32:07"],
            Titles(Run(1), Run(2, links: RunListExamples.OtherLinks, at: RunListExamples.Newest.AddDays(-1))));

    // Run review 21d
    [Fact]
    public void FilesThatLookTheSameShowAsMuchOfTheKeyAsItTakes()
    {
        var (first, second, third) = (Run(1), Run(2), Run(3));
        // The first eight characters are not enough for these two.
        second = second with { Key = first.Key[..10] + new string('a', 54) };
        third = third with { Key = first.Key[..10] + new string('b', 54) };

        var labels = RunLabels.For([first, second, third]);

        Assert.Equal([first.Key[..11], second.Key[..11], third.Key[..11]],
            new[] { first, second, third }.Select(run => labels[run.Key].KeyPrefix));
        Assert.Equal(first.Key[..8], RunLabels.For([first, Run(9)])[first.Key].KeyPrefix);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AVisibleDifferenceNeedsNoKey(bool id, bool links)
    {
        var other = Run(2, id: id ? "run-2" : "run-1", links: links ? RunListExamples.OtherLinks : RunListExamples.Links);
        Assert.All(RunLabels.For([Run(1), other]).Values, label => Assert.Null(label.KeyPrefix));
    }

    // Run review 21b, with real files: demo saves one report under two mappings, with one ID and one time.
    [Fact]
    public async Task TheTwoDemoMappingsHaveDifferentTitles()
    {
        CommitNothing();
        var criteria = Copy("specs/reservations/criteria.json");
        var report = Write(Report, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures/trx/correct.trx")));
        foreach (var (name, links) in new[] { ("evidence", "specs/reservations/links.json"), ("evidence-missing-link", "fixtures/demo/links-missing-ac01.json") })
            Write($"{Folder}/{name}.json", Make(criteria, Copy(links), report, variant: "production").ToJson());

        var runs = (await new RunReader(new Repository(root)).LoadAsync()).Runs.Select(run => run.Summary).ToArray();

        Assert.Equal(runs[0].RunId, runs[1].RunId);
        Assert.Equal(["production · 00:00:00 · links", "production · 00:00:00 · links-missing-ac01"], Titles(runs).Order());
    }
}
