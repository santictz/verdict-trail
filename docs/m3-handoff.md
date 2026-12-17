# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md)

**Baseline.** PR #8 extracted [Workspace](../src/SpecProof.Workspace/EvidenceChecker.cs).
The shared checker is available. The dashboard and its contracts are still pending.

## Resume here

1. **Opus** — Draft the first slice in the specification. Define the read model and events
   for selecting a failed run and inspecting AC-01. Identify the source of each displayed
   value, including the test count and sanitized failure excerpt. Confirm open decisions
   with Santiago before implementing them.
2. **Sonnet** — Supply the agreed contracts and synthetic examples in a small PR. Include
   loading, empty, error and populated states. Share the commit and paths with Codex.
3. **Parallel work** — Codex prototypes the run list and criterion detail using those examples
   and gets visual feedback. Sonnet implements the read path and bUnit coverage. Keep verdicts
   from Workspace distinct from any later human approval.
4. **Integration** — Sonnet connects the real state and callbacks. Codex checks keyboard use,
   focus, narrow screens, contrast and long failure messages. Both report results to Santiago.
5. **Following slices** — Compare runs, demonstrate a missing link, then add independent
   review and approval history. Repeat the same handoff for each slice.

## Cases to preserve

| Example | Expected presentation |
| --- | --- |
| Boundary defect | AC-01 failed, HTTP 201 expected and 409 observed, review blocked |
| Corrected run | All five criteria passed, ready for human review |
| Same passing report without the AC-01 link | AC-01 unverified, review blocked |
| Imported or stale evidence | Explain the blocking reason and disable approval |

Before approval work, decide how to identify the exact evidence being approved. The
[demo](../src/SpecProof.Cli/DemoCommand.cs) reuses a run ID for two mappings with different
verdicts. A run ID alone cannot distinguish them. Recheck current evidence before accepting
an approval and retain prior decisions as history.

## Handoff checklist

- Record the contract commit, example paths, changed components and outstanding questions.
- Verify repository boundaries, including symbolic links, before exposing file selection.
- Run relevant tests and the [demo](../README.md#run-the-demo) for functional changes.
  Record skipped checks and reasons. Keep screenshots free of personal paths and data.
- Defer agent tooling to M4 and publication to M5.
