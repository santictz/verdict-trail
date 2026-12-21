# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md) · [History](m3-history.md)

## Current state

As of 2026-12-21, main at `6185297`. The six steps of M3 are merged. No M3 branch is waiting for review.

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
| Santiago | Decide whether M3 is complete. The [roadmap](../ROADMAP.md) still says "In progress" |
| Codex | Before the MVP, a separate pass to make the data and the sidebar easier to read, as Santiago asked |
| Claude Code | After M3 closes, the [M4 verification plan](m4-verification.md) |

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
