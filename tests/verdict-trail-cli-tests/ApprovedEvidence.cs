using VerdictTrail.Core;
using VerdictTrail.Workspace;

namespace VerdictTrail.Cli.Tests;

/// <summary>Turns evidence without an approval into one that says that the approved checks gave the same result.</summary>
internal static class ApprovedEvidence
{
    /// <param name="checkout">Where the files of the evidence are. Those of the approved run are added to it.</param>
    public static Evidence Of(Repository checkout, Evidence evidence)
    {
        var folder = $"artifacts/runs/{evidence.RunId}/approved";
        Directory.CreateDirectory(Path.Combine(checkout.Root, folder));
        var inputs = evidence.Inputs;
        return EvidenceComposer.WithApproved(
            evidence,
            new ApprovedComparison(new string('a', 40), new string('b', 64), ["src/"], []),
            SpecificationFiles.Read(checkout, Copy(inputs.CriteriaPath, "criteria.json"), Copy(inputs.LinksPath, "links.json")),
            new TestReport(
                checkout.Read(Copy(inputs.TrxPath!, "results.trx")),
                inputs.ObservationsPath is { } path ? checkout.Read(Copy(path, "observations.jsonl")) : null,
                inputs.TestExitCode));

        string Copy(string source, string name)
        {
            TestFiles.Copy(Path.Combine(checkout.Root, source), Path.Combine(checkout.Root, folder, name));
            return $"{folder}/{name}";
        }
    }
}
