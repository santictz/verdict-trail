# VerdictTrail roadmap

The CLI can already show why a passing suite leaves a requirement unverified.
The dashboard lets a reviewer investigate that decision in Blazor.

| Milestone | Status | What you can verify |
| --- | --- | --- |
| M1 · Reservations demo | Complete | [Run the demo](README.md#run-the-demo) to reproduce the boundary defect, the fix and the missing link. |
| M2 · Evidence checks | Complete | [Inspect the CI workflow](.github/workflows/ci.yml) and [review the blocking reasons](README.md#reasons) for incomplete, stale or inconsistent evidence. |
| [M3 · Blazor review](#m3-blazor-review) | Complete | Compare runs and check whether an approval still applies. |
| [M4 · Agent workflow](#m4-agent-workflow) | Complete | [Replay a recorded session](README.md#replay-a-recorded-session) locally without an AI subscription. |
| [M5 · Public release](#m5-public-release) | Preparation started | Reproduce the demo from a clean checkout and review the release contents. |

## M3 Blazor review

The CLI and dashboard can now share [evidence verification](src/verdict-trail-workspace/EvidenceChecker.cs).
See the [M3 handoff](docs/m3-handoff.md) for what was checked, the known limits and what was not checked.

A reviewer should be able to complete this walkthrough using only the keyboard.

1. Open the failed run. Identify the code revision, specification version, test count and blocking reason.
2. Inspect AC-01. Compare the expected HTTP 201 with the observed 409. Show the test name, evidence source and a sanitized failure excerpt.
3. Compare the corrected run. Highlight the change to AC-01 while keeping the other four passing criteria visible.
4. Remove the AC-01 link in the demo. The same passing report now leaves AC-01 unverified. Approval stays disabled.
5. Restore complete, current evidence. Inspect the independent review and record a human approval. Change the code and show why the previous approval no longer applies.

**Exit criteria.** Cover the review states and approval history with bUnit tests. Verify keyboard navigation in a browser. Pair text with icons so each state is readable without color. Label imported runs with their origin and keep them blocked.

## M4 Agent workflow

Follow the [M4 verification plan](docs/m4-verification.md). Define narrowly scoped tasks for implementation and independent review. Limit correction attempts and preserve the evidence behind each decision. The [decision policy](src/verdict-trail-core/DecisionPolicy.cs) remains deterministic. A person makes the final approval.

**Exit criteria.** Capture a real session that produces a reviewable report. Replay the recording locally without Claude Code or a model connection. Clearly label recorded output during playback.

The [optional M4 motion pilot](docs/m4-motion.md) covers the interactive landing example only. It is independent of the agent workflow exit criteria.

## M5 Public release

The [standalone product page](landing/index.html) is prepared for local review. Publication remains part of M5. See [page criteria](specs/landing/page.md).

The [quick start](README.md#run-the-demo), [animated walkthrough](docs/verdict-trail-demo.gif), [architecture diagram](README.md#how-verification-works), [decision records](docs/decisions.md), [evidence limits](README.md#limits-of-the-evidence) and [license](LICENSE) are already available.

**Exit criteria.** Reproduce all three scenarios from a clean checkout, confirm CI passes on the release candidate, and review the repository history, sample data, public documentation and license before changing visibility.
