using VerdictTrail.Core;

namespace VerdictTrail.Web.Tests;

// Run review 2. Both mappings must remain selectable even with the same run ID.
public class RunContractTests
{
    [Fact]
    public void TwoMappingsOfOneReportKeepDistinctKeysAndDecisions()
    {
        var mappings = Examples.Details.Where(run => run.Summary.RunId == "run-0918").ToArray();
        Assert.Equal(2, mappings.Length);
        Assert.Equal(mappings[0].TrxPath, mappings[1].TrxPath);
        Assert.NotEqual(mappings[0].Summary.LinksPath, mappings[1].Summary.LinksPath);
        Assert.NotEqual(mappings[0].Summary.Key, mappings[1].Summary.Key);
        Assert.Contains(mappings, run => run.Summary.Current.Status == DecisionStatus.ReadyForReview);
        Assert.Contains(mappings, run => run.Summary.Current.Status == DecisionStatus.Blocked);
    }
}
