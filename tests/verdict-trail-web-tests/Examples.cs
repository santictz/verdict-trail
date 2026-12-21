using VerdictTrail.Core;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

internal static class Examples
{
    private static readonly (string Id, CriterionText Text, string[] Tests)[] Rules = [
        ("AC-01", new("Adjacent booking is accepted", "equipment A is reserved from 10:00 to 11:00 UTC", "a reservation for equipment A from 11:00 to 12:00 UTC is requested", "the API responds 201 and exactly that reservation is stored"), ["Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted"]),
        ("AC-02", new("Overlapping booking is rejected", "equipment A is reserved from 10:00 to 11:00 UTC", "a reservation for equipment A from 10:30 to 11:30 UTC is requested", "the API responds 409 and the stored reservations remain unchanged"), ["Reservations.Api.Tests.ReservationAcceptanceTests.OverlapIsRejected"]),
        ("AC-03", new("Other equipment is independent", "equipment A is reserved from 10:00 to 11:00 UTC", "a reservation for equipment B from 10:30 to 11:30 UTC is requested", "the API responds 201, exactly that reservation is added and the one for equipment A is unchanged"), ["Reservations.Api.Tests.ReservationAcceptanceTests.OtherEquipmentIsIndependent"]),
        ("AC-04", new("Invalid interval is rejected", "equipment A is reserved from 10:00 to 11:00 UTC", "a reservation that ends at or before its start is requested", "the API responds 400 and the stored reservations remain unchanged"), ["Reservations.Api.Tests.ReservationAcceptanceTests.InvalidIntervalIsRejected [end equals start]", "Reservations.Api.Tests.ReservationAcceptanceTests.InvalidIntervalIsRejected [end before start]"]),
        ("AC-05", new("Concurrent booking is atomic", "equipment A is free from 13:00 to 14:00 UTC", "two requests for that slot arrive at the same time", "one gets 201, the other gets 409 and exactly one reservation is added"), ["Reservations.Api.Tests.ReservationAcceptanceTests.ConcurrentBookingIsAtomic"]),
    ];
    private static readonly Decision Ready = new(DecisionStatus.ReadyForReview, []);
    private static Decision Blocked(string code) => new(DecisionStatus.Blocked, [code]);
    public static readonly RunDetail[] Details = [
        Make('e', "Stale evidence", 24, Blocked("evidence-stale")),
        Make('d', "Imported report", 21, Blocked("evidence-not-bound-to-code")),
        Make('c', "run-0918", 18, Blocked("criterion-unverified:AC-01")),
        Make('b', "run-0918", 18, Ready),
        Make('a', "run-0910", 10, Blocked("criterion-failed:AC-01")),
    ];
    public static readonly RunList List = new(Details.Select(x => x.Summary).ToArray(), []);
    // One tree and one report for all, except the imported run and the one with the defect.
    public static readonly RunSnapshot Snapshot = new(Details, [], Details.ToDictionary(x => x.Summary.Key, x =>
        new RunInputs(x.Summary.Source == EvidenceSource.Imported ? null : "tree", "criteria", x.Summary.LinksPath,
            x.Summary.Variant == "Faulty" ? "faulty report" : "report")));
    public static RunDetail Make(char id, string name, int minute, Decision verdict)
    {
        var run = new RunSummary(new string(id,64), name, new(2026,12,19,9,minute,0,TimeSpan.Zero),
            id=='d' ? EvidenceSource.Imported : EvidenceSource.Generated, id=='d' ? null : "a71e06b",
            false, id=='d' ? null : id=='a' ? "Faulty" : "Corrected", "1.1",
            id=='c' ? "specs/reservations/links-missing.json" : "specs/reservations/links.json",
            6, id is 'a' or 'c' ? 4 : 5, 5, id=='e' ? Ready : verdict, verdict);
        return new(run, $"artifacts/runs/09{minute}/results.trx", Rules.Select((rule,i) =>
            new CriterionView(rule.Id, rule.Text, i==0 && id=='a' ? CriterionStatus.Failed :
                i==0 && id=='c' ? CriterionStatus.Unverified : CriterionStatus.Passed,
                i==0 && id=='c' ? [] : i==0 && id=='a' ?
                    [new LinkedTest(rule.Tests[0], TestOutcome.Failed, "Expected 201, observed 409", "201", "409")] :
                    rule.Tests.Select(test => new LinkedTest(test, TestOutcome.Passed, null, i==0 ? "201" : null, i==0 ? "201" : null)).ToArray(), [])
            ).ToArray());
    }
}
