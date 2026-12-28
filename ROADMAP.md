# VerdictTrail roadmap

The CLI can already show why a passing suite leaves a requirement unverified.
The dashboard lets a reviewer investigate that decision in Blazor.

| Milestone | Status | What you can verify |
| --- | --- | --- |
| M1 · Reservations demo | Complete | [Run the demo](README.md#run-the-demo) to reproduce the boundary defect, the fix and the missing link. |
| M2 · Evidence checks | Complete | [Inspect the CI workflow](.github/workflows/ci.yml) and [review the blocking reasons](README.md#reasons) for incomplete, stale or inconsistent evidence. |
| [M3 · Blazor review](#m3-blazor-review) | Complete | Compare runs and check whether an approval still applies. |
| [M4 · Agent workflow](#m4-agent-workflow) | Complete | [Replay a recorded session](README.md#replay-a-recorded-session) locally without an AI subscription. |
| [M4.1 · Loose ends of M4](docs/m4-1-plan.md) | Complete | Read what M4 announced and did not do, and what Santiago decided about each item. |
| [M5 · Public release](#m5-public-release) | In progress | Install the tool in another .NET repository, and see that a changed test cannot hide a defect. |

## M3 Blazor review

The CLI and dashboard can now share [evidence verification](src/verdict-trail-workspace/EvidenceChecker.cs).
See the [M3 history](docs/m3-history.md#close-of-m3) for what was checked, and the [handoff](docs/m3-handoff.md#open) for what is still open.

A reviewer should be able to complete this walkthrough using only the keyboard.

1. Open the failed run. Identify the code revision, specification version, test count and blocking reason.
2. Inspect AC-01. Compare the expected HTTP 201 with the observed 409. Show the test name, evidence source and a sanitized failure excerpt.
3. Compare the corrected run. Highlight the change to AC-01 while keeping the other four passing criteria visible.
4. Remove the AC-01 link in the demo. The same passing report now leaves AC-01 unverified. Approval stays disabled.
5. Restore complete, current evidence. Record a human approval. Change the code and show why the previous approval no longer applies.

**Exit criteria.** Cover the review states and approval history with bUnit tests. Verify keyboard navigation in a browser. Pair text with icons so each state is readable without color. Label imported runs with their origin and keep them blocked.

## M4 Agent workflow

Follow the [M4 verification plan](docs/m4-verification.md). Define narrowly scoped tasks for implementation and independent review. Limit correction attempts and preserve the evidence behind each decision. The [decision policy](src/verdict-trail-core/DecisionPolicy.cs) remains deterministic. A person makes the final approval.

**Exit criteria.** Capture a real session that produces a reviewable report. Replay the recording locally without Claude Code or a model connection. Clearly label recorded output during playback.

## M5 Public release

On 2026-12-25 Santiago decided that M5 also solves two limits before the launch: a test changed to accept a defect goes unnoticed in
`verify`, and the tool only ran xUnit v3 on Microsoft.Testing.Platform. Each slice has its own specification, in this order:

1. **Approved checks.** `verify` compares with an approved revision and runs its tests on the new code.
   [Contract](specs/agent-workflow/approved-checks.md), implemented.
2. **Other test frameworks.** NUnit, MSTest, xUnit v2 and TUnit.
   [Contract](specs/verify/test-frameworks.md), implemented.
3. **A NuGet tool** with the dashboard, installed with `dotnet tool install`. Published on [nuget.org](https://www.nuget.org/packages/verdict-trail) on 2026-12-28. Santiago approves each version.
   [Contract](specs/verify/nuget-tool.md), accepted on 2026-12-26.
4. **Weak tests.** Find approved tests that would not notice a defect.
   [Contract](specs/verify/weak-tests.md), accepted.
5. **`guard` and `attempt` in other repositories.** [Contract](specs/agent-workflow/portable-judge.md), implemented.
6. **The user guide and the launch**, below. The [guide](docs/user-guide.md) is written and the package is published. The landing is open since 2026-12-28.

The [standalone product page](landing/index.html) is at [verdict-trail.santiagocortez.com.ar](https://verdict-trail.santiagocortez.com.ar/), and search engines can list it. See [page criteria](specs/landing/page.md).

The [quick start](README.md#run-the-demo), [animated walkthrough](docs/verdict-trail-demo.gif), [architecture diagram](README.md#how-verification-works), [decision records](docs/decisions.md), [evidence limits](README.md#limits-of-the-evidence) and [license](LICENSE) are already available.

The [user guide](docs/user-guide.md) is in `docs/`, reviewed with the code and without a separate wiki: what VerdictTrail is, how to install it, how to link your criteria to your tests, how to read a result, and frequent questions. One part is only about working with agents and AI: how to connect a coding agent, which checks it has to pass, how an independent review is recorded, and what the tool does not protect against. Santiago asked for it on 2026-12-25.

**Exit criteria.** Use the installed tool in a repository that is not this one, with a suite that is not xUnit v3. Reproduce all three scenarios from a clean checkout, confirm CI passes on the release candidate, and review what changed in the repository history, sample data, public documentation and license since the [review of 2026-12-25](docs/public-review.md). The repository is already public.

The [README](README.md) has the version on nuget.org next to CI.

## After M5

Ideas without a date. Each one needs its own specification.

- Show attempts and independent reviews in the dashboard. It says "none recorded" because it does not read them.
- Hooks for other agents, and an orchestrator in the tool.
- More recorded sessions, a command that records them, a video, and playback in the dashboard or on the landing.
