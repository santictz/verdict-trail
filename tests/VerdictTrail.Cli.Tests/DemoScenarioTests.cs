using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

public sealed class DemoScenarioTests : IDisposable
{
    private const string Links = "specs/reservations/links.json";
    private const string IncompleteLinks = "fixtures/demo/links-missing-ac01.json";

    private readonly TemporaryRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void FaultyRunMatchesOnlyItsOwnContract() =>
        AssertMatchesOnly(DemoScenario.Faulty, Compose(Links, "faulty.trx", exitCode: 2));

    [Fact]
    public void CorrectRunMatchesOnlyItsOwnContract() =>
        AssertMatchesOnly(DemoScenario.Fixed, Compose(Links, "correct.trx", exitCode: 0));

    [Fact]
    public void MissingLinkMatchesOnlyItsOwnContract() =>
        AssertMatchesOnly(DemoScenario.MissingLink, Compose(IncompleteLinks, "correct.trx", exitCode: 0));

    [Fact]
    public void AnAdditionalReasonBreaksTheContract() =>
        Assert.False(DemoScenario.MissingLink.Matches(Compose(IncompleteLinks, "correct.trx", exitCode: 2)));

    [Fact]
    public void AMissingReasonBreaksTheContract() =>
        Assert.False(DemoScenario.Faulty.Matches(Compose(Links, "faulty.trx", exitCode: 0)));

    private static void AssertMatchesOnly(DemoScenario expected, Evidence evidence)
    {
        DemoScenario[] scenarios = [DemoScenario.Faulty, DemoScenario.Fixed, DemoScenario.MissingLink];
        Assert.Same(expected, Assert.Single(scenarios, scenario => scenario.Matches(evidence)));
    }

    private Evidence Compose(string links, string trx, int exitCode)
    {
        var repository = new Repository(_repository.Root);
        return EvidenceComposer.Compose(
            "run-1",
            DateTimeOffset.UnixEpoch,
            new EvidenceSubject("commit", WorkingTreeDirty: false, "tree", "production"),
            new EvidenceExecution(DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, "sdk", "tool", "suite", null),
            SpecificationFiles.Read(repository, "specs/reservations/criteria.json", links),
            new TestReport(repository.Read($"fixtures/trx/{trx}"), Observations: null, exitCode));
    }
}
