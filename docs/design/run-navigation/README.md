# VerdictTrail · Run navigation study

Proposal for Santiago on `35e03bf` (M3 step 6). [Open the interactive study](index.html) locally.
Pick A or B, width, starting theme, run count, unreadable count and starting screen.
The controls configure the starting frame. The theme button inside the frame changes its live theme.
Fixed widths scroll horizontally in a smaller host window. Open at full height uses the browser width.
Zero runs plus a detail request shows **Run not found**. Turn off unreadable files to see the clean empty state.

## Recommendation · A

Keep the history in one place. Remove the 69-link rail, the second All runs link,
the stack of warnings and the empty “Select a criterion” prompt. Use the space for
the cause in the list and for criteria beside the human decision in the detail.

| Choice | List | Detail | Trade-off |
| --- | --- | --- | --- |
| A · Header | Filters next to search | One return link and local jumps immediately after the heading | Same path at every width. More room for mappings at 1024. Top controls scroll away. |
| B · Side rail | Persistent verdict filters and counts | Persistent return, decision, criteria and comparison links | Useful on long evidence pages. Costs 226 px and puts those links before the focused title in keyboard order. Below 981 px it becomes A. |

Neither choice repeats history. A direct switch to an arbitrary run takes a return trip.
Restore the exact row, filters and page to keep that trip short. The comparison chooser remains a separate M3 task.

## Proposed replacement text for DESIGN.md (A)

> Switchback uses a navy header with the mark, local context, Refresh or Retry and theme control.
> The run list is the only history. Place one All runs link above the run title.
> Keep navigation in the reading order at every width. Light is the default.
> Use the same hierarchy in dark mode.
>
> Center the content at up to 1180 px with 4% gutters. Above 740 px, place criteria
> and selected evidence on the left and Human decision on the right. Use a 4% gap,
> reduced to 20 px through 1100 px. At 740 px and below use 16 px gutters.
> Without a selection, follow the summary with the decision and then criteria.
> With a selection, lead with the selected evidence and keep a direct jump to the decision.
> Show current tool status and the decision destination before long metadata.
> Keep the blocking explanations visible. Never communicate status by color alone.

Replace the opening rail description and layout bullets. Use the dark-background mark on the header.
Retire rail selection rules for A. Keep the existing tokens, evidence typography and focus rules.

## Proposed additions to specs/dashboard/run-review.md

Replace the optional history rail and history cues in navigation and verification notes.
Keep routes, snapshot, load, retry, refresh and safety guarantees.

19. Count readable runs separately. Show one collapsed disclosure above the list for any unreadable files.
    Its summary always gives the count. Enter or Space reveals every safe path and problem.
    Preserve it across search and filters. Distinguish no files, only unreadable files, no matches and unknown key.
20. Start newest first in UTC with a stable key tie-breaker. Show 12 per page, range and total.
    Filter the entire snapshot before paging. All, Blocked and Ready refer to Current.
    Search ID, mapping, date, time, source or variant. Match any current reason including secondary ones.
    Changing verdict resets the reason. A reason selected from Ready returns to All.
    Reset the page on filter edits. Announce counts without moving focus. Page changes focus the first result.
21. Title each row and detail with variant and UTC time to seconds. Use Imported report when imported
    and Unknown variant for missing generated variants. Append a mapping stem for alternate mappings.
    Always show date, origin, ID and full relative mapping, including on phones. For collisions
    after these fields, display a distinguishing key prefix. Keep the full evidence key as identity.
    A row is one anchor, with a persistent Open run cue, criteria count, tool verdict, plain primary
    cause including the criterion ID when available, and +N more. Ready says nothing about human action.
22. Show every Current reason and original code in detail and Recorded when different.
    Keep variant, origin, commit, tree state, spec, tests and evidence paths. Unverified does not imply
    a missing link. Only the loaded criterion can establish that it has no linked test.
    Keep the existing tone precedence. Do not auto-select a criterion or change the URL on load.
23. Preserve the title and criterion focus behavior. Human decision and View criteria retain key and
    criterion. Focus the destination heading or section, then Tab to the reason or first criterion.
    Back from a jump restores its trigger. Back from a selection restores the prior destination.
    All runs and browser Back restore the originating list position by key. Fall back to the list heading
    if the key vanished. Preserve comparison order, Swap, criterion deep links and theme continuity.

## Proposed change to specs/dashboard/decisions.md

Replace the first paragraph under “On the run page” with the following.

> Keep one mounted DecisionPanel per evidence key beside the review on wide screens.
> On phones show it before the criteria when no criterion is selected. When a criterion is selected,
> keep the selected evidence first and provide a decision jump by the selected heading.
> Only the panel may say Human approval pending, only for ready evidence with empty history.
> Keep the current blocking codes associated with the reachable, aria-disabled Approve button.
> Leave a visible gap between Decision saved and a subsequent history alert.

Add Decisions 18 for jump focus, draft survival across criterion and fragment changes,
same-run reloads and a new key clearing the draft. Retain checks 1–17, all submission,
history and stale-approval states, independent review wording and ADR-006.

## Contract requests for Claude Code after selection

- **Reason order for presentation only.** Supply a primary reason from Current in the web model,
  with shared labels for list and detail. Proposed order is integrity mismatch, failed criterion,
  unverified criterion, ambiguous criterion, timeout, no tests, unknown exit, nonzero exit,
  imported, stale, then unknown codes verbatim. Break ties by supplied order. Integrity affects
  trust in all results. A specific failed criterion explains more than its process exit.
  Show stale alongside the original failure in detail. Preserve original arrays and codes.
  Test failure + exit + stale, corruption + stale and unknown-only. No verdict logic in Razor.
- **List state.** RunSummary suffices for all displayed facts. Agree on presentation helpers for
  mapping collisions and title fallback, session-only filter/page state, return key, focus restoration,
  fragment handling and callbacks. Never put paths in routes. Keep one snapshot per check.
  No human-history query for A or B. A future “Awaiting decision” filter would require a separate
  keyed history summary with unavailable distinct from empty and an agreed rule for applicability.
- **Panel and workspace.** Preserve the Decisions slot across reloads and failures. Agree on a stable
  decision anchor, focus after Blazor rendering and draft lifetime before moving markup.
  Remove the workspace history input for A if unused elsewhere. For B supply filter counts and events.
  No changes to Core, writes, schema or approval policy.
- **Sequence.** Santiago chooses. Claude Code updates specs, contracts and synthetic examples first.
  Coordinate Razor ownership from that commit. Implement and verify in a separate PR before M4.

## Prototype verification

Playwright with desktop Chrome. Both layouts × 360×800, 1024×900 and 1440×900 × light
and dark × 0, 3 and 69 runs × list and detail (not found for zero). All 72 initial views
fit the viewport width with 13 unreadable files. The 69-run fixture has 66 blocked,
three ready and 17 repeated IDs beyond the first occurrence. These are synthetic examples.

Rounded document offsets in CSS pixels for 69 runs, light theme, closed warning,
first run with three blockers, no selected criterion. These measure the study only.

| Width | First row A / B | Human decision heading A / B |
| --- | --- | --- |
| 360 | 339 / 339 | 559 / 559 |
| 1024 | 339 / 339 | 486 / 427 |
| 1440 | 347 / 347 | 494 / 435 |

Light theme in both layouts at all widths: keyboard segments with scripted starting focus
covered disclosure, adjacent rows, jumps and Back, criterion, blocked approval, simulated
rejection and approval, Ready filter, comparison, Swap and return to row 41 on page four.
Also walked A at 1440 from page start through AC-01 to simulated rejection using keyboard
input alone. Checked the gallery loading B at 360 in dark mode with a stale approval.

The study uses hash navigation, fixture indices, abbreviated criterion and comparison views,
in-memory decisions and a simulated Refresh. It does not reproduce asynchronous saves,
database errors, live rechecks or full history semantics. No production tests, Blazor walkthrough,
screen reader, physical device, Safari, formal contrast audit or timed user study.
No claim about current production offsets or time saved.
