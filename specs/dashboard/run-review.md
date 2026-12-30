# Run review · Technical contract

First dashboard slice: open a recorded run, see why it is blocked and inspect AC-01. Read only.
See also [comparison](comparison.md) and [human decisions](decisions.md). [Ownership](../../AGENTS.md) ·
[Walkthrough steps 1 and 2](../../ROADMAP.md#m3-blazor-review)

**Status.** Implemented. Santiago chose layout A and approved its six open decisions on 2026-12-21. The
[navigation contract](#navigation-contract) and checks 19–23 describe it. Santiago accepted how it looks on 2026-12-21.

## Routes

| Route | Screen |
| --- | --- |
| `/` | Run list |
| `/runs/{key}` | Run detail, no criterion selected |
| `/runs/{key}?criterion=AC-01` | Run detail with that criterion open |
| `…#criteria` | The same run and criterion, at the criteria list |
| `…#human-decision` | The same run and criterion, at the human decision |

`key` is the SHA-256 of the evidence file, in lowercase hex. A run ID is not enough: `demo` saves two
files with the same one. The server looks the key up among the files it found, so a URL can never name
a path. Selection uses plain links, which keeps the Back button and the keyboard working.

## Where each value comes from

| Value | Source |
| --- | --- |
| Files listed | `artifacts/runs/<folder>/evidence*.json`, one level deep, newest `createdAtUtc` first, then by key in ordinal order |
| Commit, uncommitted changes, variant | `subject`. Null for imported evidence |
| Specification version, mapping path | `inputs.specVersion`, `inputs.linksPath` |
| Test count | Results in the TRX report, only if its hash matches `inputs.trxSha256`. Otherwise null, shown as unknown |
| Approved revision | `approved.revision`. The detail says "Compared with approved revision" and its SHA. Without it, a generated run says "Approved checks: not compared" and an imported one says nothing |
| Recorded decision | `decision` in the evidence |
| Current decision | `EvidenceChecker`. It keeps the recorded reasons and adds what it finds now |
| Criterion title, given, when, then | The criteria file, only if its hash matches `inputs.criteriaSha256`. Otherwise null, shown as unavailable |
| Expected, observed and test names | The linked test. Opaque text: the UI never adds "HTTP" or parses it. The only change is that the repository root becomes `.` and the home folder `~` |
| Failure excerpt | The linked test's `message`: at most 500 characters, line breaks kept and other control characters already escaped. Paths are shortened the same way, even when the 500-character limit cut one in half |

The variant is always visible. The faulty and the corrected demo runs share the same tree hash, so
without it the same code would seem to give two results.

## Read model

`VerdictTrail.Web.Runs`. Immutable and already decided: markup never computes a verdict.

```csharp
public abstract record ViewState<T>
{
    public sealed record Loading : ViewState<T>;
    public sealed record Failed(string Message) : ViewState<T>;
    public sealed record Ready(T Value) : ViewState<T>;
}

public sealed record RunSummary(
    string Key, string RunId, DateTimeOffset CreatedAtUtc, EvidenceSource Source,
    string? Commit, bool WorkingTreeDirty, string? Variant,
    string SpecVersion, string LinksPath, int? TestCount,
    int PassedCriteria, int TotalCriteria, Decision Recorded, Decision Current, string? ApprovedRevision = null);

public sealed record UnreadableRun(string Path, string Problem);

public sealed record CriterionText(string Title, string Given, string When, string Then);

public sealed record CriterionView(
    string Id, CriterionText? Text, CriterionStatus Status,
    IReadOnlyList<LinkedTest> Tests, IReadOnlyList<string> UnlistedCases);

public sealed record RunDetail(
    RunSummary Summary, string? TrxPath, IReadOnlyList<CriterionView> Criteria);
```

`Decision`, `EvidenceSource`, `CriterionStatus` and `LinkedTest` are the existing Core types.

## Components

The [navigation contract](#components-and-state) lists the parameters and events of `RunListView` and `RunDetailView`.
Both are presentational and receive no services. Two routable pages, `RunsPage` and `RunPage`, render
`RunBrowser`, which loads the state. `Ready(null)` means that no run has that key. An unknown `SelectedCriterion`
behaves as none.

## States to cover

| State | Example | Must show |
| --- | --- | --- |
| Loading | | That runs are being checked |
| Empty | No runs and nothing unreadable | The command that creates runs, `dotnet verdict-trail verify --criteria <path> --links <path>`. It is the same in a clone and in the [NuGet tool](../verify/nuget-tool.md#the-dashboard), and replaces the `demo` command, which only works in this repository |
| Failed | Git is not available | The message and a way to retry |
| Not found | Unknown key | A link back to the list |
| Blocked by a failure | Boundary defect | AC-01 failed, expected 201, observed 409 |
| Ready for review | Corrected run | Five of five passed, approval still pending |
| Blocked by a missing link | Same report without the AC-01 link | AC-01 unverified, no linked test |
| Imported | `evaluate` output | Its origin and `evidence-not-bound-to-code` |
| Stale | A file edited after the run | `evidence-stale`, with the recorded decision still visible |
| Unreadable | Evidence with schema version 1 | Path and problem, without hiding the other runs |
| Not connected | The dashboard stopped with the page open | A notice over the page, in its type and theme, with the command that starts the dashboard and what the page does to connect again |
| Unavailable text | The criteria changed after the run | The criterion ID and why its text is missing |

Every status has text and an icon. Color only reinforces it: Passed is blue, Failed is red, Unverified is amber and Blocked is black, or white in the
dark theme. The color of Blocked does not change with its causes.

**Not connected.** Without the dashboard nothing on the page works, so the notice covers it and takes the focus. Blazor decides when to try and when to stop,
and the notice only says it:

| Blazor | The notice says | Button |
| --- | --- | --- |
| Tries on its own, for about six minutes | That the page connects on its own, and the seconds to the next attempt when there is a wait | |
| Stopped trying | That it stopped | Try again, which gets the focus and keeps it. Coming back to the tab tries too |
| The dashboard is back and does not know this visit, also after Try again | The page reloads. If the person keeps it because of an unsent reason, that the text can be copied before reloading. The notice stays below and lets the page be read, selected and copied. The page does not ask again on its own | Reload, which gets the focus |

Esc does not take the notice away. When it connects again the notice goes away and the focus returns to where it was.

## Functional rules

- **One snapshot per load.** The tree hash is read once and reused for every run. A check takes about
  0.2 s, so checking 20 runs one by one would take about 4 s. `EvidenceChecker.CaptureAsync` takes the
  snapshot once.
- **Isolated failures.** Evidence that cannot be parsed or checked goes to `Unreadable`. Only a failure
  to read the repository itself produces `Failed`.
- **Explained failure.** `Failed` says which cause stopped the check, in one sentence and without Git's own
  output, an absolute path, the home folder or an environment value:

  | Cause | Says |
  | --- | --- |
  | Git cannot start | Git is not available, and to install it or fix `PATH` |
  | Git ends with an error | Which Git subcommand and exit code, and to run it in the repository |
  | Git does not answer in time | Which Git subcommand, and to retry |
  | The repository has no commits | To make a first commit |
  | A worktree or clone, or a submodule, is in the tree | That folder, relative to the repository, and what to do |
  | A name, or the target of a link, is not valid UTF-8 | That path, with the invalid bytes escaped, and what to do |
  | A link leaves the repository | That a path was refused for safety, such as a link that leaves it |
  | Files cannot be read | To check access permissions |

  Anything else keeps the general sentence. List and detail show the same text. The one button that says
  Refresh after a successful load says Retry in `Failed`: there is never a second control.
- **No links out of the repository.** `Repository` refuses a path that leaves the root through a
  symbolic link. The rule is in Workspace, so the CLI has the same protection.
- **Local only.** Listen on loopback and accept only local host names. Configuration cannot add a
  listener: `Kestrel__Endpoints__*`, `ASPNETCORE_URLS`, `--urls` and the like never widen the binding.
  Rejecting a foreign `Host` header is a second layer, not proof that the socket is limited.
- **No prerendering.** Interactive Server without it, so each visit checks the runs once.
- **No commands.** The dashboard never starts a suite. It does not reference the CLI or `samples/`.

## Acceptance checks

1. A link inside the repository that points outside it is refused, for a file and for a folder.
   A link that stays inside still works.
2. The three `demo` verdicts appear as three runs with different keys, although two share a run ID.
3. The boundary-defect run shows revision, variant, specification version, test count and
   `criterion-failed:AC-01`.
4. Selecting AC-01 shows 201 expected, 409 observed, the test name, the report path and the excerpt.
5. Editing a tracked file and refreshing adds `evidence-stale` and keeps the recorded decision visible.
6. A damaged evidence file leaves the other runs listed.
7. A changed TRX gives an unknown test count and `evidence-tampered-or-corrupt`.
8. A changed criteria file never shows its new text next to old evidence.
9. An excerpt, an expected or observed value or a test name that contains the repository root or the
   home folder shows neither.
10. `VerdictTrail.Web` references neither the CLI nor the sample, and cannot reach `ChildProcess`.
11. bUnit covers every row in the states table except "Not connected", which needs a browser: `scripts/installed-dashboard.mjs` covers it.
12. Results rewritten after the run add `evidence-tampered-or-corrupt`, also when the evidence is
    imported or stale. `check` and the dashboard agree.
13. Opening a run moves focus to its final heading. Refresh keeps focus on a control or heading.
14. The chosen theme survives navigation between screens. A new visit starts in the light theme.
15. With a Kestrel endpoint on every interface, a URL override or a port setting, the host still listens
    only on loopback at the dashboard port. The effective addresses are checked on a real socket,
    not through the `Host` filter.
16. A Git worktree or clone inside the tree, with `.git` as a file or as a folder, is not a submodule.
    `check` and the dashboard stop and name that folder, and say to move it outside the repository or list it
    in `.gitignore`. Listed in `.gitignore`, it no longer stops them. Edits to tracked files and new files
    that are not ignored keep changing the hash, and a link that leaves the repository is still refused.
    [ADR-005](../../docs/decisions.md#adr-005--refuse-a-nested-checkout-instead-of-hashing-it) keeps
    this refusal as the rule.
17. For each cause in the table, the list and the detail show its own sentence. None shows an absolute
    path, the home folder or text written by Git. A stand-in Git that prints a path and a token to its
    standard error proves it.
18. After Git is restored, Retry loads the runs again from the same control. The URL, the evidence key and
    the selected criterion are the same before and after, and the list shows no stale error. Focus is
    never lost to the page body.

### Navigation A

Tests cite the letter, such as `Run review 20c`.

19. **Unreadable files and empty states**
    - a. With 13 unreadable files, one closed disclosure above the list says how many there are. Enter or Space
      shows every path and problem. With none, there is no disclosure.
    - b. Typing in the search, filtering and changing page leave it open or closed as it was.
    - c. No files, only unreadable files, no matches and an unknown key each show a different message.
      Only the first shows the `verify` command. No matches offers **Clear filters**.
20. **Order, filters and pages**
    - a. 69 runs show 12 per page in 6 pages, newest first and then by key. The last page says "61–69 of 69".
    - b. Search, verdict and reason apply to the whole snapshot before paging. A match on row 41 appears on page 1.
    - c. All, Blocked and Ready count `Current` over the whole snapshot. A run recorded as ready and now stale
      counts as Blocked.
    - d. A reason finds a run that has it as a secondary cause.
    - e. Changing the verdict clears the reason. Choosing a reason while on Ready changes the verdict to All.
    - f. A filter edit returns to page 1, announces the new total and leaves focus in the control.
      Changing page focuses the first row of that page.
    - g. Filtering, paging and returning focus read no file and no human decision. The list reads the latest human
      decisions once for each check, and again when one is saved or found not to apply.
    - h. Refresh and Retry keep the filters. If there are fewer pages, the last one is shown. A chosen reason
      that no run has any more stays chosen and gives no matches.
21. **Labels and rows**
    - a. The list and the detail give one run the same title, following [Labels](#labels).
    - b. The two `demo` mappings that share a run ID and a time have different titles.
    - c. Date, origin, run ID and full mapping path are visible in the row at 360, 1024 and 1440 px.
    - d. Two files equal in all of those show a key prefix that differs. The link still uses the full key.
    - e. A row is one link and one Tab stop. It shows **Open run**, the criteria count, the tool's verdict and,
      when blocked, the primary cause and "+N more".
    - f. A row shows the latest human decision apart from the tool's verdict: approved, rejected, or an approval that
      no longer applies. A ready row without one says that approval is pending. A blocked row without one says nothing.
    - g. If the history cannot be read, the runs stay, one message says why and no row says anything about approval.
22. **Causes and verdicts**
    - a. The primary cause follows [Causes](#causes) for each pair of neighboring ranks. Ties keep the supplied order.
    - b. An unknown code is shown verbatim, alone or as one of several.
    - c. The detail shows every `Current` reason with its original code, and `Recorded` when it differs.
    - d. An unverified criterion never reads as "no linked test" in a row or a cause. Only the opened criterion
      says so, when its list of tests is empty.
    - e. The tones of a verdict do not change.
23. **URL and focus**
    - a. Every row of [URL and focus](#url-and-focus) works with only the keyboard.
    - b. Opening row 41 and returning, with All runs or Back, shows page 4 with the same filters and focuses that row.
    - c. If that run is gone or no longer matches the filters, the filters stay and the list heading takes focus.
    - d. No criterion is selected on load, and loading never changes the URL.
    - e. Each screen has one Refresh or Retry. It keeps focus through loading, failure and recovery.

## Navigation contract

Based on the [study](../../docs/design/run-navigation/README.md). Santiago approved the choices marked **Nav 1–6**, listed in the
[history](../../docs/m3-history.md#decisions-approved-by-santiago-for-navigation-a).

### Components and state

```csharp
namespace VerdictTrail.Web.Runs;

public enum VerdictFilter { All, Blocked, Ready }

/// <summary>Page starts at 1. Kept for one visit and never put in the URL.</summary>
public sealed record RunQuery(
    VerdictFilter Verdict = VerdictFilter.All, string? Reason = null, string Search = "", int Page = 1);

/// <summary>KeyPrefix is null unless two files would look the same.</summary>
public sealed record RunLabel(string Title, string? KeyPrefix);

public sealed record RunCause(string Code, string Text);

public sealed record RunRow(RunSummary Run, RunLabel Label, RunCause? Primary, int MoreCauses);

/// <summary>All, Blocked and Ready count the whole snapshot. Matches counts what the filters leave.</summary>
public sealed record RunListPage(
    IReadOnlyList<RunRow> Rows, int Matches, int Page, int PageCount,
    int All, int Blocked, int Ready,
    IReadOnlyList<RunCause> ReasonOptions, IReadOnlyList<UnreadableRun> Unreadable);

/// <summary>A new instance asks for focus once. A null key means the list heading.</summary>
public sealed class ListFocus(string? key) { public string? Key { get; } = key; }

public enum RunAnchor { HumanDecision, Criteria }
```

| Component | Parameters | Events |
| --- | --- | --- |
| `RunWorkspace` | `RenderFragment? ChildContent`, `bool Failed` | `EventCallback OnRefresh` |
| `RunListView` | `ViewState<RunListPage> State`, `RunQuery Query`, `ListFocus? Focus`, `ViewState<IReadOnlyDictionary<string, HumanDecision>> Decisions` by evidence key | `EventCallback<RunQuery> OnQuery`, `EventCallback<string> OnOpen` with the evidence key |
| `RunDetailView` | `ViewState<RunDetail?> State`, `RunLabel? Label`, `IReadOnlyList<RunCause> Causes`, `string? SelectedCriterion`, `RunAnchor? Anchor`, `bool KeepFocus`, `bool NotSaved`, `RenderFragment? Decisions` | None. Links do the navigation |
| `DecisionPanel` | `ViewState<DecisionHistory> State`, `bool Decided`, `SubmitState Submit`, `SubmitState? Earlier`, `bool Hidden`, `bool Told`, `string Draft` | `EventCallback<DecisionRequest> OnDecide`, `EventCallback<string> OnDraft` |

| Owner | Keeps | Does |
| --- | --- | --- |
| `ReviewSession`, one per visit | Theme, `RunQuery`, the [`ChoiceQuery`](comparison.md#choosing-the-other-run) of the last run compared, key of the last row opened, unsent reasons by evidence key | Nothing else. A browser reload starts over |
| `RunScreen` | The snapshot and the request number | Loads, retries and drops late responses, as today. Tells the header whether the load failed |
| `RunBrowser` | History, submission and focus requests | Builds the page, label and causes with pure functions, corrects the query, reads the anchor and handles focus on fragments |
| Pages | Nothing | Pass the key and criterion. The two comparison pages also connect the header's Refresh |
| Views | Only what is being typed or was last focused | Render what they receive and raise events. They compute no verdict, order or label |

- `OnQuery` carries the whole new query. `RunBrowser` applies 20e and 20f and sends the corrected one back.
- `OnOpen` only records the return key. The row stays a normal link, so opening it in a new tab also works.
- **Refresh moves to the header (Nav 3).** One button in `RunWorkspace` serves the four screens. The list,
  the detail and `ComparisonHeader` lose theirs.
- **The `Decisions` slot never moves.** `RunDetailView` renders it at one fixed place in the component tree, in
  every state, with or without a selection. Another place in the tree would create a new panel and lose the draft.
  The source order is selected evidence, human decision, criteria, evidence files. Columns come from CSS only.
- **Reused:** `RunSummary`, `RunDetail`, `RunSnapshot`, `RunReader` and its order, `ViewState`, `RunStatus` and
  its tones, `HumanReview` and `DecisionStore`.
- **Removed with A:** the rail and its styles, `RunWorkspace.Runs` and `CurrentKey`, `RunScreen.Runs`,
  `RunStatus.Compact`, `RunDetailView.Describe` and `RunList`. The script in `App.razor` that restores focus after
  `#criteria` is replaced by one that covers both anchors.
- **Reads.** One repository snapshot for each load, Refresh or Retry, and one for each submission, as today.
  One history read for each check of an open run or of the list. Nothing else on these screens reads files.

Example values, all synthetic:

| Value | Example |
| --- | --- |
| `Query`, filtered | `new(VerdictFilter.Blocked, "evidence-stale", "links 14:32", 1)` |
| `State`, page 4 without filters | Rows 37–48, `Matches` 69, `Page` 4, `PageCount` 6, `All` 69, `Blocked` 66, `Ready` 3 |
| A row | `Label` ("demo-fault:inclusive-end · 14:32:07", null), `Primary` ("criterion-failed:AC-01", "AC-01 failed"), `MoreCauses` 2 |
| `Focus` | `new("<key of row 41>")` on return, `new(null)` if it is gone, null on a first visit |
| `Anchor` | `HumanDecision` for `/runs/{key}?criterion=AC-01#human-decision`, null without a known fragment |
| Panel, blocked run | `Ready` history with no decisions, `CanApprove` false, `ApprovalBlockedBy` `criterion-failed:AC-01` |

### List

- **Order.** Newest `CreatedAtUtc` first, then the key in ordinal order. `RunReader` already does this.
- **Search.** Splits the text at spaces and ignores case. Every term must appear in the title, run ID, mapping
  path, date (`yyyy-MM-dd`), time (`HH:mm:ss`), origin, variant or visible key prefix. All times are UTC.
- **Verdict.** All, Blocked or Ready, from `Current`. Never from `Recorded`.
- **Reason.** One exact code, such as `criterion-failed:AC-01`, matched against every `Current` reason. The options
  are the distinct codes in the snapshot, in the order of [Causes](#causes) and then ordinal.
- **Pages.** 12 runs **(Nav 4)**. Previous and Next are disabled at the ends. The total and range are in a polite
  live region.
- **While loading or failed** the filters are hidden and kept. With no readable runs they are not shown.
- **Refresh** may close the unreadable files disclosure. Its state is not saved.

### Labels

1. **Base.** `{variant} · {HH:mm:ss}`. Imported evidence uses "Imported report" and a missing or blank variant uses
   "Unknown variant" instead of the variant. The variant is shown as recorded **(Nav 1)**.
2. **Mapping.** If runs with the same base and UTC date use different mapping paths, each one adds its mapping file
   name without the extension: `production · 14:32:09 · links` and `production · 14:32:09 · links-missing-ac01`.
   No path is treated as the default one.
3. **Key prefix.** If title, date, origin, run ID and mapping path are all equal, show the first 8 characters of
   the key, or as many as it takes to tell them apart.

Labels come from the whole snapshot, so a filter or page never changes them. A new or deleted file can. They are
only text: links, the return key and decisions always use the full key. The comparison uses the same titles.

### Causes

Only the order and wording of what is shown. It changes no decision, array or code. The lowest rank is the primary
cause, equal ranks keep the supplied order, and the detail lists all of them in the same order **(Nav 2)**.

| Rank | Code | Text |
| --- | --- | --- |
| 1 | `evidence-tampered-or-corrupt` | Evidence does not match its inputs |
| 2 | `criterion-failed:<id>` | `<id>` failed |
| 3 | `approved-checks:criterion-failed:<id>` | `<id>` failed with the approved tests |
| 4 | `approved-checks:build-failed` | The code does not compile with the approved tests |
| 5 | `checks-changed:<path>` | `<path>` is not as approved |
| 6 | `tool-timeout` | The run timed out |
| 7 | `no-tests-discovered` | No tests were discovered |
| 8 | `criterion-unverified:<id>` | `<id>` unverified |
| 9 | `criterion-ambiguous:<id>` | `<id>` has unlisted test cases |
| 10 | `test-exit-code-unknown` | The test process exit code is unknown |
| 11 | `test-process-exit-code:<n>` | The test process exited with code `<n>` |
| 12 | `evidence-not-bound-to-code` | The report is not bound to this code |
| 13 | `evidence-stale` | Code or specification changed, or the run is from an earlier version |
| 14 | Any other | The code itself, verbatim |

Any other `approved-checks:<reason>` has the rank of its reason, and its text followed by "with the approved tests". An unknown reason is shown
verbatim. The three rows of the [approved checks](../agent-workflow/approved-checks.md#dashboard) have the tone of a failure.

The study puts ranks 6 and 7 after 9. A timeout or an empty report leaves the criteria unverified, so here the
cause goes before its effect. A code matches only if it is exact, or has text after the first colon where the table
shows one. "+N more" is the number of `Current` reasons minus one. A blocked run without reasons says "No reason
supplied". Tones still come from `RunStatus.DecisionTone`, not from the primary cause.

### URL and focus

Known criteria only. An unknown one counts as no selection: the URL stays as typed, and the jump links leave it out.

| Step | URL | Focus |
| --- | --- | --- |
| Open the list, nothing to return to | `/` | List heading |
| **Open run** | `/runs/{key}` | Run title |
| **All runs**, the logo or Back to the list | `/` | The row last opened, on its page. Otherwise the list heading |
| **Human decision** | Adds `#human-decision`, keeps the criterion | "Human decision" heading. Tab reaches the reason |
| **View criteria** | Adds `#criteria`, keeps the criterion | Criteria section. Tab reaches the first criterion |
| Choose a criterion | `?criterion=AC-01`, without a fragment | Heading of that criterion |
| Back over a jump | The previous URL | The link that made the jump |
| Back over a choice of criterion | The previous URL | Its section if it has a fragment, else its criterion heading, else the run title |
| Forward | The next URL | The destination, as if its link had been used |
| **Compare**, a choice, **Swap** | As in [comparison](comparison.md#routes) | The heading of that screen |
| Back from a comparison, or a criterion link in it | The run URL | Its section, criterion heading or run title, in that order |
| Typed or reloaded URL with a fragment | Unchanged | The section once the run is loaded. The title if there is no run to show |
| Refresh or Retry | Unchanged | The same button |

- Jumps can be chained. From `#human-decision`, View criteria and then Back returns to `#human-decision` with focus
  on that View criteria link. A second Back goes to the first link.
- The jump links appear after the run title and again beside a selected criterion. Back returns to the one that was
  used, also after a browser reload. If that one is not on screen, it uses the first visible one with that
  destination.
- If the direction of a history step is not known, focus the destination. Focus never falls to the page body.
- If a check that nobody asked for removes what had the focus, focus the title, also in the list. Anything else that has it keeps it.
  If the decision panel is about to focus its own result, only the panel moves it. See [Keyboard](decisions.md#keyboard).
- Refresh or Retry keeps the focus on every screen, even if the first load had not ended. The server cannot take back a move of the
  focus that it already sent, or that waits for the browser to confirm a render. So the script decides on arrival, and every move
  that the server asks for goes through it:
  - A view moves the focus because of a link, a button, Back or Forward. If the last of those was Refresh or Retry, the move is
    older, and the script drops it. Any later one ends that, also if the press never reached the server. So does a new
    screen, which has its own button.
  - A result of the decision panel can also end after the press, and then it takes the focus. The button shows how many presses the
    server has handled. Until it has handled the last one, also of several quick ones, a result that arrives is older.
    The count cannot tell a press that is on its way from one that was lost. After a lost one, Refresh keeps the focus until
    the person uses something else.
  - A recovery is never dropped. It moves the focus only when nothing has it.
- Tab order in a run: header, All runs, then after the title Human decision, View criteria and Compare, then the
  page in source order.
- With a known `Anchor`, `RunDetailView` leaves focus to `RunBrowser`, so two handlers never compete.
- A return target is used once per visit to the list, after the runs load. Refresh never uses it.
- If the first load fails, the error heading takes focus and the destination is spent. Recovery stays on Retry.
- Steps inside one path and query never reach C#: a browser script moves focus for them. Every other step is a
  Blazor navigation, and `RunBrowser` asks the same script to focus a section once the run is on screen.
- Choosing the criterion that is already open focuses its heading again. **Clear filters** focuses the search.

### Synthetic cases

| Case | Must show | Checks |
| --- | --- | --- |
| 0 runs, 0 unreadable | "No runs yet" and the `verify` command, without filters | 19c |
| 0 runs, 13 unreadable | "No readable runs" and the count, without the `verify` command | 19a, 19c |
| 3 runs, 0 unreadable | The `demo` verdicts, no page controls, two titles that differ by mapping | 20a, 21b |
| 69 runs, 13 unreadable | 66 blocked, 3 ready, 6 pages, 17 run IDs that appear twice | 19a, 20, 21 |
| Row 41 | Page 4 again after All runs and after Back, with and without filters | 23b, 23c |
| Failure, exit code and stale | "AC-01 failed +2 more", the failure tone and all three codes in the detail | 22a, 22c |
| Corrupt and stale | "Evidence does not match its inputs +1 more" | 22a, 22e |
| No tests, five unverified | "No tests were discovered +N more" | 22a |
| Only an unknown code | That code verbatim | 22b |
| Imported | "Imported report", no commit, its blocking cause, approval blocked | 21a, 22c |
| Stale approval | Blocked in the list, and that the approval no longer applies | 20c, 21f, Decisions 6 |
| Two files equal except for their key | Different key prefixes and separate histories | 21d, Decisions 8 |
| Unknown criterion with a fragment | No selection, and focus on that section | 23a |

Check each one in both themes at 360, 1024 and 1440 px, without horizontal scroll.

### Tests

| Check | Where |
| --- | --- |
| 19 | bUnit on `RunListView`. Enter and Space in a browser |
| 20 | Unit tests of the function that builds the page. bUnit on `RunBrowser` with a counting reader for 20f–20h |
| 21 | Unit tests of labels, `RunListView` and `RunDetailView` in bUnit, and real `demo` files for 21b. Widths in a browser |
| 22 | Unit tests of causes. The existing tone tests stay |
| 23 | bUnit for focus requests and for the anchor. Back, Forward, chained jumps and reload in a real browser, because bUnit has no history: `scripts/verdict-trail-navigation.js` over the list that `scripts/navigation-cases.py` creates |

## Delivery

| PR | Owner | Contents |
| --- | --- | --- |
| A | Claude Code | Symbolic link fix, `src/verdict-trail-web` and `tests/verdict-trail-web-tests` scaffolding, the types above, synthetic examples for every state and minimal unstyled markup |
| B | Codex | Markup, styles and focus behavior of both views, from the commit of PR A |
| C | Claude Code | Run reader, pages and tests against real files, in parallel with B |
| D | Claude Code, then Codex | Integration, then visual and keyboard check in a browser |

PR A creates the `.razor` files. From its merge on they belonged to Codex, until the
[ownership](../../AGENTS.md#ownership) changed on 2026-12-22.

### Verification notes for checks 1–11

- Check 1 includes chained links, links in parent directories and loops. Reject an
  escaping hop before following it, including during discovery and tree hashing.
- Checks 2–8 use the same captured tree for the list and the selected detail.
  Keep distinct mappings identifiable.
- Checks 9–11 cover encoded excerpts, component states, retry and local host
  filtering. Preserve the selected criterion across refresh. The dashboard never
  reads a file path from a route or executes a verification suite.

### Navigation visibility

Run rows show an explicit “Open run” action and criterion links identify their
destination before hover. Keep the entire row as one keyboard stop. Point back
to the list with one “All runs” link, above the run title. Criteria use persistent
visual cues. A verdict badge is informational. Refresh, retry and theme controls use
button styling and stay distinguishable from status text in either theme.

On narrow screens, View criteria jumps to the current run's criteria section.
Keep the evidence key and any selected criterion in the URL. The next Tab must
reach a criterion link without returning to the list.

### Visual checks for the read-only viewer

- At 360, 1024 and 1440 px, each run shows its criteria count, variant,
  origin, mapping, decision and one Open run link. On phones give the ID
  and mapping the full row before the decision and action.
- The selected criterion keeps a visible keyboard focus cue on its heading.
  Use a short accent instead of framing the whole heading. Keep a separate
  focus ring on links and buttons.
- Keep short expected and observed values together where space allows. Stack
  long values, wrap long excerpts and keep every character selectable. Preserve
  the supplied strings and the reason codes in both themes.
- Hovering a selected criterion preserves its status color. The icon of the current
  decision badge and the explanatory panel follow the same tone, including
  when a failed run also has stale evidence. Keep every supplied reason.
- The selected criterion is marked before any hover, and its status stays legible
  during it. Check the two separately, in both themes.
- The list of blocking reasons has the height, the corners and the inner space of the search beside it, in every browser. Its arrow is
  as far from the border as the text, and a long reason ends before it. The browsers draw their own arrow in other places, and Safari its own height.
- With forced colors, the active verdict filter and the selected criterion stay
  marked after focus moves away. System colors replace the fill and the bar.
- The drawing over the criteria has one track per criterion, in their order. A passed one is whole, a failed one stops at a block and
  an unverified one is an empty outline. The tracks say nothing about the run: a stale run can have all of them whole and still be blocked.
  Without criteria there is no drawing, and many criteria make thinner tracks, not a taller drawing. It is hidden from assistive
  technology, because the count and the list say the same. With forced colors it takes the system colors, whatever the theme of the page.
- Tampered or corrupt evidence takes the failure tone even when stale or
  imported. Stale evidence alone remains a warning.
- After View criteria and Tab, Back returns focus to the visible jump link.
  Back from a criterion to the unselected run focuses the run title.
  [URL and focus](#url-and-focus) extends both rules.
