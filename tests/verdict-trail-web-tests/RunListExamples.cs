using System.Globalization;
using VerdictTrail.Core;
using VerdictTrail.Web.Runs;

namespace VerdictTrail.Web.Tests;

/// <summary>The synthetic cases in run-review.md: 69 runs, 66 blocked, 3 ready and 17 run IDs that appear twice.</summary>
internal static class RunListExamples
{
    public const string Failed = "criterion-failed:AC-01";
    public const string Unverified = "criterion-unverified:AC-01";
    public const string Exit = "test-process-exit-code:1";
    public const string Links = "specs/reservations/links.json";
    public const string OtherLinks = "specs/reservations/links-missing-ac01.json";

    public static readonly Decision Ready = new(DecisionStatus.ReadyForReview, []);

    public static readonly DateTimeOffset Newest = new(2026, 12, 21, 14, 32, 7, TimeSpan.Zero);

    public static readonly IReadOnlyList<UnreadableRun> Unreadable = [.. Enumerable.Range(1, 13)
        .Select(i => new UnreadableRun($"artifacts/runs/old-{i:00}/evidence.json", "Unsupported schemaVersion 1."))];

    public static readonly IReadOnlyList<RunSummary> Runs = Build();

    /// <summary>Row 41, counting from 1.</summary>
    public static RunSummary Row41 => Runs[40];

    public static string Key(int number) => number.ToString("x8", CultureInfo.InvariantCulture) + new string('0', 56);

    public static Decision Blocked(params string[] reasons) => new(DecisionStatus.Blocked, reasons);

    public static RunSummary Make(int number, Decision current, string? variant = "production", string links = Links,
        DateTimeOffset? at = null, string? id = null, EvidenceSource source = EvidenceSource.Generated, Decision? recorded = null) =>
        new(Key(number), id ?? $"run-{number:000}", at ?? Newest, source,
            source == EvidenceSource.Imported ? null : "a71e06b", false, variant, "1.1", links, 6,
            current.Reasons.Any(code => code.StartsWith("criterion-", StringComparison.Ordinal)) ? 4 : 5, 5,
            recorded ?? current, current);

    /// <summary>A snapshot with the given runs. Each one gets the five criteria of the first example.</summary>
    public static RunSnapshot Snapshot(IReadOnlyList<RunSummary> runs, IReadOnlyList<UnreadableRun>? unreadable = null) =>
        new([.. runs.Select(run => Examples.Details[4] with { Summary = run })], unreadable ?? [],
            runs.ToDictionary(run => run.Key, _ => new RunInputs("tree", "criteria", "links", "report")));

    private static IReadOnlyList<RunSummary> Build()
    {
        var runs = new List<RunSummary>();
        for (var i = 0; i < 69; i++)
        {
            // Seventeen pairs share the ID and the time and differ by mapping.
            var second = i is >= 8 and <= 56 && i % 3 == 2;
            var moment = second ? i - 1 : i;
            var (id, at) = ($"run-{100 - moment:000}", Newest.AddMinutes(-47 * moment));
            var links = second ? OtherLinks : Links;
            runs.Add(i switch
            {
                0 => Make(i, Blocked(Failed, Exit, Reasons.Stale), "demo-fault:inclusive-end", links, at, id,
                    recorded: Blocked(Failed, Exit)),
                2 or 24 or 54 => Make(i, Ready, "production", links, at, id),
                3 => Make(i, Blocked(Reasons.Stale), "production", links, at, id, recorded: Ready),
                4 => Make(i, Blocked(Reasons.NotBoundToCode), null, links, at, id, EvidenceSource.Imported),
                5 => Make(i, Blocked(Reasons.Stale, Reasons.TamperedOrCorrupt), "production", links, at, id, recorded: Ready),
                _ when second => Make(i, Blocked(Unverified, Reasons.Stale), "production", links, at, id),
                >= 7 and <= 55 when i % 3 == 1 => Make(i, Blocked(Reasons.Stale), "production", links, at, id, recorded: Ready),
                _ => Make(i, Blocked(Failed, Exit), "demo-fault:inclusive-end", links, at, id),
            });
        }

        return runs;
    }
}
