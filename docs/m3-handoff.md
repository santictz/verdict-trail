# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md) · [History](m3-history.md)

## Current state

As of 2026-12-21, main at `5e80a91`. The six steps of M3 are merged. PR #36 specifies
[navigation A](#run-navigation-a), which is not implemented.

| Step | Pull requests |
| --- | --- |
| Contracts, comparison and its integration | #26, #27, #28 |
| Origin check and decision store | #29 |
| Decision panel | #31 |
| Decisions recorded from the run page | #32 |
| Visual review of step 6: feedback spacing and favicon | #33 |
| Focus race in a decision test | #34 |

Santiago accepted the integrated page on 2026-12-21. Codex then checked it at 360, 1024 and 1440 px in both themes,
in Chromium and WebKit. The last recorded `bash scripts/check.sh`, in PR #34, passed 344 tests with no skips and
3 of 3 demo scenarios.

## Next

| Owner | Work |
| --- | --- |
| Santiago | Give the go-ahead to implement [navigation A](#run-navigation-a). After it ships, decide whether M3 is complete. The [roadmap](../ROADMAP.md) still says "In progress" |
| Claude Code | After the go-ahead, the contract commit of navigation A. After M3 closes, the [M4 verification plan](m4-verification.md) |
| Codex | From that commit, the visual work of navigation A. It is the pass Santiago asked for to make the data easier to read, and it replaces the sidebar |

## Run navigation A

Santiago selected **A · Header** on `35e03bf` (main after PR #33, step 6 complete). Visual refinements and final visual
acceptance remain open. [DESIGN.md](../DESIGN.md) now shows A. The current viewer still uses the rail.

**Next owner · Santiago**, to give the go-ahead for the implementation. He approved the six decisions below on
2026-12-21. The [brief](design/run-navigation/claude-code.md) is done as documentation only: no code, test, style or
prototype changed. See the [study](design/run-navigation/README.md) and its
[local prototype](design/run-navigation/index.html). B is retained for reference. The study uses synthetic data.
Its measurements do not describe the integrated dashboard.

### Ownership exception

On 2026-12-21 Santiago gave the go-ahead and, **for navigation A only**, assigned all of its development to
Claude Code, including the visual work that [AGENTS.md](../AGENTS.md) gives to Codex. Codex reviews the finished pull
requests independently. The usual ownership applies again after navigation A.

| Pull request | Branch | Contents |
| --- | --- | --- |
| 1 | `claude/m3-nav-a-contracts` | Types, synthetic examples, labels, causes, filters and pages. No screen changes |
| 2 | `claude/m3-nav-a-screens` | Shared header, run list, run detail and comparison screens |
| 3 | `claude/m3-nav-a-behavior` | Focus, history, late results, regression checks and the review handoff |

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

- Treat the [synthetic captures](../DESIGN.md) as layout references. Exact sizes and spacing remain provisional.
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

On 2026-12-21: `git diff --check` is clean. A script resolved the relative links and anchors in the three specs, this
handoff, the study and the brief. The contract was compared by reading with the current components, reader, decision
policy and evidence checker.

Codex captured the synthetic prototype in Chrome at 1440 px (list and run), 1024 px (dark selected criterion)
and 360 px (run). Each document fit its viewport width.

**Not run for this PR:** `scripts/check.sh`, `scripts/check-dashboard.sh`, Blazor or a screen reader.
The signatures were not compiled. Focus after Back and chained jumps is a requirement, not something tested in Blazor.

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
