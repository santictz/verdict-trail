# M4.1 plan

**Status.** Proposed, 2026-12-25. Santiago asked for M4.1 before [M5](../ROADMAP.md#m5-public-release). Nothing in it is done yet.

M4 closed with its five checks merged. Some things that this repository had announced for M4 were not in its
[verification plan](m4-verification.md), so nobody noticed them until the close. This plan compares what was announced up to M4
with `cb8f877`, and says what M4.1 does with each difference.

## What was announced and what exists

| Announced | Where | Today | In M4.1 |
| --- | --- | --- | --- |
| Five checks and a recorded session | [Verification plan](m4-verification.md) | Merged. What was not checked is in the [handoff](m3-handoff.md#next) | Nothing |
| Narrow tasks for implementation and independent review | [Roadmap](../ROADMAP.md#m4-agent-workflow) | Used once, as text written by hand for the recorded session | Slice 3 |
| Skills and specialized agents | [AGENTS.md](../AGENTS.md#method), since 2026-12-17, without naming any | None | Slice 3 |
| The landing says when the agent workflow is ready | [Page](../landing/index.html), [criteria](../specs/landing/page.md) | Still "Planned · M4" and "How the integration would work" | Slice 1 |
| Visual pilot of the landing | [Pilot](m4-motion.md), optional | Not started | Slice 4 |
| Attempts and reviews in the dashboard, with their own specification | "Outside this slice" of [attempts](../specs/agent-workflow/attempts.md#outside-this-slice), [corrections](../specs/agent-workflow/corrections.md#outside-this-slice) and [reviews](../specs/agent-workflow/reviews.md#outside-this-slice) | No specification. The dashboard says "Independent review: none recorded", which is true | [Decision 2](#decisions-for-santiago) |
| Hooks for other agents, and an orchestrator, with their own specification | [Corrections](../specs/agent-workflow/corrections.md#outside-this-slice) | No specification. `attempt` works without a hook | [Decision 2](#decisions-for-santiago) |

## Texts that are out of date

| Text | Problem |
| --- | --- |
| `landing/index.html`, "Planned · M4" and the three steps in the conditional | The workflow exists |
| `landing/index.html`, "From a private checkout" | The repository is public |
| `specs/landing/page.md`, "planned for M4" | The same as the page |
| `specs/landing/page.md`, "Do not advertise approvals or run comparison as shipped features" | Both shipped in M3 |
| `AGENTS.md`, "Skills and specialized agents arrive in M4" | M4 closed without them |
| `docs/m4-motion.md`, "Deferred until M4" | M4 closed |
| `ROADMAP.md`, M5, "before changing visibility" | The repository is already public. The review that this sentence asks for is still pending, and stays in M5 |
| `specs/agent-workflow/review-verdict.md`, "Proposed" | Its pull request is merged, which is how Santiago accepts it |
| `DESIGN.md`, "Final visual acceptance is pending" | The handoff says that Santiago accepted the integrated page on 2026-12-21 |

The [history](m3-history.md) also has old statements. It keeps them as they were written.

The [public preview](https://verdict-trail-demo.sanfctz.workers.dev/) serves the same page as `main`, so it is out of date too.
Publishing it again needs Santiago's approval.

## Slices

Each one is a pull request that Santiago merges.

1. **Landing and texts.** Change the page criteria first, then the page and the other texts of the table. The page describes
   `guard`, `attempt`, `stop-hook`, `review-packet`, `review-record` and `replay` as they are, with their main limits, and
   links to nothing private. It is checked at 360, 1024 and 1440 px, with a keyboard and without JavaScript.
2. **Control for closed milestones.** Texts that a closed milestone left behind were found in the review of PR #70 and again
   now, so [AGENTS.md](../AGENTS.md#method) asks for a control. A test in CI reads the milestones that the roadmap marks as
   complete, and fails if a current document or the landing still says that something is planned for one of them or arrives
   in it. It must fail with the original texts. It cannot find a stale text that names no milestone, such as "private checkout".
3. **Skills and agents.** Only after Santiago accepts the [proposal](#proposal-for-skills-and-agents). It replaces the last line
   of `AGENTS.md`.
4. **Visual pilot**, if Santiago wants it. It follows [its own plan](m4-motion.md) and is dropped if it does not help.

Slices 1 and 2 go in one pull request if the control stays small, because the control fails until the texts are right.

## Proposal for skills and agents

A skill is a procedure that a session loads when it needs it. An agent is a role with its own instructions and tools. Both would
be files under `.claude/`, only for the development of this repository. The CLI and CI do not depend on them.

| Proposed | What it does | Why |
| --- | --- | --- |
| Skill `request-review` | Prepares the exact range and the files for Neon or Astra, runs the review, publishes the answer unchanged and counts the two rounds of [REVIEW.md](../REVIEW.md#verdict) | It was done by hand in almost every pull request of M4 |
| Skill `judge-change` | Leads one change through approval, `guard`, `attempt`, the packet and the record of the review. It stops where a person decides | The recorded session needed several scripts and notes of its own to do this |
| Agent `implementer` | Receives a narrow task and the allowed paths, commits, and hands in a bundle. It cannot approve, push or judge its own work | It makes repeatable the task that was written by hand for the recorded session |

**No reviewer agent for Claude Code.** The [reviews contract](../specs/agent-workflow/reviews.md#the-reviewer) asks for a reviewer
without tools and, if possible, another model. Neon already does it, and the packet carries its instructions.

Limits to state in the files:

- These are instructions, not protections. What stops a wrong change is `guard`, `attempt`, the required status and a person.
- An `implementer` that runs as a subagent shares the computer with the judge. That does not meet the
  [isolation](../specs/agent-workflow/corrections.md#limits) that the contracts ask for, so a judged change still needs another
  container.
- The hook setup uses `--setting-sources user`. Whether the agent and the skills of the project load that way is not known and is tried first.

**Acceptance.** Each file is used once in a real task, and the pull request says what happened. One that is not better than doing
it by hand is dropped.

## Decisions for Santiago

1. Accept, change or reduce the proposal for skills and agents.
2. Attempts and reviews in the dashboard, hooks for other agents and an orchestrator: leave them after M5 (recommended), and say so
   in the roadmap and in the three contracts, or bring one into M4.1.
3. Do the visual pilot or drop it. Recommended: last, and it does not delay M5.

## Not in M4.1

These stay in the handoff, as known limits or work for later: Windows, a screen reader, Firefox, a real phone and forced colors on
Windows, the test that failed once when it deleted its folder, and the default time limit of `review-record` without a test. No
recorded session has a correction, and `stop-hook` was not tried with a real model.

## Exit criteria

- Every row of the two tables is done, or has a decision by Santiago written in the repository.
- The control of slice 2 passes, and was shown to fail with the original texts.
- `bash scripts/check.sh` passes on the last code commit, and each pull request has its verdict.
- The roadmap has M4.1 as complete, and the handoff points to M5.
