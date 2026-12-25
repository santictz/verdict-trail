# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md) · [History](m3-history.md)

## Current state

**M3 is complete.** Santiago decided to close it on 2026-12-23, with main at `6152e30`. The six steps,
[navigation A](#run-navigation-a) (PRs #36 to #40), the [notice for an earlier decision](#earlier-decision-not-saved)
(PR #41) and the fixes for [late results](#late-results) (PR #45) are merged.

The last code commit is `0ec7308`. There, `bash scripts/check.sh` passed 535 tests with no skips and 3 of 3 demo scenarios.
CI passed on `6152e30`. Santiago did the keyboard walkthrough of the [roadmap](../ROADMAP.md#m3-blazor-review) and tried the
dashboard in Safari, as he reported on 2026-12-23. Closing M3 does not mean that everything was checked:

- Astra reviewed the last fixes, `5b2ff0d..541032d`, after the close and found three focus problems. They and a fourth one are
  fixed in PR #49. Astra reviewed it too and left two findings, fixed there in `d06f79b..d037c66`. Neon reviewed those last
  fixes and the one that followed for [every screen](#refresh-while-a-screen-opens). Nobody has reviewed the fixes to its findings.
  See the [third and fourth reviews](#review-of-the-late-results).
- [Open](#open) lists what else was not checked and the known problems.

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
| Neon | Review the pull request that follows #69, which fixes two tests that failed once in a while and the search for private data in a recording |
| Santiago | Merge it, and decide how to start [M5](../ROADMAP.md#m5-public-release). Some texts are from before the end of M4 and need a decision. The [landing page](../landing/index.html) and its [criteria](../specs/landing/page.md) say that the agent workflow is planned. The [collaboration rules](../AGENTS.md#method) say that skills and specialized agents arrive in M4, which closed without them. The [visual pilot](m4-motion.md) was deferred until M4 |

**M4 is complete.** Santiago accepted the last changes in its [contract](../specs/agent-workflow/recorded-session.md) and decided to close it on
2026-12-25, with main at `e32a96c`. The five checks of the [verification plan](m4-verification.md) are merged, and
[a recorded session](../recordings/adjacent-booking/recording.json) can be replayed without a model. Closing it does not mean that everything was checked:

- Two fixes that nobody reviewed are accepted risks: the last one of `guard`, only for Windows, and `31ca0e5..284f59f` in the
  contract of the recorded session.
- The recorded session has no correction, and nothing prevented its reviewer from using tools or the network.
- `replay` was not checked on Windows.
- `AResultThatArrivesAfterLeaving...`, a dashboard test, failed once because its folder was not empty when it deleted it. The
  cause is not known. Writing files there during its loads did not repeat it.
- No test covers the default time limit of the answer that `review-record` reads.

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
| `HumanReview.TakeUnsaved` | Kept a result that added no row until one page took it. [Replaced later](#late-results) by `Untold` and `Told` |
| `RunBrowser` | Takes it when the run opens or the save ends, and drops it on Refresh, on submit and on leaving |
| `DecisionPanel` | `Earlier` parameter and a neutral notice in a live region under the heading |

- Tests: `DecisionPageTests.ASaveThatFailsAfterReturningLeavesTheTextAndTheButtons`,
  `AnEditFoundAfterReturningUpdatesTheRunAndTheEarlierApproval`, `ASaveThatFailsOnAnotherScreenIsToldOnceWhenItsRunIsOpened`
  and `AProblemAlreadyShownIsNotToldAgain`.
- In Chromium and WebKit, with one `git status` delayed: returning before the failure, and failing while on the list. No
  focus change or horizontal scroll at 360, 1024 and 1440 px, in both themes.
- **Not checked:** a screen reader. The two browser scripts were not run again, because navigation did not change.

### Late results

The critical review of `005b22a..f611803` reported six findings on 2026-12-22. All six were reproduced and fixed in branch
`claude/m3-late-decisions`, on main at `05e6192`, in PR #45. Astra reviewed `59c6cae`, and its five comments are
[fixed](#review-of-the-late-results). A second review of those fixes left three more, also fixed, and a third
one three more. The rules are in
[Human decisions](../specs/dashboard/decisions.md#on-the-run-page), 18h to 18l.

| Finding | Cause | Fix |
| --- | --- | --- |
| 1. The list kept an approval that stopped applying | The list ignored every late result except `Saved` | It follows the same path as the detail: `RunBrowser.FollowAsync` corrects the run and then checks everything again |
| 2. Evidence that was deleted or rewritten during a save still looked ready and approved | "Gone" was a `Failed` with a text, so the page could not tell it from a database problem | `SubmitState.EvidenceGone`. "Run not found" also says that the decision was not saved |
| 3. The notice was used up before anybody saw it | The page took it when its parameters arrived | `HumanReview.Untold` only reads. `Told` runs after a render with the panel, or "Run not found", on screen. If the check after the result fails and hides it, `TellAgain` puts it back |
| 4. Approve stayed enabled during the check | The page waited for the check to show what the server already knew | `RunScreen.Correct` blocks the run at once, so the verdict, the earlier approval and Approve follow together |
| 5. The focus fell to the body when the history failed | Recovery only looked at the run, not at its form | It also runs when the form goes away. The script still moves nothing if the focus is somewhere visible |
| 6. Two deliberate faults survived | The tests read the notice without its visibility, and never ended a save while the panel was hidden | `Notice()` fails under `hidden` or without the live region. New tests end saves during and after a failed check |

Three related problems were fixed too. The list could return to the row last opened again when it loaded by itself. The
reason of a refused decision disappeared if the history failed right after it. The first version of the fix used up a
notice that a failed check hid at once.

**Markup changed by Claude Code, normally of Codex:** the problem block of `DecisionPanel.razor` is now a fragment that
also shows without a history, and `RunDetailView.razor` has one more banner under "Run not found". No new styles.

| Check | Where |
| --- | --- |
| 18h | `DecisionPageTests.ALateRefusalChangesTheOpenListWithoutARefresh`, `ALateRefusalKeepsTheFilterOfTheList`, `ALateRefusalKeepsThePageOfTheList`, `ALateFailureToWriteReadsNothingAgainOnTheList` |
| 18i | `EvidenceThatDisappearsDuringASaveIsNoLongerVouchedFor`, `AnUntoldDecisionIsToldEvenIfItsEvidenceIsGone` |
| 18j | `TheNoticeWaitsForAPanelOnScreen`, `ASaveThatEndsDuringACheckIsToldAfterIt`, `ASaveThatEndsAfterAFailedCheckIsToldOnRetryOrOnTheNextVisit`, `ANoticeThatAFailedCheckHidAtOnceIsToldAgain`, `EachRunKeepsItsOwnNotice`, `ALateResultLeavesTheOtherRunOnScreenAlone`, `HumanReviewTests.ANewerUnsavedResultWaitsForItsOwnTelling` |
| 18k | `ApprovingStopsAsSoonAsTheEvidenceIsKnownToBeBlocked`, `AnOlderCheckThatEndsLaterDoesNotBringTheApprovalBack` |
| 18l | `AFormThatGoesAwayDuringACheckRecoversTheFocus`, `AProblemOfThisVisitIsVisibleWithoutTheHistory` |
| All, in a browser | `scripts/late-decisions.mjs`. Its header says how to run it |

**Checked on 2026-12-22, in a clean clone at `a9f5ff5`, on macOS**, before the review

- `bash scripts/check.sh`: 522 tests passed, none skipped, and 3 of 3 demo scenarios matched. `bash scripts/check-dashboard.sh` passed.
- `scripts/late-decisions.mjs`: 14 scenarios in Chromium and WebKit, 408 checks, no failures. Each visual state at 360,
  1024 and 1440 px, but only in the light theme. The second pass did not switch the theme of the dashboard. Against `05e6192`, 12 of the 14 fail in Chromium.
- `scripts/verdict-trail-navigation.js` in both browsers at the three widths, and `scripts/verdict-trail-visual.js` in both.
- 25 deliberate faults in disposable clones: each one makes at least one test fail. Two survived at first, a result shown
  under another key and an old notice that removed a newer one, and each got a test.
- **Not checked:** Safari itself, Firefox, a screen reader and a real phone.

**Limits**

- The comparison does not follow late results. It shows no human decision, but its verdicts can be out of date until Refresh.
- "On screen" means that the page drew the notice, not that a person read it.
- Leaving during the short check after a result counts as told, because the notice was already visible.

### Review of the late results

Astra reviewed `05e6192..59c6cae` in PR #45 and left five comments. All five were right.

| Comment | Fix | Check |
| --- | --- | --- |
| P2. A check that Refresh had replaced brought a dismissed notice back | `RunScreen.ReloadAsync` says whether that load failed on screen. `RunBrowser` puts a notice back only for its own failed check and while its submission still owns the notice | `ACheckThatRefreshReplacedDoesNotBringTheNoticeBack`, `AFailedCheckDoesNotBringBackTheNoticeOfAnOlderSubmission`, and in a browser |
| P2. The focus was lost when a missing run came back during the check | Recovery also looks at the screen before the check. It covers a run that could not be checked too | `ARunThatComesBackDuringACheckRecoversTheFocus`, and in a browser with the focus on the title and on All runs |
| P3. Two submissions with equal results shared one telling | `HumanReview` compares the waiting result by identity | `HumanReviewTests.EqualUnsavedResultsAreToldSeparately` |
| P3. The browser script never used the dark theme | It presses the theme button, waits for `.shell.dark` and checks that the background changed | `scripts/late-decisions.mjs` |
| P3. The browser script failed on a short SQLite lock | Its read waits up to 5 seconds. A longer lock still fails | The same query against a lock of 0.7 seconds |

Checked in a clean clone at `92560b1`, the last code commit, on macOS:

- `bash scripts/check.sh`: 530 tests passed, none skipped, and 3 of 3 demo scenarios matched. `bash scripts/check-dashboard.sh` passed.
- `scripts/late-decisions.mjs`: 17 scenarios in Chromium and WebKit, 444 checks, no failures, now in both themes. Against
  `59c6cae`, the two scenarios that reproduce the P2 comments fail in Chromium.
- The navigation script in both browsers at 360, 1024 and 1440 px, and the visual script in both.
- The 25 deliberate faults again, plus five in the new code. 29 made a test fail. This file said that
  the other one, a replaced check that reports its own failure, had no visible effect. That was wrong, as the second review showed.

**Second review**, of `59c6cae..5b2ff0d`. The five fixes were confirmed for the original steps. Three new comments, all right:

| Comment | Fix | Check |
| --- | --- | --- |
| P2. The focus was lost when "Decision saved." went away during the check after a save | `RunBrowser` recovers it after a save too, except when the panel is about to focus "Decision saved." itself. The title takes it, not the new row | `ASavedStatusThatGoesAwayRecoversTheFocus`, `ASaveWhoseCheckFailsMovesTheFocusOnce`, and in a browser |
| P2. In the visit that decided, a run that came back took the focus from the control that the person had chosen | The panel drops its pending focus when "Run not found" already told the problem (`DecisionPanel.Told`) | `AProblemToldWithoutThePanelDoesNotTakeTheFocusLater`, and in a browser for both visits, with the focus on the title, All runs and Refresh |
| P3. The surviving fault could repeat a dismissed notice if Refresh arrived before the next render was acknowledged | No change in the product, which was right. The rule that prevents it now has its own test | `OnlyTheCheckOnScreenReportsItsFailure`, which fails with that fault. The delayed connection itself was not automated |

Checked in a clean clone at `0ec7308`, the last code commit, on macOS:

- `bash scripts/check.sh`: 535 tests passed, none skipped, and 3 of 3 demo scenarios matched. `bash scripts/check-dashboard.sh` passed.
- `scripts/late-decisions.mjs` at `d27f87b`, with the same product code: 24 scenarios in Chromium and WebKit, 482 checks, no
  failures. Against `5b2ff0d`, five of the new ones fail in Chromium.
- The navigation script in both browsers at 360, 1024 and 1440 px, and the visual script in both.
- The seven earlier faults closest to this change and three new ones: each one makes a test fail. The rest were not run again.

**Third review**, of `5b2ff0d..541032d`. The three comments of the second one were resolved. Three new findings, all right and
reproduced in Chromium and WebKit before the fix:

| Finding | Cause | Fix |
| --- | --- | --- |
| P2. A save that ended behind "Run not found" left the focus on the body | `Told` dropped the focus request of any result, and that screen only tells that a decision was not saved | `RunBrowser.ToldWithoutPanel` is true only for a decision that was not saved |
| P3. On a slow connection the focus went to the title and then to the saved row | `RunBrowser` guessed from the history whether the panel would move the focus. The history can be there before the browser confirms the render that gives the panel its turn | It asks the panel, `DecisionPanel.MovesFocus`, after the render and right before moving |
| P2, older than PR #45. After "Decision saved." had taken the focus, a run that came back without a history left it on the body | The same guess: the panel had nothing left to ask for | The same question |

Santiago also asked to fix a fourth problem, found during this work and older than PR #45. On a slow connection, Refresh right after
Approve lost the focus to the saving status, because the request of "Saving" was still waiting. The panel now drops it when it
is hidden.

The rule is in [One owner for each move](../specs/dashboard/decisions.md#keyboard).

| Check | Where |
| --- | --- |
| A save behind "Run not found": everything works, the check fails, the history fails | `ASaveWhileAManualRefreshReportsGoneStillTakesTheFocus`, and in a browser |
| A slow connection, with a saved row and with a problem | `ASaveWithADelayedRenderDoesNotFocusTheTitleBeforeItsRow`, `AProblemWithADelayedRenderMovesTheFocusOnce`. The saved row also in a browser, with the next reason kept |
| "Decision saved." already told, and the history fails | `AConsumedSavedStatusDoesNotPreventTitleRecovery`, and in a browser with the focus on the title, All runs, Retry and "Decision saved." |
| Refresh or Retry during a save, on a slow connection | `ASavingStatusThatRefreshHidDoesNotTakeTheFocusLater`, and in a browser with only the keyboard |
| The delayed connection of the second review, which was not automated then | In a browser: `18j, slow connection, a check that Retry replaced` |

bUnit confirms every render at once, so the slow connection has its own small renderer, `SlowBrowser`. It uses Blazor types
that can change between versions, and it silences that warning (`BL0006`) in that file only. The browser script delays the
messages of `/_blazor` and records every element that takes the focus, not only the last one.

Checked in clean clones at `e4a549a`, the last code commit, on macOS:

- `bash scripts/check.sh`: 544 tests passed, none skipped, and 3 of 3 demo scenarios matched. `bash scripts/check-dashboard.sh` passed.
- `scripts/late-decisions.mjs`: 35 scenarios in Chromium and WebKit, 610 checks, no failures. The four on a slow connection ran
  three more times in both. Against `773164a`, five of the first nine new ones fail in both browsers. The two of the fourth
  problem fail in both against `77ee399`.
- The navigation script in both browsers at 360, 1024 and 1440 px.
- `scripts/verdict-trail-visual.js` failed once in Chromium, on "Selected criterion on hover, second theme", while other tests
  loaded the computer. Then it passed four times in a row in both browsers without that load. See [Open](#open).
- Deliberate faults: eleven at `74dfb69` and five more at `e4a549a`, in the conditions that the fourth fix changed. Each one makes
  a test fail. In both browsers, a replaced check that reports its failure breaks only the new scenario for it.

**Fourth review**, of `773164a..325e854` in PR #49. Two findings, both right and reproduced before the fix:

| Finding | Cause | Fix |
| --- | --- | --- |
| P2. Refresh lost the focus to a result whose move was already on its way to the browser, and then to the body | The server cannot take back a call that it sent | The button shows how many presses the server has handled (`data-handled`). `focusResult` in `verdict-trail.js` drops a move that arrives while the last press is not handled yet. A save that ends after the press still takes the focus |
| P3. `scripts/late-decisions.mjs` with a filter that matches no scenario reported a passing run | The check of the console always counts | It counts the scenarios and fails if there are none |

Checked in clean clones at `d037c66`, the last code commit, on macOS:

- `bash scripts/check.sh`: 568 tests passed, none skipped, and 3 of 3 demo scenarios matched. `bash scripts/check-dashboard.sh` passed.
- `scripts/late-decisions.mjs`: 41 scenarios in each of Chromium and WebKit, 652 checks, no failures. The four of the first finding
  (the saving status, the saved row, a problem and "Decision saved.") fail in both browsers without the fix. The other two new
  ones check that a press that never reached the server does not hold the focus after the next Refresh or on the next screen.
- The navigation script in both browsers at 360, 1024 and 1440 px, and the visual script in both.
- Three deliberate faults in the new code. Each one makes a test fail, two of them in Chromium and one in bUnit.

#### Refresh while a screen opens

The first finding of the fourth review was also true outside the decision panel. On a slow connection, Refresh lost the focus to any
move that was already on its way. Santiago asked to fix it. It is in PR #50, on main at `fe49f38`.

- Every move that the server asks for now goes through `verdict-trail.js`: `MoveFocusAsync` replaces `FocusAsync`, and `arrive` has
  the same check. Do not use `FocusAsync` in a component.
- `FocusOnNavigate` of Blazor sends its own move and cannot be stopped. `FocusTitle` replaces it and does the same with that check.

Neon reviewed `fe49f38..b5a75f9` and `d06f79b..d037c66`, and left six findings. Five were right:

| Finding | Fix |
| --- | --- |
| P2. A press that never reached the server, as when the connection is down, stopped every later move on the same screen | Any other click, Back or Forward ends the press in the script |
| P2. A result sent between two quick presses took the focus, because the script waited only for the first one | It waits until the server has handled all of them |
| P2. Refresh before the browser confirmed a render lost the focus to the row on return, to the search after Clear filters and to the title after Swap | After a press, the script drops every move of a view, also once the server has handled it. Only a result of the decision panel can take the focus |
| P3. The tests in loose mode accept a component that uses `FocusAsync` again | `EveryMoveOfTheFocusGoesThroughTheScript` reads the compiled code |
| P3. No test noticed if the count of presses waited for the check | `RefreshShowsHowManyPressesTheServerHasHandled` has a check that does not end |

The sixth asked to drop a late `recover` too. It stays: it moves the focus only when nothing has it, and without it the focus would
stay on the body.

Checked in clean clones at `0359872`, the last code commit, on macOS:

- `bash scripts/check.sh`: 570 tests passed, none skipped, and 3 of 3 demo scenarios matched. `bash scripts/check-dashboard.sh` passed.
- `scripts/late-decisions.mjs`: 56 scenarios in each of Chromium and WebKit, 712 checks, no failures. Nine cover a move that was
  already sent, and fail in both browsers against `fe49f38`. Five cover the three P2 findings of Neon, and fail in Chromium
  against `b5a75f9`. The last one is Back and Forward after Refresh.
- The navigation script in both browsers at 360, 1024 and 1440 px, and the visual script in both.
- Seven deliberate faults, one in `FocusTitle` at `01b3bdf` and six in the fixes. Each one makes a test fail.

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

- **Not checked**, left by Santiago for the next round: Firefox, a screen reader, a real phone, forced colors on Windows, and
  a computer that stops in the middle of a write. Older notes above also list Safari, which he tried later.
- **Known, not fixed:** `scripts/verdict-trail-visual.js` presses the theme button and does not wait for the new colors. That is the
  likely cause of its one failure under load.

### After closing M3

Santiago asked for these on 2026-12-23. They are in PR #47 (tests) and PR #48 (screen), the second on top of the first.

| Problem | Cause and fix | Check |
| --- | --- | --- |
| `TemporaryRepository.Dispose` failed once with "Directory not empty" | `git commit` can start `git repack` in the background, and it was still moving objects while the test deleted the folder. It needs two objects in `.git/objects/17`, so it was rare. The tests now turn maintenance off | With two such objects, 20 of 276 deletions failed, one with that message. Without maintenance, 0 of 290. `TemporaryRepositoryTests` |
| `HostBindingTests` could find its port in use | Another process can take the port before the host does. `LoopbackHost` then chooses another one, up to five times. `OriginTests` had the same problem | `LoopbackHostTests` |
| The comparison choice screen listed every other run | With more than 12, it has the search and the pages of the list ([contract](../specs/dashboard/comparison.md#choosing-the-other-run)) | `CompareChoiceTests`, deliberate faults, 81 real runs in Chromium, WebKit and Firefox at 360, 1024 and 1440 px in both themes, and `scripts/verdict-trail-navigation.js` in Chromium and WebKit at 360 and 1440 px |

Neon reviewed both on 2026-12-23 and left nine findings. All of them were right and are fixed. In the screen: a search stayed
active after its field was gone, the search of a run came back after choosing for another one, a page that no longer existed
was remembered, the focus mark was cut at the top, and some criteria had weak tests. In the tests: a host that failed to start
for another reason was not disposed, and three gaps in the new tests. Neon has not reviewed the fixes.

Santiago accepted the comparison choice screen on 2026-12-23, and confirmed that the title takes the focus when
"Decision saved." goes away, not the new row.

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
- Show "Independent review: none recorded" while the dashboard does not read one. Never simulate one.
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
- Defer publication to M5.
