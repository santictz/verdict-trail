# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md)

## First slice ready for independent review

Santiago assigned A, B and C to Codex for this pass. Claude Code owns the next
in-depth review. Santiago retains visual acceptance and merge. Review the complete
branch `codex/m3-preview` against `4b3a2f3` (design PR #14, based on `32161ac`).
The common contract is `f4c8005`. B and C branched from it. Review the combined
candidate, including the final integration fixes, before considering delivery.

### Review order

1. #14 establishes the approved design. #15 adds path checks, host and contract coverage.
2. #16 adds the views. #17 combines them with the reader. #18 is the integrated tip.
   Review the full diff with `git diff 4b3a2f3...origin/codex/m3-preview`. Preserve
   merge ancestry and retarget dependent PRs as their bases land.
3. Verify Open run, View criterion, All runs, the mobile criteria jump and the
   history rail with keyboard and touch. Status badges must remain informational.
4. The standalone landing page is a separate design review. It does not replace
   the local run list, expose evidence, or change the M5 publication decision.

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
