# M3 history

Records of merged M3 work, newest first, kept as written at the time. "Next", "Pending" and "Still open"
describe that moment. For the current state see the [M3 handoff](m3-handoff.md).

## Close of M3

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
- [Open](m3-handoff.md#open) lists what else was not checked and the known problems.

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

## After closing M3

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
  loaded the computer. Then it passed four times in a row in both browsers without that load. See [Open](m3-handoff.md#open).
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

## Navigation A · Contract

Merged in PR #36. Branch `claude/m3-run-navigation-contract`, on `6185297`. Documentation only: Run review 19–23,
Decisions 18 and the position of Refresh and Compare in the comparison. Santiago approved Nav 1–6 as recommended.
Earlier checks kept their numbers and wording. `scripts/check.sh` was not run and the signatures were not compiled.

## Step 6 · Decisions recorded from the run page

Base `b6b219e` (PR #31). Branch `claude/m3-decision-integration`. The dashboard now writes one thing: rows in
`artifacts/decisions.db` (ADR-006).

| Surface | What it does |
| --- | --- |
| [`RunBrowser`](../src/verdict-trail-web/Components/Runs/RunBrowser.razor.cs) | Reads the history once per check, submits, and discards a result that belongs to another run |
| [`RunScreen`](../src/verdict-trail-web/Components/Runs/RunScreen.cs) | `ReloadAsync` checks again with the run still on screen. `LoadAsync` still shows Loading |
| `DashboardHost` | Registers `TimeProvider.System`, `DecisionStore` and `HumanReview` |

**Shared markup touched, for Codex.** `RunDetailView.razor` has the `Decisions` slot after all its states and no
longer says "Human approval pending". `RunWorkspace.razor` says "Local review". In `DecisionPanel.razor`,
"Decision saved." takes focus when the history fails right after saving. No styles changed. That line sits too
close to the alert below it.

**Checked on 2026-12-21, on macOS**

- 344 tests passed with no skips, 3 of 3 demo scenarios matched and `bash scripts/check-dashboard.sh` passed.
  I ran the steps of `check.sh` separately to run the test projects in parallel.
- Nine new tests use the run page with real evidence files and a real database. All failed before the change.
  Six deliberate faults in the new code each make at least one of them fail.
- The walkthrough in a disposable copy, in the built-in Chromium browser: failed run, AC-01, both comparisons, a
  blocked approval that saved nothing, an approval, an edit that made it stop applying, and the edit undone.
  Tab, Shift+Tab and Enter, except the browser's Back button once and the last Refresh, which a script focused.
- The files in `artifacts/runs` had the same SHA-256 before and after the approval.
- The stale approval at 360 px in the dark theme, with no horizontal scroll.

**Not checked:** Safari, a screen reader, the integrated page at 1024 px, and a computer that stops in the middle of a write.

**Known.** `HostBindingTests` failed once with "address already in use" while two test processes ran at the same
time. It passed alone three times. `FreePort` releases the port before the host takes it. Not fixed.

**Accepted.** Santiago accepted the integrated page on 2026-12-21. He also asked for a separate pass before the MVP to
make the data and the sidebar easier to read.

**Next.** Codex does the visual check of step 6, then Santiago reviews and merges.

## Step 5 · Human decision panel

Merged in PR #31. Santiago gave visual acceptance of the panel on 2026-12-21.


Base `c4810ab` on `origin/main`, after the step 4 merge in PR #29. Branch
`codex/m3-decision-panel`. It left the dashboard read-only, with no page using the panel.

- Updated [Keyboard](../specs/dashboard/decisions.md#keyboard), [DecisionPanel.razor](../src/verdict-trail-web/Components/Runs/DecisionPanel.razor),
  its new scoped CSS, [DecisionPanelTests.cs](../tests/verdict-trail-web-tests/DecisionPanelTests.cs)
  and this handoff. Parameters are unchanged. [DecisionExamples.cs](../tests/verdict-trail-web-tests/DecisionExamples.cs)
  supplies synthetic histories.
- **Next owner · Claude Code, step 6.** Follow the registration and reload instructions in step 4.
  Place the `Decisions` slot immediately after the entire `.review` block in `RunDetailView`.
  On desktop span both columns below the evidence and criteria. On mobile keep it after
  the selected detail and the criteria list. The panel stacks history below the form when narrow.
  Remove the unconditional “✓ Human approval pending” banner when mounting the panel.
  Only the panel should say pending for a ready run with empty history. Keep the tool verdict
  beside the title, its blocker explanations and “Independent review: none recorded”.
- Key the panel by evidence key. Keep it mounted through same-run reloads so drafts and
  pending focus survive. Render Saving before awaiting submission, retain Saved through
  the history refresh and refresh CanApprove with the run after NoLongerReady. The panel
  focuses the saving status, then the saved ID once available or the submission alert.
  Opening a run still leaves focus to the run view.

**PR #31 follow-up from `872e880` through `eb977db`.** Each retry focuses its error once even
when synchronous validation skips the Saving render. A failed history refresh keeps “Decision saved.”
beside the alert without showing buttons. Tab skips the history heading. The saved row still receives
programmatic focus. In step 6, keep Saved even if the history refresh fails and keep the panel mounted
through RunScreen reloads. Santiago owns visual acceptance and merge.

Each regression failed before its fix. `bash scripts/check.sh` passed 335 tests (21 panel cases,
zero skips) and 3/3 demo scenarios. Browser and dashboard checks below predate these fixes.

**Original checks on macOS.** `bash scripts/check.sh` passed 333 tests (19 panel cases, zero skips)
and 3/3 demo scenarios. `bash scripts/check-dashboard.sh` passed against this branch on
port 5188. Chrome keyboard checks ran separately against a disposable copy using synthetic
callbacks, with no preview route or fixtures in the branch. All 17 cases at 360, 1024 and
1440 px in both themes fit without horizontal scroll. Included delayed history, blocked
approval and working rejection, multiline input, 1,001 characters, multiple codes and 32
rows with 1,000-character reasons. Minimum sampled contrast from computed colors was
5.34:1 or better for text and icons and 4.73:1 or better for focus against the page.

**Still open.** Screen reader announcement checks. Step 6 covers the integrated walkthrough.

## Step 4 · Origin check and decision store, no screen yet

Base `c77cc1a` (PR #28). Branch `claude/m3-decision-store`. The running dashboard still writes nothing: no page
uses the store and it is not registered as a service.

| Surface | What it does |
| --- | --- |
| [`SameOrigin`](../src/verdict-trail-web/SameOrigin.cs) | Answers 403 to a foreign `Origin` on `/_blazor`, for WebSocket, server-sent events and long polling |
| [`DashboardHost`](../src/verdict-trail-web/DashboardHost.cs) | What `Program.cs` had, so the tests start the same pipeline on a free port |
| [`DecisionStore`](../src/verdict-trail-web/Decisions/DecisionStore.cs) | Reads and adds rows in `artifacts/decisions.db`. Its messages are safe to show |
| [`HumanReview`](../src/verdict-trail-web/Decisions/HumanReview.cs) | `Load` gives the panel its `State`. `SubmitAsync` checks the evidence again and gives it its `Submit` |

**For step 6.** Register `TimeProvider.System`, `DecisionStore` and `HumanReview`. Show `Saving` before calling
`SubmitAsync`, and load the run and the history again after `Saved` and `NoLongerReady`. Change "read-only" in
`CLAUDE.md`, `README.md` and the rail in that PR (ADR-006). `RunDetailView` still needs its `Decisions` slot.

**For step 5 (Codex).** Nothing in `DecisionPanel` changed. `ReasonRejected`, `Failed` and an unavailable history
carry one or two full sentences, and the panel adds "Nothing was saved." after `Failed`.

**Checked on 2026-12-20, on macOS.** Decisions 1 to 12 and 14 have tests, with real files, a real database and, for
12, a real socket. The earlier tests cover 13. `bash scripts/check.sh` passed 328 tests with no skips and 3 of 3 demo
scenarios. `bash scripts/check-dashboard.sh` passed on port 5188, now with a foreign `Origin`.

**Not checked:** a computer that stops in the middle of a write, and Decisions 15 and 16, which need the panel
connected.

**Merged in PR #29.** See step 5 above for the panel and remaining integration work.

## Step 3 · Comparison integrated

Base `8b523ee` (PR #27), merged in PR #28. The dashboard stays read-only.

| Surface | What it does |
| --- | --- |
| [`RunComparer`](../src/verdict-trail-web/Runs/RunComparer.cs) | Pure. Builds the choices and the comparison from one loaded snapshot |
| [`RunScreen`](../src/verdict-trail-web/Components/Runs/RunScreen.cs) | The load, retry and late-response rules that `RunBrowser` had, now shared by the four screens |
| `CompareChoicePage`, `ComparePage` | The two routes. They mount Codex's views once and add no focus handler |
| `RunSnapshot.Inputs` | The recorded hashes a comparison needs. Never shown. List and detail types did not change |

**Shared markup touched, for Codex.** `RunDetailView.razor` has the Compare link after the run title, and one
selector in its styles went from `.summary > .mut` to `.summary .mut`. In PR #27, `CompareView.razor` now
counts criteria that exist on one side apart from the changed ones ("1 only after · 4 unchanged").

**Checked on 2026-12-20, on macOS:**

- `bash scripts/check.sh`: 293 tests, no skips, 3 of 3 demo scenarios match, including the two intentional blocks.
- `bash scripts/check-dashboard.sh`: passed on port 5188.
- In the built-in Chromium browser with fresh `demo` files, using the keyboard. At 1440 px: Compare, choice and
  Swap for the two mappings that share a run ID. At 360 px: Compare, choice, a criterion link, Back, and a real
  failure (a nested checkout) followed by Retry. Focus was on a heading or on the same button each time.
- Boundary defect to corrected run: only AC-01 changed, 409 to 201. An unknown key named its side.
- All 226 files in `artifacts/runs` had the same SHA-256 before and after the 360 px session.

**Not checked:** Safari, a screen reader, and the live routes in the dark theme.

**Open, not blocking:** the choice screen lists every other run. With 40 or more it gets long. The same report
and the newest runs come first, so the demo pairs are at the top.

**Pending.** Visual acceptance by Santiago.

## First slice · history

**Outcome, 2026-12-20.** The review is done. `fix/m3-review-findings` covers rewritten
results in imported or stale evidence, focus after loading, personal paths, line breaks in
excerpts, theme continuity and the untested limits. Still open, in order of owner:

- Sonnet: done, merged in PR #25 (see "Sonnet hardening" below).
- Contracts for comparison, missing link and decisions: accepted (see "Opus contracts" below).

**Viewer follow-up on f74fc68.** Codex integrated the narrow layout and status
fixes from the visual audit. Back from the criteria fragment focuses the jump
link. Returning to an unselected run focuses its title. Corruption takes
precedence over stale or imported warnings. Keep the single list button
across loading, failure and recovery.

**Visual acceptance, 2026-12-20.** Santiago accepted the read-only M3 viewer
at `a1c45b2` on `codex/m3-viewer-polish`.

### Opus contracts, 2026-12-20

Base `88ea048` (origin/main). Branch `claude/m3-contracts`, merged in PR #26. It holds the
accepted documents and PR 1 below: types, synthetic examples, three unstyled views and their tests. No page
uses the views yet, so the running dashboard is unchanged.

| Document | Status |
| --- | --- |
| [ADR-005](decisions.md#adr-005--refuse-a-nested-checkout-instead-of-hashing-it), nested checkouts | Accepted. Already how `check` works |
| [ADR-006](decisions.md#adr-006--let-the-dashboard-record-human-decisions-and-nothing-else), recording decisions | Accepted |
| [Comparison and missing link](../specs/dashboard/comparison.md) | Accepted. Read only |
| [Human decisions](../specs/dashboard/decisions.md) | Accepted |

Already approved, so not reopened: evidence identified by SHA-256, SQLite with Dapper in `artifacts/decisions.db`,
insert only, a reason to approve or reject, a recheck before approving, imported evidence blocked, and
"Independent review: none recorded" until M4.

**Accepted by Santiago on 2026-12-20:**

1. Keep refusing nested checkouts (ADR-005).
2. Let the dashboard write that one table (ADR-006). Change "read-only" in `CLAUDE.md`,
   `README.md` and the rail in the PR that ships the first write, not before.
3. A person can reject blocked or imported evidence. Only approving needs a ready run.
4. An approval applies again if the edit is undone, because content decides (ADR-003).
5. Do not store who decided. Without a login a name would prove nothing.

| PR | Owner | Contents |
| --- | --- | --- |
| 1 | Claude Code | Shared contract commit: the comparison and decision types, synthetic examples for each state and minimal unstyled markup |
| 2 | Codex | Comparison markup, styles and focus, from the commit of PR 1 |
| 3 | Claude Code | Comparison reader, pages and tests against real files, in parallel with PR 2. Then integration |
| 4 | Claude Code | `Origin` check on `/_blazor`, then the decision store and its tests. No screen yet |
| 5 | Codex | `DecisionPanel` markup, styles and focus, in parallel with PR 4 |
| 6 | Claude Code, then Codex | Integration, then the full walkthrough with the keyboard in a browser |

Each implementation PR starts with its `(red)` tests. Codex confirms or changes the Keyboard sections
before PR 2 and PR 5.

Checks run on `88ea048`, on macOS:

- `bash scripts/check.sh`: 235 tests, 3 of 3 demo scenarios match, including the two intentional blocks.
  With PR 1 on this branch: 274 tests, no skips, 3 of 3.
- `bash scripts/check-dashboard.sh`: passed on port 5188 against this checkout. This closes the repeat that PR #25 left open.
- The three alternatives in ADR-005 were tried in disposable repositories.
- The three `demo` files were compared by script. Only AC-01 differs in each pair checked: 409 to 201 from the
  boundary defect to the corrected run, and Passed to Unverified without the link.
- A WebSocket handshake to `/_blazor` with a foreign `Origin` returned 101. I did not show that such a page can
  start a session or read evidence. Decisions 12 closes it before the first write.

Not checked: Safari, and anything in the proposed screens. Still open for Codex: new gallery captures and the PR
for `codex/m3-visual-audit`.

**PR 1, for whoever takes 2 to 6**

- Types: [comparison](../src/verdict-trail-web/Runs/ComparisonModels.cs) ·
  [decisions](../src/verdict-trail-web/Decisions/DecisionModels.cs).
- Views: `CompareChoiceView`, `CompareView` and `DecisionPanel` in
  [Components/Runs](../src/verdict-trail-web/Components/Runs). From the merge on their markup belongs to Codex.
- Examples: [comparison](../tests/verdict-trail-web-tests/ComparisonExamples.cs) ·
  [decisions](../tests/verdict-trail-web-tests/DecisionExamples.cs).
- The first 29 tests failed before the markup existed. The review of PR #26 added 10 more. Removing the two guards in `DecisionPanel` makes its tests fail.
- Left out on purpose: focus after loading and after saving (PRs 2 and 5), and the Compare link and the
  decisions slot in `RunDetailView`, which arrive with their pages (PRs 3 and 6) so no link is dead.
- The tests find elements by `data-change`, `data-side` and the classes `choice`, `swap`, `criterion`, `compare`,
  `approve`, `reject` and `decision`. Keep them or change the tests in the same PR.

PRs 1 to 3 are merged (#26, #27, #28). Step 4 is described at the top.

### Sonnet hardening, 2026-12-20

Base `0ab7dfb` (origin/main). Branch `claude/m3-post-23-hardening`, 17 commits, merged in PR #25.
Spec first, then `(red)` test, then the minimal fix. Contract: [run-review.md](../specs/dashboard/run-review.md)
checks 15–18 and the "Local only" and "Explained failure" rules.

| Item | Before (reproduced) | After |
| --- | --- | --- |
| 1. Loopback | `Kestrel__Endpoints__Extra__Url=http://0.0.0.0:5201` added `*:5201` next to `127.0.0.1` and `[::1]`. `ASPNETCORE_URLS` was already ignored. | `LocalBinding.Apply` replaces the Kestrel configuration section with an empty one, so no endpoint can be added or reloaded. The real binary listens only on `127.0.0.1` and `[::1]` with a Kestrel endpoint, `ASPNETCORE_URLS` and `HTTP_PORTS` set. |
| 2. Nested worktree | `ls-files --others` lists the folder as `inner-wt/`. `CodeState` met a directory and said "is a submodule". CLI: exit 3. Viewer: the general sentence. | Same refusal, but named: "'inner-wt/' is a Git worktree inside the repository. Move it outside the repository or list it in .gitignore." The viewer shows it too. Listed in `.gitignore`, the check goes on, and edits elsewhere keep changing the hash. |
| 3. Git error | Git missing, Git exit 128 with a path and a token on stderr and the nested worktree all showed "Cannot check the repository. Check Git and repository access, then retry." | `ToolException` carries `ToolFailure` and a safe `Subject`. The web layer maps each cause to its own sentence (`LoadFailure`) and never shows Git's output or an absolute path. Retry after restoring Git reloaded the list and the detail with the same URL and criterion; focus went to the criterion heading, never to the body. |

Changed: `src/verdict-trail-web/LocalBinding.cs`, `Program.cs`, `Runs/LoadFailure.cs`,
`Components/Runs/RunBrowser.razor.cs`; `src/verdict-trail-workspace/CodeState.cs`, `ToolException.cs`,
`ToolFailure.cs`; `scripts/check-dashboard.sh` (now also lists every listening socket of the dashboard
process and fails on a non-loopback one); `README.md`; the spec; tests `HostBindingTests`,
`LoadFailureTests`, `CodeStateTests`, `CheckCommandTests`. No `.razor` or `.razor.css` file was touched.

Checks run:

- `bash scripts/check.sh`: 235 tests (203 before), no skips, 3 of 3 demo scenarios match, including the
  two intentional blocks. One earlier run failed once in `TemporaryRepository.Dispose` ("Directory not
  empty" under `.git`, test `RejectsEvidenceWithAMissingMember`). I could not reproduce it in 10 more runs.
  It looks like a teardown race with a background Git process, and predates this change. Not fixed.
- `bash scripts/check-dashboard.sh`: passed, but against a disposable copy of this branch on port 5199.
  Port 5188 was held by a Codex instance (pid 42147, from `~/.codex/worktrees/b55c/verdict-trail`), which I
  did not stop. The copy differs only in `LocalBinding.Port` and the script URL. It ran at `6837593`; the
  last commit only rewords a sentence. Repeated on 5188 later, see "Opus contracts".
- Rendered viewer, in the same copy: nested worktree, a stand-in Git that fails with a path and a token on
  stderr, Git missing from `PATH`, then Git restored and Retry. The detail URL with `?criterion=AC-01`
  survived.
- The three tests that passed from the start were broken on purpose to prove they can fail: the
  `.gitignore` case (removing `--exclude-standard`), the `urls` and `HTTP_PORTS` cases (making `Apply` a
  no-op) and both recovery tests (making Retry a no-op).

Risks and open decisions (for Opus and Santiago):

1. **What a nested checkout contributes to the hash.** The contract never said. I kept the refusal, which
   is the only choice that cannot hide a change. Alternatives: (a) leave it out of the hash, as Git does
   for a separate repository, which turns every edit inside it into silent staleness; (b) hash its `HEAD`
   plus its status, which needs more Git queries than the three fixed ones in ADR-004; (c) hash its files,
   which needs its own ignore rules. A Git worktree under the repository stays unsupported until then.
2. `LoadFailure` classifies by `ToolFailure`, not by parsing Git's output, so "dubious ownership" and "no
   commits yet" both read as "git rev-parse (exit code 128)". Telling them apart needs a Git query beyond
   the fixed three, or a decision to parse stderr.
3. Repository-relative folder names (`inner-wt/`) are shown to name the cause. Control characters are
   escaped and the length is bounded. Absolute paths and the home folder never are.
4. Focus after recovering from a cold failure goes to the selected criterion heading, as for any new
   destination. If Codex prefers the Retry button to keep focus, only `RunDetailView.razor` changes.

Item 1 is answered in ADR-005.

At e66ef1c, `bash scripts/check.sh` passed 203 tests and all three demo cases.
The dashboard smoke check and Chrome checks used a disposable copy on local
port 5199 because 5188 was occupied. To repeat the visual checks, open the
viewer after demo and run `playwright-cli run-code "$(cat scripts/verdict-trail-visual.js)"`
from the list. It covers 360, 1024 and 1440 px and mobile keyboard history.

### Review order

1. Review `git diff 32161ac..f722f76` for the complete design and viewer changes,
   or `git diff 4b3a2f3..f722f76` for implementation only. The shared contract
   commit is `f4c8005`. No implementation branch checkout is required.
2. Prioritize the repository boundary and tree snapshot, loopback and Host
   filtering, isolation of damaged files, excerpt sanitization, refresh races
   and evidence identity across two mappings of the same run.
3. Verify Open run, View criterion, All runs, the mobile criteria jump and the
   history rail with keyboard and touch. Status badges must remain informational.
4. Review the [standalone introduction](../landing/index.html) separately against
   its [criteria](../specs/landing/page.md). It does not replace the local run
   list, expose evidence, or change the M5 publication decision.
   On the [public preview](https://verdict-trail-demo.sanfctz.workers.dev/),
   check that both example selectors stay in sync and only Fixed completes the
   trail. Compare both illustrative agent proposals. Integration is planned for M4.

The preview is a manual snapshot in the dedicated Cloudflare Worker
`verdict-trail-demo`. Anyone with the URL can access it. Run
`node --test scripts/landing-preview.test.mjs` to check the preview boundary.
`node scripts/landing-preview.mjs` emits the Worker module on stdout without
deploying it. Keep the six-file allowlist and noindex header when republishing.
Santiago approved publishing the landing only. Never publish the viewer, Git files
or evidence. Automatic updates from `main` are not approved.

Codex checked the integrated viewer with `bash scripts/check.sh` (175 tests,
three matching demo scenarios), `bash scripts/check-dashboard.sh` and Chrome
at 360, 1024 and 1440 px. Repeat them on current main. The landing page uses
illustrative sample states. Its clipboard action was checked with a test double.

- [Contract and checks](../specs/dashboard/run-review.md) · [Visual baseline](../DESIGN.md)
- [Components](../src/verdict-trail-web/Components/Runs) · [Reader](../src/verdict-trail-web/Runs/RunReader.cs)
- [Synthetic examples](../tests/verdict-trail-web-tests/Examples.cs) · [Tests](../tests/verdict-trail-web-tests)

Run `bash scripts/check.sh` from a clean worktree. Start
`dotnet run --project src/verdict-trail-web`, open http://127.0.0.1:5188/
and run `bash scripts/check-dashboard.sh` in a second terminal. Inspect the two
mappings with the same run ID, the AC-01 failure, keyboard focus and Back.
Edit a tracked file in a disposable checkout and refresh to verify the recorded
decision remains visible. Check the CLI and host boundaries, malformed evidence,
per-load tree capture, path redaction and link traversal. The path checks assume
a local working tree without concurrent adversarial filesystem mutations.

The first slice was read-only. Comparison, missing-link simulation and decision
history remain separate synthetic prototypes. Do not port their fixtures or
session state into the viewer. The contracts above were accepted in PR #26.
