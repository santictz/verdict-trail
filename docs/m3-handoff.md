# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md)

**Baseline.** PR #8 extracted [Workspace](../src/verdict-trail-workspace/EvidenceChecker.cs).
The shared checker is available. The dashboard is still pending.

**Visual direction.** Santiago approved the [second-round dashboard and Switchback mark](../DESIGN.md).
Use the linked captures for PR B. Visual acceptance of the integrated UI remains open.

## Resume here

1. **Opus** — Done. The [run review contract](../specs/dashboard/run-review.md) defines the read
   model, events, value sources, states and acceptance checks of the first slice.
2. **Sonnet** — Start with PR A in the approved contract. Address symbolic links, scaffold the web and test projects, then add contracts, minimal markup and synthetic examples. Include
   loading, empty, error and populated states. Share the commit and paths with Codex.
3. **Parallel work** — Codex applies the approved design to the run list and criterion detail
   using the synthetic examples from PR A. Sonnet implements the read path and bUnit coverage. Keep verdicts
   from Workspace distinct from any later human approval.
4. **Integration** — Sonnet connects the real state and callbacks. Codex checks keyboard use,
   focus, narrow screens, contrast and long failure messages. Both report results to Santiago.
5. **Following slices** — Compare runs, demonstrate a missing link, then add approval
   history. Repeat the same handoff for each slice.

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
