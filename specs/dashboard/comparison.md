# Run comparison · Technical contract

**Status.** Accepted, 2026-12-20. Second dashboard slice, still read only.
Covers [walkthrough steps 3 and 4](../../ROADMAP.md#m3-blazor-review). Extends the
[run review contract](run-review.md): its rules on snapshots, paths, isolation and focus apply here.
The shared [navigation contract](run-review.md#navigation-contract) moves Refresh and the Compare link, and gives runs
their titles.

## Routes

| Route | Screen |
| --- | --- |
| `/runs/{key}/compare` | Choose the other run |
| `/compare/{before}/{after}` | Both runs side by side |

`key`, `before` and `after` are evidence file hashes, looked up among the files found. A run ID never
identifies a side: the corrected run and the one without the AC-01 link share it.

The list of runs links to the older run as `before`. When both have the same creation time, as those two do,
the run the reader came from is `before`. A typed URL keeps its own order. **Swap** links to the
opposite one.

## What is compared

Both sides come from one load, so they share a tree snapshot. Values are the recorded ones. Each side also
shows its current decision.

| Value | `Same` or `Different` when | `Unknown` when |
| --- | --- | --- |
| Code | The recorded tree hashes match or not | A side is imported |
| Variant | The recorded variants match or not | A side is imported |
| Criteria, mapping | The recorded hashes match or not | Never |
| Test report | The recorded TRX hashes match or not | A side has no report, or its file no longer matches its hash |

A criterion is `Changed` when its status, linked tests, outcomes, expected or observed values or unlisted
cases differ. The failure message does not count: it can carry timings. Neither does the order of the tests or
cases. When the criteria differ, the
screen says that the same ID may stand for different rules. When the tree hashes differ, it says that the code
changed or the runs are from versions with another hash
([ADR-019](../../docs/decisions.md#adr-019--tell-a-link-from-a-file-in-the-hash)), because the hashes cannot tell which.

A side with `evidence-tampered-or-corrupt` stays visible, with a warning that its recorded values cannot be
trusted. The comparison adds no verdict of its own.

## Read model

`VerdictTrail.Web.Runs`. The list and detail types do not change.

```csharp
public enum Likeness { Same, Different, Unknown }

public enum CriterionChange { Same, Changed, OnlyBefore, OnlyAfter }

public sealed record InputLikeness(
    Likeness Code, Likeness Variant, Likeness Criteria, Likeness Mapping, Likeness Report);

public sealed record CriterionComparison(
    string Id, CriterionView? Before, CriterionView? After, CriterionChange Change);

/// <summary>A null side was not found. Inputs is null and Criteria is empty in that case.</summary>
public sealed record RunComparison(
    RunSummary? Before, RunSummary? After, InputLikeness? Inputs, IReadOnlyList<CriterionComparison> Criteria);

/// <summary>SameReport: same verified test report, another mapping.</summary>
public sealed record ComparisonChoice(RunSummary Run, bool SameReport, string Href);

/// <summary>Page starts at 1. Kept for one visit and never put in the URL.</summary>
public sealed record ChoiceQuery(string Search = "", int Page = 1);

/// <summary>Others is one page. All counts every other run. Matches counts what the search leaves.</summary>
public sealed record ComparisonChoices(
    RunSummary From, IReadOnlyList<ComparisonChoice> Others, int All, int Matches, int Page, int PageCount);
```

Criteria follow the order of `after`, then those that exist only in `before`.

## Choosing the other run

Choices with the same report come first, then newest first, across all pages.

With 12 other runs or fewer, all of them are listed and nothing else is shown. With more, the screen works like the
[list of runs](run-review.md#list): one search with the same rules, 12 runs per page and the total in a polite live
region. It has no verdict or reason filter.

- The search and the page last for the visit, so Back from a comparison finds them. They belong to the selected run:
  choosing for another one starts over, also if that one is not found or cannot be checked. Typing goes to the first page.
- A page that no longer exists after Refresh shows the last one and stays there, also if there are more runs later.
  While loading or failed, the search is hidden and kept.
- If a check leaves 12 other runs or fewer, the search is dropped, because its field is gone.
- Previous and Next focus the first choice of the new page. **Clear search** focuses the search.

## Components

| Component | Parameters | Event |
| --- | --- | --- |
| `CompareChoiceView` | `ViewState<ComparisonChoices?> State`, `IReadOnlyDictionary<string, RunLabel> Labels`, `ChoiceQuery Query` | `EventCallback<ChoiceQuery> OnQuery` with the whole new query |
| `CompareView` | `ViewState<RunComparison> State`, `IReadOnlyDictionary<string, RunLabel> Labels` | None |

Both are presentational. A run has the [title](run-review.md#labels) it has in the list, worked out from the same
snapshot, with its date, origin, run ID and mapping path below. The title already carries the variant. The pages
connect Refresh, in the shared header. `RunDetailView` gains one plain link, **Compare**, to `/runs/{key}/compare`.
It is the third stop after the run title, after Human decision and View criteria.

## States to cover

| State | Synthetic example | Must show |
| --- | --- | --- |
| Loading, failed | As in run review | The same sentences and the same single Refresh or Retry |
| Nothing to compare | One run | That another run is needed, and the [`verify` command](run-review.md#states-to-cover) |
| 12 other runs | Twelve and the selected one | All twelve, without search, total or pages |
| Many other runs | 69 runs | 12 choices, the search, "1–12 of 68 runs" and the pages |
| No match | A search that no run has | "No matching runs" and Clear search, with the search still there |
| Unknown key | Before, after, both, or the choice screen | Which side is missing, and a link to all runs |
| Same file twice | `before` equals `after` | That both sides are the same evidence |
| Fixed defect | Boundary defect, corrected run | AC-01 Failed to Passed, observed 409 to 201, expected 201. The other four as unchanged |
| Missing link | Corrected run, run without the link | Same report, different mapping. AC-01 Passed to Unverified, no linked test. Blocked |
| No differences | Two corrected runs | That no criterion changed, with all five visible |
| Criterion on one side | A criteria file with one more rule | Which side has it. Never "Failed" |
| Imported side | `evaluate` output | Code and variant unknown, and its blocking reason |
| Stale side | A file edited after the run | Recorded values, and the current decision with `evidence-stale` |
| Damaged side | A report changed after the run | The warning, and the report as unknown |

Change is text plus an icon, never color alone.

## The missing link, without touching evidence

`demo` already saves both files from one passing report: `evidence.json` and `evidence-missing-link.json`.
"Removing" the link means opening the second one. "Restoring" it means opening the first one, or using Swap.
The dashboard has no simulate button and writes nothing: composing evidence stays in the CLI. If the
files are missing or stale, running `demo` creates a new pair in a new folder and leaves the old ones alone.

## Keyboard

Keep one focusable h1 before the actions across all states. The shared header focuses it on each new URL.
The router does so only when the page type changes, which leaves out Swap.
Refresh and Retry share one button and keep focus through loading and recovery.

1. In a run, Tab reaches **Compare**. Enter opens the choices with focus on their heading.
2. Each choice is one link and one stop. Enter opens the comparison with focus on its heading. With more than 12
   other runs, the search comes before the choices, and Previous and Next after them.
3. Refresh is in the shared header, before the heading. After it, Tab goes through All runs, Swap, both run
   titles and then the criteria, in reading order.
4. Each criterion links to the same criterion in each run, where it exists. The link names the side, such
   as "View AC-01 before".
5. Back returns to the comparison with focus on a heading or control, never on the page body.

## Acceptance checks

Tests cite these as `Comparison N`.

1. The three `demo` files can be compared in any pair, including the two that share a run ID.
2. Boundary defect to corrected run: only AC-01 is `Changed`, from 409 to 201. All five are visible. Code is
   the same and the variant is different.
3. Corrected run to missing link: same report, different mapping. AC-01 is `Unverified` and the current
   decision stays `Blocked`.
4. Comparing, swapping and going back leave the hash of every file in `artifacts/runs` as it was.
5. A key that is not in the discovered set reads no file and shows which side is missing.
6. Changing only a failure message leaves the criterion as `Same`.
7. A changed report file gives `Unknown`, never `Same`, for the report.
8. One comparison reads the tree once.
9. bUnit covers every row in the states table and the link targets.
10. No value shows the repository root or the home folder.
11. The keyboard steps above work in a browser at 360 and 1440 px.
12. With 69 runs, the choice screen shows 12 at a time and every other run is on exactly one page. The runs with the same
    report are first, also when a search leaves other runs out.
13. The search finds what the search of the list finds. It survives a comparison and Back, Refresh and a failed check, and
    another selected run starts without it.
14. With 12 other runs or fewer there is no search, total or page control.
15. After Previous, Next and Clear search, focus is where [Choosing the other run](#choosing-the-other-run) says.
16. `Code: Different` comes with a notice of its two possible causes. `Same` and `Unknown` come without it.
