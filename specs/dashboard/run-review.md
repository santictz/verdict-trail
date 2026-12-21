# Run review · Technical contract

First dashboard slice: open a recorded run, see why it is blocked and inspect AC-01. Read only.
Later slices: [comparison](comparison.md) and [human decisions](decisions.md). [Ownership](../../AGENTS.md) ·
[Walkthrough steps 1 and 2](../../ROADMAP.md#m3-blazor-review)

## Routes

| Route | Screen |
| --- | --- |
| `/` | Run list |
| `/runs/{key}` | Run detail, no criterion selected |
| `/runs/{key}?criterion=AC-01` | Run detail with that criterion open |

`key` is the SHA-256 of the evidence file, in lowercase hex. A run ID is not enough: `demo` saves two
files with the same one. The server looks the key up among the files it found, so a URL can never name
a path. Selection uses plain links, which keeps the Back button and the keyboard working.

## Where each value comes from

| Value | Source |
| --- | --- |
| Files listed | `artifacts/runs/<folder>/evidence*.json`, one level deep, newest `createdAtUtc` first |
| Commit, uncommitted changes, variant | `subject`. Null for imported evidence |
| Specification version, mapping path | `inputs.specVersion`, `inputs.linksPath` |
| Test count | Results in the TRX report, only if its hash matches `inputs.trxSha256`. Otherwise null, shown as unknown |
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
    int PassedCriteria, int TotalCriteria, Decision Recorded, Decision Current);

public sealed record UnreadableRun(string Path, string Problem);

public sealed record RunList(IReadOnlyList<RunSummary> Runs, IReadOnlyList<UnreadableRun> Unreadable);

public sealed record CriterionText(string Title, string Given, string When, string Then);

public sealed record CriterionView(
    string Id, CriterionText? Text, CriterionStatus Status,
    IReadOnlyList<LinkedTest> Tests, IReadOnlyList<string> UnlistedCases);

public sealed record RunDetail(
    RunSummary Summary, string? TrxPath, IReadOnlyList<CriterionView> Criteria);
```

`Decision`, `EvidenceSource`, `CriterionStatus` and `LinkedTest` are the existing Core types.

## Components

| Component | Parameters | Event |
| --- | --- | --- |
| `RunListView` | `ViewState<RunList> State` | `EventCallback OnRefresh` |
| `RunDetailView` | `ViewState<RunDetail?> State`, `string? SelectedCriterion` | `EventCallback OnRefresh` |

Both are presentational and receive no services. Two routable pages, `RunsPage` and `RunPage`, load the
state and render them. `Ready(null)` means that no run has that key. An unknown `SelectedCriterion`
behaves as none.

## States to cover

| State | Example | Must show |
| --- | --- | --- |
| Loading | | That runs are being checked |
| Empty | No runs and nothing unreadable | The `demo` command that creates runs |
| Failed | Git is not available | The message and a way to retry |
| Not found | Unknown key | A link back to the list |
| Blocked by a failure | Boundary defect | AC-01 failed, expected 201, observed 409 |
| Ready for review | Corrected run | Five of five passed, approval still pending |
| Blocked by a missing link | Same report without the AC-01 link | AC-01 unverified, no linked test |
| Imported | `evaluate` output | Its origin and `evidence-not-bound-to-code` |
| Stale | A file edited after the run | `evidence-stale`, with the recorded decision still visible |
| Unreadable | Evidence with schema version 1 | Path and problem, without hiding the other runs |
| Unavailable text | The criteria changed after the run | The criterion ID and why its text is missing |

Every status has text and an icon. Color only reinforces it.

## Functional rules

- **One snapshot per load.** The tree hash is read once and reused for every run. A check takes about
  0.2 s today, so checking 20 runs one by one would take about 4 s. `EvidenceChecker` needs an overload
  that receives the snapshot.
- **Isolated failures.** Evidence that cannot be parsed or checked goes to `Unreadable`. Only a failure
  to read the repository itself produces `Failed`.
- **Explained failure.** `Failed` says which cause stopped the check, in one sentence and without Git's own
  output, an absolute path, the home folder or an environment value:

  | Cause | Says |
  | --- | --- |
  | Git cannot start | Git is not available, and to install it or fix `PATH` |
  | Git ends with an error | Which Git subcommand and exit code, and to run it in the repository |
  | Git does not answer in time | Which Git subcommand, and to retry |
  | A worktree or clone, or a submodule, is in the tree | That folder, relative to the repository, and what to do |
  | A link leaves the repository | That a path was refused for safety, such as a link that leaves it |
  | Files cannot be read | To check access permissions |

  Anything else keeps the general sentence. List and detail show the same text. The one button that says
  Refresh after a successful load says Retry in `Failed`: there is never a second control.
- **No links out of the repository.** `Repository` must refuse a path that leaves the root through a
  symbolic link. Today it follows it: `evaluate --trx` accepts a link to a file outside. Fix it in
  Workspace before the dashboard reads anything, so the CLI gains the same protection.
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
11. bUnit covers every row in the states table.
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

## Delivery

| PR | Owner | Contents |
| --- | --- | --- |
| A | Claude Code | Symbolic link fix, `src/verdict-trail-web` and `tests/verdict-trail-web-tests` scaffolding, the types above, synthetic examples for every state and minimal unstyled markup |
| B | Codex | Markup, styles and focus behavior of both views, from the commit of PR A |
| C | Claude Code | Run reader, pages and tests against real files, in parallel with B |
| D | Claude Code, then Codex | Integration, then visual and keyboard check in a browser |

PR A creates the `.razor` files. From its merge on they belong to Codex.

### Verification notes for checks 1–11

- Check 1 includes chained links, links in parent directories and loops. Reject an
  escaping hop before following it, including during discovery and tree hashing.
- Checks 2–8 use the same captured tree for the list and the selected detail.
  The history rail may use the same list. Keep distinct mappings identifiable.
- Checks 9–11 cover encoded excerpts, component states, retry and local host
  filtering. Preserve the selected criterion across refresh. The dashboard never
  reads a file path from a route or executes a verification suite.

### Navigation visibility

Run rows show an explicit “Open run” action and criterion links identify their
destination before hover. Keep the entire row as one keyboard stop. Point back
to the list with “All runs”. History entries and criteria use persistent visual
cues. A verdict badge is informational. Refresh, retry and theme controls use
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
- Hovering a selected criterion preserves its status color. The current
  decision badge and the explanatory panel use the same tone, including
  when a failed run also has stale evidence. Keep every supplied reason.
- Tampered or corrupt evidence takes the failure tone even when stale or
  imported. Stale evidence alone remains a warning.
- After View criteria and Tab, Back returns focus to the visible jump link.
  Back from a criterion to the unselected run focuses the run title.
