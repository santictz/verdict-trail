using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli;

/// <summary>Shows the three verdicts on the sample API and checks them against their contract.</summary>
internal static class DemoCommand
{
    private const string Criteria = "specs/reservations/criteria.json";
    private const string Links = "specs/reservations/links.json";
    private const string LinksWithoutAdjacentBooking = "fixtures/demo/links-missing-ac01.json";

    private const string Suite = "samples/Reservations.Api.Tests/Reservations.Api.Tests.csproj";
    private const string Address = "https://github.com/santictz/verdict-trail";

    public static async Task<int> RunAsync(string[] args, Repository repository, TextWriter output, AttemptTools tools)
    {
        _ = new Options(args);
        RequireSample(repository);
        var files = SpecificationFiles.Read(repository, Criteria, Links);
        var incompleteFiles = SpecificationFiles.Read(repository, Criteria, LinksWithoutAdjacentBooking);

        await RunsFolder.RequireReadyAsync(repository);
        await output.WriteLineAsync("Running the sample suite twice: with the defect and without it...");
        var faulty = await Verifier.RunAsync(repository, files, tools.Dotnet, demoFault: "inclusive-end");
        var correct = await Verifier.RunAsync(repository, files, tools.Dotnet);

        // Same run and same report as the correct scenario: only the links change.
        var missingLink = EvidenceComposer.Compose(
            correct.Evidence.RunId,
            correct.Evidence.CreatedAtUtc,
            correct.Evidence.Subject,
            correct.Evidence.Execution,
            incompleteFiles,
            correct.Report);
        await File.WriteAllTextAsync(correct.Directory.File("evidence-missing-link.json"), missingLink.ToJson());

        (DemoScenario Scenario, Evidence Evidence)[] results =
        [
            (DemoScenario.Faulty, faulty.Evidence),
            (DemoScenario.Fixed, correct.Evidence),
            (DemoScenario.MissingLink, missingLink),
        ];

        var matches = 0;
        foreach (var (index, (scenario, evidence)) in results.Index())
        {
            var match = scenario.Matches(evidence);
            matches += match ? 1 : 0;

            await output.WriteLineAsync($"\nScenario {index + 1}: {scenario.Title}");
            SummaryPrinter.Print(evidence, files.Specification, output);
            await output.WriteLineAsync($"  Contract:  {(match ? "MATCH" : "MISMATCH")}");
        }

        await output.WriteLineAsync($"\n{matches}/{results.Length} scenarios match their contract.");
        await output.WriteLineAsync(
            $"Evidence: {repository.ToRelative(faulty.Directory.FullPath)} and {repository.ToRelative(correct.Directory.FullPath)}");
        return matches == results.Length ? 0 : 1;
    }

    private static void RequireSample(Repository repository)
    {
        if (!((string[])[Criteria, Links, LinksWithoutAdjacentBooking, Suite]).All(path => File.Exists(repository.Resolve(path))))
        {
            throw new InvalidInputException($"The demo needs the sample of the VerdictTrail repository. Clone {Address} and run it there.");
        }
    }
}
