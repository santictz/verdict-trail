# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md)

## Next · Run navigation A, decisions approved

Santiago selected **A · Header** on `35e03bf` (main after PR #33, step 6 complete).
This supersedes the earlier next-step notes below. Visual refinements and final visual
acceptance remain open. The current implementation and DESIGN.md still describe the rail.

**Next owner · Santiago**, to give the go-ahead for the implementation. He approved the six decisions below on
2026-12-21. The [brief](design/run-navigation/claude-code.md) is done as documentation only: no code, test, style or
prototype changed. See the [study](design/run-navigation/README.md) and its
[local prototype](design/run-navigation/index.html). B is retained for reference. The study uses synthetic data.
Its measurements do not describe the integrated dashboard.

### Selected direction

- One header, no history rail. Search runs in the list. Keep a single All runs return
  from detail. Restore list state and focus by evidence key.
- Collapse unreadable files into one counted disclosure. Make each run a single link
  with a readable name, ID, mapping, current verdict and primary cause when blocked.
- Show the tool verdict and direct access to Human decision early. Use the unselected
  space for criteria and the decision. Preserve selected evidence, comparison and keyboard access.
  Keep tool readiness, human decisions and independent review separate.

### Proposed contract

Base `6185297` (PR #34). Branch `claude/m3-run-navigation-contract`. The contract was written on `35e03bf`. The commit
between them only changes `DecisionPageTests.cs`.

| Document | Change |
| --- | --- |
| [Run review](../specs/dashboard/run-review.md#proposed-a--navigation-contract) | Checks 19–23, components and state, list, labels, causes, URL and focus, synthetic cases and planned tests |
| [Human decisions](../specs/dashboard/decisions.md#on-the-run-page) | Panel position, draft and late result rules, heading focus and check 18 |
| [Comparison](../specs/dashboard/comparison.md#keyboard) | Only the position of Refresh and of the Compare link. The rest is unchanged |

New text is marked **Proposed A**. Checks 1–18, Decisions 1–17 and Comparison 1–11 keep their numbers and wording.
ADR-006, the recheck before approving, the insert-only history and "Independent review: none recorded" do not change.

### Decisions approved by Santiago for navigation A

All six approved as recommended on 2026-12-21. The specs mark each affected rule with its number.

| | Question | Approved | Not chosen |
| --- | --- | --- | --- |
| Nav 1 | What names a run? Real evidence says `production` and `demo-fault:inclusive-end`. The study shows "Corrected" and "Faulty", which no file contains | The recorded variant, verbatim | Friendly names. They need a rule for each variant and tie the viewer to the demo |
| Nav 2 | Which cause goes first? | The study's order, with timeout and no tests before unverified criteria, because they cause them | The study's order as it is |
| Nav 3 | Where is Refresh? | In the shared header on all four screens, as in prototype A. It also moves in the comparison | In each screen, as today. The header then differs from A |
| Nav 4 | List defaults | 12 per page. Filters last for the visit and are not in the URL. Verdict counts ignore the other filters | Filters in the URL survive a reload, but a search can contain a path |
| Nav 5 | What happens to an unsent reason when leaving the run, also to compare? | It is lost without a warning, as today | Keep it for the visit, by evidence key |
| Nav 6 | Do the comparison screens use the new titles? | Not in this change. They keep run IDs, so a run has another name there | Use the same titles, with a change to the comparison contract |

### For Codex, after the go-ahead

- Align DESIGN.md with A: the opening, the rail colors and mark, the layout bullets and the captures. It still describes
  the rail and was not touched. Exact sizes, spacing and the study's screenshot positions are provisional.
- The source order in a run is selected evidence, human decision, criteria, evidence files. Place columns with CSS only.
  Moving the `Decisions` slot in the markup creates a new panel and loses the draft.
- Titles can be as long as `demo-fault:inclusive-end · 14:32:09 · links`. Check them at 360 px.
- The panel heading takes the ID `human-decision` and `tabindex="-1"`. Keep a gap between "Decision saved." and the
  alert below it.

### Order of work, after the go-ahead

1. Claude Code: types, synthetic examples and minimal markup in one contract commit.
2. Codex: markup, styles and presentation from that commit. In parallel, Claude Code: list state, labels, causes,
   anchors and tests, starting with `(red)` commits.
3. Claude Code integrates. Codex checks both themes at 360, 1024 and 1440 px. Santiago accepts and merges, before M4.

### Checks on this documentation

On 2026-12-21: `git diff --check` is clean. A script resolved the 64 relative links and anchors in the three specs, this
handoff, the study and the brief. The contract was compared by reading with the current components, reader, decision
policy and evidence checker.

**Not run:** `scripts/check.sh`, `scripts/check-dashboard.sh`, the browser and a screen reader, because no code changed.
The signatures were not compiled. Focus after Back and chained jumps is a requirement, not something tested in Blazor.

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

- Record the contract commit, example paths, changed components and outstanding questions.
- Verify repository boundaries, including symbolic links, before exposing file selection.
- Run `bash scripts/check.sh` for functional changes. Confirm all three demo outcomes.
  Record skipped checks and reasons. Keep screenshots free of personal paths and data.
- Defer agent tooling to M4 and publication to M5.
