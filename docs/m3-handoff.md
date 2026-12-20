# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md)

## First slice ready for independent review

Santiago assigned the first read-only slice to Codex. PRs #14–18 are merged.
Claude Code (Opus) should perform one in-depth review on updated `main` and
report findings to Santiago with severity, reproduction steps and file locations.
Santiago retains visual acceptance. Start with review before making changes.

**Outcome, 2026-12-20.** The review is done. `fix/m3-review-findings` covers rewritten
results in imported or stale evidence, focus after loading, personal paths, line breaks in
excerpts, theme continuity and the untested limits. Still open, in order of owner:

- Sonnet: a nested worktree stops every check, the dashboard hides the Git message behind
  `Failed`, and `Kestrel__Endpoints__*` settings can widen the loopback binding.
- Opus: contracts for comparison, missing-link simulation and decision history.

**Viewer follow-up on f74fc68.** Codex integrated the narrow layout and status
fixes from the visual audit. Back from the criteria fragment focuses the jump
link. Returning to an unselected run focuses its title. Corruption takes
precedence over stale or imported warnings. Keep the single list button
across loading, failure and recovery.

**Visual acceptance, 2026-12-20.** Santiago accepted the read-only M3 viewer
at `a1c45b2` on `codex/m3-viewer-polish`. The Sonnet and Opus items above
remain open.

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

The shipped scope is read-only. Comparison, missing-link simulation and decision
history remain separate synthetic prototypes. Do not port their fixtures or
session state into the viewer. Agree on their contracts before the next slice.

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
