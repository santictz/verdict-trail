# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md) · [History](m3-history.md)

## Current state

As of 2026-12-22, main at `05e6192`. The six steps of M3, [navigation A](#run-navigation-a) (PRs #36 to #40) and the
[notice for an earlier decision](#earlier-decision-not-saved) (PR #41) are merged. Codex reviewed navigation A twice and
its findings are [fixed](#review-by-codex). The last fix waits for a check.
M3 stays open. At `05e6192`, `bash scripts/check.sh` passed 484 tests with no skips and 3 of 3 demo scenarios.

| Step | Pull requests |
| --- | --- |
| Contracts, comparison and its integration | #26, #27, #28 |
| Origin check and decision store | #29 |
| Decision panel | #31 |
| Decisions recorded from the run page | #32 |
| Visual review of step 6: feedback spacing and favicon | #33 |
| Focus race in a decision test | #34 |

Santiago accepted the integrated page on 2026-12-21. Codex then checked it at 360, 1024 and 1440 px in both themes,
in Chromium and WebKit.

## Next

| Owner | Work |
| --- | --- |
| Astra | Review of `005b22a..f611803`: the fix for the [second review](#review-by-codex) and PR #41. No review of either is recorded in GitHub |
| Santiago | Keyboard walkthrough of M3. Then decide whether M3 is complete. The [roadmap](../ROADMAP.md) still says "In progress" |
| Claude Code | Fixes that the review asks for. After M3 closes, the [M4 verification plan](m4-verification.md) |

## Run navigation A

Santiago selected **A · Header** and approved the six decisions below on 2026-12-21. The behavior is in
[Run review](../specs/dashboard/run-review.md#navigation-contract), [Human decisions](../specs/dashboard/decisions.md#on-the-run-page)
and [Comparison](../specs/dashboard/comparison.md#keyboard). [DESIGN.md](../DESIGN.md) has the visual rules. The
[study](design/run-navigation/README.md) keeps the alternatives and the prototype.

### Ownership exception

On 2026-12-21 Santiago gave the go-ahead and, **for navigation A only**, assigned all of its development to
Claude Code, including the visual work that [AGENTS.md](../AGENTS.md) then gave to Codex. Codex reviews the finished pull
requests independently. On 2026-12-22 Santiago gave all implementation to Claude Code, so this is now the rule.

| Pull request | Branch | Contents |
| --- | --- | --- |
| 1 | `claude/m3-nav-a-contracts` | Types, synthetic examples, labels, causes, filters and pages. No screen changes |
| 2 | `claude/m3-nav-a-screens` | Shared header, run list, run detail and comparison screens |
| 3 | `claude/m3-nav-a-behavior` | Focus, history, late results, regression checks and the review handoff |
| 4 | `claude/m3-nav-a-followups` | Four improvements that Santiago asked for after seeing the captures |

### Decisions approved by Santiago for navigation A

All six approved as recommended on 2026-12-21. Later that day, after using it, Santiago changed Nav 5 and Nav 6. The specs mark each affected rule with its number.

| | Question | Approved | Not chosen |
| --- | --- | --- | --- |
| Nav 1 | What names a run? Real evidence says `production` and `demo-fault:inclusive-end`. The study shows "Corrected" and "Faulty", which no file contains | The recorded variant, verbatim | Friendly names. They need a rule for each variant and tie the viewer to the demo |
| Nav 2 | Which cause goes first? | The study's order, with timeout and no tests before unverified criteria, because they cause them | The study's order as it is |
| Nav 3 | Where is Refresh? | In the shared header on all four screens, as in prototype A. It also moves in the comparison | In each screen, as today. The header then differs from A |
| Nav 4 | List defaults | 12 per page. Filters last for the visit and are not in the URL. Verdict counts ignore the other filters | Filters in the URL survive a reload, but a search can contain a path |
| Nav 5 | What happens to an unsent reason when leaving the run, also to compare? | Changed: it is kept for the visit, by evidence key. The browser asks before the tab closes | First approved: it is lost without a warning |
| Nav 6 | Do the comparison screens use the new titles? | Changed: yes, with the run ID below | First approved: they keep run IDs |

### Review handoff

Merge in this order. Each branch starts at the end of the one before, and each one passes `bash scripts/check.sh`.

| | Branch | Base | Head | What changes |
| --- | --- | --- | --- | --- |
| 1 | `claude/m3-nav-a-contracts` | `7d031f1` (main) | `bd23bf4` | Pure functions for labels, causes, filters and pages, with the 69-run example. No screen changes |
| 2 | `claude/m3-nav-a-screens` | `bd23bf4` | `7f14856` | Shared header, list, detail, panel and comparison screens, all styles, no rail. Its specs and DESIGN.md are updated in 3 |
| 3 | `claude/m3-nav-a-behavior` | `7f14856` | Last code commit `06ac04d`, then documentation | Return to the row, sections, history, late results, browser scripts, specs and this handoff |
| 4 | `claude/m3-nav-a-followups` | `25c862d` | `66d4ea1` when reviewed. Last code commit `b941fb0`, then documentation | Human decisions in the list, unsent reasons kept, titles in the comparison and a count instead of repeated codes. Then the fixes for the review of all four |

| Check | Tests |
| --- | --- |
| Run review 19 | `RunListViewTests`, `RunBrowserTests.RefreshAndRetryKeepTheFilters`. Enter and Space in the browser scripts |
| Run review 20 | `RunListingTests`, `RunListViewTests`, `RunBrowserTests` |
| Run review 21 | `RunLabelsTests` (21b with real `demo` files), `RunListViewTests`, `RunBrowserTests.TheListAndTheDetailGiveARunTheSameTitle` |
| Run review 22 | `RunCausesTests`, `RunListingTests`, `RunViewTests` |
| Run review 23 | `RunBrowserTests`, `RunListViewTests`, `RunViewTests`, `LoadFailureTests`, `ComparePageTests`, and `scripts/verdict-trail-navigation.js` for the history |
| Decisions 18 | `DecisionPageTests` with real files and a real database. 18a in `scripts/verdict-trail-navigation.js` |
| Comparison | `ComparePageTests`, `CompareViewTests`, `RunComparerTests` |

**Try it.** Use a disposable clone of the last branch, so that decisions and edits stay out of your checkout:

```bash
dotnet run --project src/verdict-trail-cli -- demo
dotnet run --project src/verdict-trail-cli -- evaluate --criteria specs/reservations/criteria.json --links specs/reservations/links.json --trx fixtures/trx/correct.trx
dotnet run --project src/verdict-trail-web
```

For 69 runs and 13 unreadable files, run `python3 scripts/navigation-cases.py <clone>` from another checkout after the
first two commands. The headers of `scripts/verdict-trail-visual.js` and `scripts/verdict-trail-navigation.js` say how
to run the browser checks. Captures of the implementation are in [design](design/run-navigation/implementation).

**Checked on 2026-12-21, on macOS**

- `bash scripts/check.sh` in a clean clone of each branch. At `06ac04d`, 460 tests passed and 3 of 3 demo scenarios
  matched. At `c569792`, 466 tests passed and 3 of 3 matched. `bash scripts/check-dashboard.sh` passed.
- At `c569792`, both browser scripts again in both browsers at the three widths. Also in both browsers: a reason that
  survives the list and the comparison, and the browser's question before a reload, only when there is unsent text.
- The navigation script, keyboard only, in Chromium and WebKit at 360, 1024 and 1440 px. The visual script in both at
  its three widths.
- In Chromium, both themes and three widths: no horizontal scroll, text at 4.5:1 or better, icons, field borders and
  the focus ring at 3:1 or better. The placeholder failed in the dark theme and was fixed.
- In Chromium: approve, reject, a stale approval, leaving while saving, a Git failure and Retry, a damaged history, a
  save that could not be checked, no runs, only unreadable files and two identical-looking files.
- Deliberate faults in the new code make at least one test fail. One survived because the line was redundant, so the
  line was removed.

**First review.** The `agy` command-line reviewer read the source and the tests on 2026-12-21, without running the
app. It reported 20 points. 19 led to a change in code, tests or DESIGN.md: focus when loads overlap or fail, a screen
that was left still changing the filters, Back to an unknown criterion, the border of the verdict filters, long values
and IDs, headings, and tests that were missing. The last one, the green fill of the selected criterion, changed after
Santiago saw the captures. This does not replace the review by Codex.

### Review by Codex

Reviewed at `66d4ea1`, with comments in PRs #37 to #40. All the fixes are at the end of the last branch, so that the
branches below it keep the commits that were reviewed.

| Finding | Fix | Check |
| --- | --- | --- |
| Blocking. Two submissions for one evidence file could run at once, and an approval could replace a later rejection | `HumanReview` accepts one at a time for each key, for the visit. Opening the run again shows it as still saving | `DecisionPageTests.ASecondDecisionWaitsUntilTheFirstIsSaved`, `ASaveThatFailsAfterReturningLeavesTheTextAndTheButtons`, `AnotherRunCanBeDecidedWhileTheFirstIsSaved` |
| The browser still asked about a reason after a late save | `RunWorkspace` draws again on any screen when a saved reason is dropped | `DecisionPageTests.ALateSaveStopsTheQuestionOnTheScreenThatIsOpen` |
| Forced colors hid the active filter and the selected criterion | System colors swapped in the filter, and a border for the criterion | `scripts/verdict-trail-visual.js` |
| The visual check passed without the mark at rest | It checks the mark at rest and the status on hover separately, in both themes | The script fails with either one removed |

- `bash scripts/check.sh` in a clean clone at `54c0311`: 480 tests passed, none skipped, and 3 of 3 scenarios matched.
- Both browser scripts passed in Chromium and WebKit, and `bash scripts/check-dashboard.sh` passed.
- In both browsers, with only the first `git status` of the save delayed: approve then reject and the reverse left one
  row until the first save ended. The browser's own question appeared only with unsent text. The same walk at `66d4ea1`,
  in Chromium, gave the approval after the rejection and the extra question.
- `TheUnsentReasonOutlivesTheScreenUntilItIsSaved` failed now and then under load, also at `66d4ea1`. It now waits for the
  attribute. The exact cause was not found.

**Second review**, at `005b22a`. The five fixes were confirmed. One new finding: when the save of an earlier visit found the
evidence blocked, the open run still showed it as ready, with its earlier approval in force. It now checks the run again,
as it does for a submission of its own, without the earlier message, a focus change or losing the text.

- `DecisionPageTests.AnEditFoundAfterReturningUpdatesTheRunAndTheEarlierApproval` failed before the fix. A save that the
  database refuses has its own test and reads nothing again.
- `bash scripts/check.sh` in a clean clone at `b941fb0`: 481 tests passed, none skipped, and 3 of 3 scenarios matched.
- The steps of the finding in Chromium and WebKit: the same state before and after Refresh, and no new row.
- The two browser scripts were not run again, because no style, markup or navigation changed.

### Earlier decision not saved

Santiago accepted navigation A and asked for this on 2026-12-21, after PRs #37 to #40 were merged. Branch
`claude/m3-earlier-save-notice`, on `b579c73`. He also gave its markup, normally of Codex, to Claude Code.

A decision that fails after the person left its run is now told on that run: when the save ends if the run is open again,
otherwise when it is opened. The rules are in [Human decisions](../specs/dashboard/decisions.md#on-the-run-page) and 18d.

| Surface | Change |
| --- | --- |
| `HumanReview.TakeUnsaved` | Keeps a result that added no row until one page takes it |
| `RunBrowser` | Takes it when the run opens or the save ends, and drops it on Refresh, on submit and on leaving |
| `DecisionPanel` | `Earlier` parameter and a neutral notice in a live region under the heading |

- Tests: `DecisionPageTests.ASaveThatFailsAfterReturningLeavesTheTextAndTheButtons`,
  `AnEditFoundAfterReturningUpdatesTheRunAndTheEarlierApproval`, `ASaveThatFailsOnAnotherScreenIsToldOnceWhenItsRunIsOpened`
  and `AProblemAlreadyShownIsNotToldAgain`.
- In Chromium and WebKit, with one `git status` delayed: returning before the failure, and failing while on the list. No
  focus change or horizontal scroll at 360, 1024 and 1440 px, in both themes.
- **Not checked:** a screen reader. The two browser scripts were not run again, because navigation did not change.

**Differences from the prototype, on purpose**

- Titles use the recorded variant, and causes use the order of the contract. Both are approved decisions.
- The decision panel counts the blocking reasons and the summary above lists them. Both describe the disabled Approve
  button.
- The list shows the latest human decision under the tool's verdict, so the column is called "Verdict".
- Compare is not repeated beside a selected criterion. DESIGN.md asks only for the section jumps.
- The selected criterion is neutral instead of green, and text that needs attention takes a tone. Santiago asked for
  both. [DESIGN.md](../DESIGN.md#color) has the rule.
- The observed value has the tone of its result, and icons are SVG.
- With a criterion open on a phone, the order is evidence, decision, criteria and files, as the contract says.
- A heading that takes focus shows a short bar in the gutter instead of a frame.

**Limits**

- `scrollRestoration` is manual. The focused element decides the scroll after Back, not the browser.
- The script handles steps inside one path and query before Blazor. Blazor's own history index is not updated there. It
  matters only for `NavigationLock` and location-changing handlers, which the dashboard does not use.
- One submission at a time holds inside one visit. Two tabs are two visits, and the order of the rows decides.
- A save that fails after the person left is told [on its run](#earlier-decision-not-saved). The list and the comparison
  do not mention it.
- A save that arrives while the first load of the new visit is running starts one more check.
- **Not checked:** Safari itself, Firefox, a screen reader, a real phone and forced colors on Windows. Chromium emulated them.

## Open

- **Not checked:** Safari itself, a screen reader, and a computer that stops in the middle of a write.
- **Known, not fixed:** `HostBindingTests` can find its port in use when test processes run in parallel, because
  `FreePort` releases the port before the host takes it. `TemporaryRepository.Dispose` failed once with "Directory
  not empty" and was not reproduced.
- **Not blocking:** the comparison choice screen lists every other run and gets long with 40 or more.

## Run and check

Start `dotnet run --project src/verdict-trail-web`, open http://127.0.0.1:5188/ and run
`bash scripts/check-dashboard.sh` in a second terminal. Use a disposable checkout to test edits to tracked files.

[Contract and checks](../specs/dashboard/run-review.md) · [Comparison](../specs/dashboard/comparison.md) ·
[Decisions](../specs/dashboard/decisions.md) · [Visual baseline](../DESIGN.md) ·
[Components](../src/verdict-trail-web/Components/Runs) · [Tests](../tests/verdict-trail-web-tests)

The [landing preview](https://verdict-trail-demo.sanfctz.workers.dev/) is a manual snapshot. Santiago approved
publishing the landing only, and automatic updates from `main` are not approved. Never publish the viewer, Git files
or evidence. Keep the six-file allowlist and the noindex header. Details are in the [history](m3-history.md#review-order).

## Cases to preserve

| Example | Expected presentation |
| --- | --- |
| Boundary defect | AC-01 failed, HTTP 201 expected and 409 observed, review blocked |
| Corrected run | All five criteria passed, ready for human review |
| Same passing report without the AC-01 link | AC-01 unverified, review blocked |
| Imported or stale evidence | Explain the blocking reason and disable approval |

## Decisions approved by Santiago

- Identify evidence by the SHA-256 of its file. The [demo](../src/verdict-trail-cli/DemoCommand.cs)
  reuses a run ID for two mappings with different verdicts.
- The dashboard may run the fixed, read-only Git queries behind `check`, and no other process.
- Until M4 adds a reviewer, show "Independent review: none recorded". Never simulate one.
- Store decisions in an insert-only SQLite table through Dapper, in `artifacts/decisions.db`.
  Evidence stays in its files.
- A person can approve or reject, always with a reason. Recheck the evidence before accepting
  an approval and keep earlier decisions as history.

## Handoff checklist

- Keep this file to the current state. Move the record of merged work to the [history](m3-history.md).
- Record the contract commit, example paths, changed components and outstanding questions.
- Verify repository boundaries, including symbolic links, before exposing file selection.
- Run `bash scripts/check.sh` for functional changes. Confirm all three demo outcomes.
  Record skipped checks and reasons. Keep screenshots free of personal paths and data.
- Defer agent tooling to M4 and publication to M5.
