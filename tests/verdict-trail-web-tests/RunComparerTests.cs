using System.Security.Cryptography;
using VerdictTrail.Core;
using VerdictTrail.Web.Runs;
using VerdictTrail.Workspace;

namespace VerdictTrail.Web.Tests;

// Comparison 1–8 and 10, against files like the ones demo saves.
public sealed class RunComparerTests : EvidenceFolder
{
    private const string Linked = "specs/reservations/links.json";
    private const string Unlinked = "fixtures/demo/links-missing-ac01.json";
    private const string AdjacentBooking = "Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted";

    private readonly RunReader reader;
    private readonly string faulty, corrected, missingLink;

    public RunComparerTests()
    {
        CommitNothing();
        reader = new RunReader(new Repository(root));
        faulty = Save("faulty", Run("faulty", "faulty", "409", "demo-fault:inclusive-end", 2) with
        {
            RunId = "faulty", CreatedAtUtc = DateTimeOffset.UnixEpoch.AddMinutes(-1),
        });
        corrected = Save("correct", Run("correct", "correct", "201"));
        missingLink = Save("correct", Run("correct", "correct", "201", links: Unlinked), "evidence-missing-link");
    }

    private static string At(string folder) => $"artifacts/runs/{folder}";

    private Evidence Run(string folder, string trx, string observed, string variant = "none", int exitCode = 0, string links = Linked) =>
        Make(Copy("specs/reservations/criteria.json"), Copy(links),
            Write($"{At(folder)}/results.trx", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, $"fixtures/trx/{trx}.trx"))),
            Write($"{At(folder)}/observations.jsonl",
                $$"""{"testId":"{{AdjacentBooking}}","expected":"201","observed":"{{observed}}"}""" + "\n"), variant, exitCode);

    private string Save(string folder, Evidence evidence, string name = "evidence") =>
        Write($"{At(folder)}/{name}.json", evidence.ToJson()).Sha256;

    private async Task<RunComparison> CompareAsync(string before, string after) =>
        RunComparer.Compare(await reader.LoadAsync(), before, after);

    private static CriterionChange[] Changes(RunComparison comparison) => [.. comparison.Criteria.Select(item => item.Change)];

    // Comparison 1
    [Fact]
    public async Task AnyPairOfTheDemoFilesCanBeCompared()
    {
        var snapshot = await reader.LoadAsync();
        string[] keys = [faulty, corrected, missingLink];
        foreach (var before in keys)
        foreach (var after in keys)
        {
            var comparison = RunComparer.Compare(snapshot, before, after);
            Assert.Equal((before, after), (comparison.Before!.Key, comparison.After!.Key));
            Assert.Equal(5, comparison.Criteria.Count);
            Assert.Equal(before == after, comparison.Criteria.All(item => item.Change == CriterionChange.Same));
        }
    }

    // Comparison 2
    [Fact]
    public async Task TheFixChangesOnlyTheBoundaryCriterion()
    {
        var comparison = await CompareAsync(faulty, corrected);

        Assert.Equal([CriterionChange.Changed, .. Enumerable.Repeat(CriterionChange.Same, 4)], Changes(comparison));
        var (before, after) = (comparison.Criteria[0].Before!, comparison.Criteria[0].After!);
        Assert.Equal((CriterionStatus.Failed, CriterionStatus.Passed), (before.Status, after.Status));
        Assert.Equal(("201", "409"), (before.Tests[0].Expected, before.Tests[0].Observed));
        Assert.Equal(("201", "201"), (after.Tests[0].Expected, after.Tests[0].Observed));
        Assert.Equal(new InputLikeness(Likeness.Same, Likeness.Different, Likeness.Same, Likeness.Same, Likeness.Different),
            comparison.Inputs);
    }

    // Comparison 3
    [Fact]
    public async Task TheMissingLinkIsTheSameReportAndStaysBlocked()
    {
        var comparison = await CompareAsync(corrected, missingLink);

        Assert.Equal(new InputLikeness(Likeness.Same, Likeness.Same, Likeness.Same, Likeness.Different, Likeness.Same),
            comparison.Inputs);
        Assert.Equal(CriterionStatus.Unverified, comparison.Criteria[0].After!.Status);
        Assert.Empty(comparison.Criteria[0].After!.Tests);
        Assert.Equal(DecisionStatus.ReadyForReview, comparison.Before!.Current.Status);
        Assert.Equal(DecisionStatus.Blocked, comparison.After!.Current.Status);
    }

    // Comparison 4
    [Fact]
    public async Task ComparingAndSwappingLeaveEveryFileAsItWas()
    {
        var before = Hashes();
        Assert.NotNull((await CompareAsync(faulty, corrected)).Inputs);
        Assert.NotNull((await CompareAsync(corrected, faulty)).Inputs);
        Assert.NotNull(RunComparer.Choices(await reader.LoadAsync(), corrected, new()));
        Assert.Equal(before, Hashes());

        string[] Hashes() => [.. Directory.GetFiles(Path.Combine(root, "artifacts"), "*", SearchOption.AllDirectories)
            .Order().Select(file => file + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))))];
    }

    // Comparison 5
    [Fact]
    public async Task AKeyThatWasNotFoundNamesItsSideAndNeverAPath()
    {
        var path = "../../" + At("correct") + "/evidence.json";
        var comparison = await CompareAsync(path, corrected);

        Assert.Null(comparison.Before);
        Assert.Equal(corrected, comparison.After!.Key);
        Assert.Null(comparison.Inputs);
        Assert.Empty(comparison.Criteria);
        Assert.Null((await CompareAsync(corrected, "unknown")).After);
        Assert.Null(RunComparer.Choices(await reader.LoadAsync(), path, new()));
    }

    // Comparison 6
    [Fact]
    public async Task OnlyTheFailureMessageDiffers()
    {
        var original = Evidence.Parse(new Repository(root).Read(At("faulty") + "/evidence.json").Text);
        var criterion = original.Criteria[0];
        var reworded = Save("reworded", original with
        {
            Criteria = [criterion with { Tests = [criterion.Tests[0] with { Message = "Failed after 12 ms" }] }, .. original.Criteria.Skip(1)],
        });

        var comparison = await CompareAsync(faulty, reworded);

        Assert.NotEqual(comparison.Criteria[0].Before!.Tests[0].Message, comparison.Criteria[0].After!.Tests[0].Message);
        Assert.All(Changes(comparison), change => Assert.Equal(CriterionChange.Same, change));
    }

    // Comparison 6, the other values
    [Fact]
    public async Task EachOtherValueIsAChangeButTheOrderIsNot()
    {
        var original = Evidence.Parse(new Repository(root).Read(At("correct") + "/evidence.json").Text);
        var rules = original.Criteria.ToArray();
        LinkedTest test = rules[0].Tests[0];
        rules[0] = rules[0] with { Tests = [test with { Observed = "200" }] };
        rules[1] = rules[1] with { Tests = [rules[1].Tests[0] with { TestId = "Renamed" }] };
        rules[2] = rules[2] with { UnlistedCases = ["New case"] };
        rules[3] = rules[3] with { Tests = [.. rules[3].Tests.Reverse()] };
        var edited = Save("edited", original with { Criteria = rules });

        var comparison = await CompareAsync(corrected, edited);

        Assert.True(comparison.Criteria[3].After!.Tests.Count > 1);
        Assert.Equal([CriterionChange.Changed, CriterionChange.Changed, CriterionChange.Changed, CriterionChange.Same, CriterionChange.Same],
            Changes(comparison));
    }

    // Comparison 7
    [Fact]
    public async Task AChangedReportIsUnknownEvenAgainstItsOwnMapping()
    {
        Write(At("correct") + "/results.trx", "changed");

        var comparison = await CompareAsync(corrected, missingLink);

        Assert.Equal(Likeness.Unknown, comparison.Inputs!.Report);
        Assert.Contains(Reasons.TamperedOrCorrupt, comparison.Before!.Current.Reasons);
        var choices = RunComparer.Choices(await reader.LoadAsync(), corrected, new())!;
        Assert.All(choices.Others, choice => Assert.False(choice.SameReport));
    }

    [Fact]
    public async Task AnImportedSideHasNoCodeOrVariantToCompare()
    {
        var original = Evidence.Parse(new Repository(root).Read(At("correct") + "/evidence.json").Text);
        var imported = Save("imported", original with { Source = EvidenceSource.Imported, Subject = null, Execution = null });

        foreach (var comparison in new[] { await CompareAsync(corrected, imported), await CompareAsync(imported, imported) })
        {
            Assert.Equal((Likeness.Unknown, Likeness.Unknown), (comparison.Inputs!.Code, comparison.Inputs.Variant));
            Assert.Equal(Likeness.Same, comparison.Inputs.Report);
        }
    }

    [Fact]
    public async Task CriteriaFollowTheAfterSideAndThenTheOnesOnlyBefore()
    {
        var original = Evidence.Parse(new Repository(root).Read(At("correct") + "/evidence.json").Text);
        var rules = original.Criteria;
        var other = Save("other", original with
        {
            Inputs = original.Inputs with { CriteriaSha256 = new string('0', 64) },
            // A repeated ID can only come from edited evidence. It must not stop the comparison.
            Criteria = [rules[4], rules[1], rules[1] with { CriterionId = "AC-06" }, rules[1]],
        });

        var comparison = await CompareAsync(corrected, other);

        Assert.Equal(["AC-05", "AC-02", "AC-06", "AC-02", "AC-01", "AC-03", "AC-04"], comparison.Criteria.Select(item => item.Id));
        Assert.Equal([CriterionChange.Same, CriterionChange.Same, CriterionChange.OnlyAfter, CriterionChange.Same,
            CriterionChange.OnlyBefore, CriterionChange.OnlyBefore, CriterionChange.OnlyBefore], Changes(comparison));
        Assert.Equal(Likeness.Different, comparison.Inputs!.Criteria);
    }

    // Routes. The older run goes before. With the same time, the run the reader came from does.
    [Fact]
    public async Task ChoicesPutTheSameReportFirstAndTheOlderRunBefore()
    {
        var newer = Save("newer", Run("newer", "faulty", "409", "demo-fault:inclusive-end", 2) with
        {
            RunId = "newer", CreatedAtUtc = DateTimeOffset.UnixEpoch.AddMinutes(1),
        });
        var snapshot = await reader.LoadAsync();

        var choices = RunComparer.Choices(snapshot, corrected, new())!;

        Assert.Equal(corrected, choices.From.Key);
        Assert.Equal([(missingLink, true, $"/compare/{corrected}/{missingLink}"), (newer, false, $"/compare/{corrected}/{newer}"),
            (faulty, false, $"/compare/{faulty}/{corrected}")],
            choices.Others.Select(choice => (choice.Run.Key, choice.SameReport, choice.Href)));
        Assert.Equal($"/compare/{missingLink}/{corrected}", RunComparer.Choices(snapshot, missingLink, new())!.Others[0].Href);
    }

    // Comparison 10
    [Fact]
    public async Task HidesPersonalPathsInBothSides()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var original = Evidence.Parse(new Repository(root).Read(At("faulty") + "/evidence.json").Text);
        var test = new LinkedTest($"Reads({home}/a)", TestOutcome.Failed, $"at {root}/b", $"{root}/c", $"{home}/d");
        var personal = Save("personal", original with
        {
            Criteria = [original.Criteria[0] with { Tests = [test], UnlistedCases = [$"Case({root}/e)"] }],
        });

        var shown = string.Join("|", (await CompareAsync(corrected, personal)).Criteria.SelectMany(item =>
            new[] { item.Before, item.After }).OfType<CriterionView>().SelectMany(view =>
            view.Tests.Select(value => value.ToString()).Concat(view.UnlistedCases)));

        Assert.Contains("Reads(~/a)", shown);
        Assert.DoesNotContain(home, shown);
        Assert.DoesNotContain(root, shown);
    }
}
