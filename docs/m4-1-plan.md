# M4.1 plan

**Status.** Accepted by Santiago on 2026-12-25, with every [recommended option](#decisions-for-santiago). Santiago asked for M4.1 before
[M5](../ROADMAP.md#m5-public-release). The [review of slice 1](public-review.md) is recorded, slice 2 corrected the
texts below, and slice 3 added the [skills and the agent](../specs/agent-workflow/roles.md). M4.1 is complete.

M4 closed with its five checks merged. Some things that this repository had announced for M4 were not in its
[verification plan](m4-verification.md), so nobody noticed them until the close. This plan compares what was announced up to M4
with `cb8f877`, and says what M4.1 does with each difference.

## What was announced and what exists

"Today" is `cb8f877`, before M4.1.

| Announced | Where | Today | In M4.1 |
| --- | --- | --- | --- |
| Five checks and a recorded session | [Verification plan](m4-verification.md) | Merged, with the [gaps](#known-gaps) below | Nothing |
| Narrow tasks for implementation and independent review | [Roadmap](../ROADMAP.md#m4-agent-workflow) | `review-packet` writes the task of the reviewer. The one of the implementer was written by hand for the recorded session | Slice 3 |
| Skills and specialized agents | [AGENTS.md](../AGENTS.md#method), since 2026-12-17, without naming any | None | Slice 3 |
| The landing says when the agent workflow is ready | [Page](../landing/index.html), [criteria](../specs/landing/page.md) | Still "Planned · M4" | Slice 2 |
| Visual pilot of the landing | [Pilot](m4-motion.md), optional | Not started | [Decision 5](#decisions-for-santiago): after M5 |
| "Inspect the independent review" in the dashboard | Step 5 of the [M3 walkthrough](../ROADMAP.md#m3-blazor-review), [DESIGN.md](../DESIGN.md), and "Outside this slice" of [attempts](../specs/agent-workflow/attempts.md#outside-this-slice), [corrections](../specs/agent-workflow/corrections.md#outside-this-slice) and [reviews](../specs/agent-workflow/reviews.md#outside-this-slice) | M3 is marked complete, but that part of the step cannot be done. Reviews are saved with their attempts, and the dashboard says "none recorded" because it does not read them | [Decision 2](#decisions-for-santiago) |
| Hooks for other agents, and an orchestrator in the tool | [Corrections](../specs/agent-workflow/corrections.md#outside-this-slice) | No specification. `attempt` works without a hook | [Decision 3](#decisions-for-santiago) |
| Playback in the dashboard or on the landing, a command that records, a video, more sessions | [Recorded session](../specs/agent-workflow/recorded-session.md#outside-this-slice), [ADR-012](decisions.md) | None. ADR-012 says that the dashboard "can come later" | [Decision 3](#decisions-for-santiago) |
| Start a reviewer from the tool | [Reviews](../specs/agent-workflow/reviews.md#outside-this-slice) | [ADR-011](decisions.md) rejects it | Slice 2 corrects the contract |
| Review of the history, sample data, documentation and license "before changing visibility" | [Roadmap](../ROADMAP.md#m5-public-release), M5 | The repository is already public, and no document records that review | Slice 1 |

## Texts that are out of date

| Text | Problem |
| --- | --- |
| `landing/index.html`: "Planned · M4", the three steps in the conditional, and "Available today" | The workflow exists |
| `landing/index.html`: "Read only" and the side list of runs | The dashboard records decisions since M3, and navigation A removed that list |
| `landing/index.html`: "From a private checkout" | The repository is public |
| `specs/landing/page.md`: "planned for M4", and "Do not advertise approvals or run comparison as shipped features" | All of them shipped |
| `AGENTS.md`: skills "arrive in M4", "future projects" for the dashboard, and no boundary for `VerdictTrail.Web` | M4 closed without the first, and the dashboard exists |
| `CLAUDE.md`: start with the M3 delivery table | M3 is complete |
| `docs/m4-motion.md` and `ROADMAP.md`: the pilot belongs to M4 | It closed |
| `ROADMAP.md`: "before changing visibility", and the page only "prepared for local review" | The repository and a preview of the page are public |
| `README.md`: "Only" `guard` and `attempt` accept files outside the repository, and the list of exit codes | `stop-hook`, `review-packet` and `review-record` are missing |
| `specs/agent-workflow/frozen-checks.md`: the command with `dotnet run --no-build` | [Attempts](../specs/agent-workflow/attempts.md#why) showed that it can run commands from a folder above the judge. The README already uses the `.dll` |
| `specs/agent-workflow/frozen-checks.md`: "Until then" and the change of the tests that "goes to `main`" | Both are merged |
| "Outside this slice" of the contracts of frozen checks, attempts, corrections and reviews | They list as future what later checks of M4 did |
| `specs/agent-workflow/review-verdict.md` and ADR-010: "Proposed" | Its pull request is merged, which is how Santiago accepts it |
| `DESIGN.md` and `specs/dashboard/run-review.md`: visual acceptance is pending or open | The [history](m3-history.md#earlier-decision-not-saved) says that Santiago accepted navigation A on 2026-12-21. Santiago confirmed it by accepting this plan |
| `DESIGN.md`: "Comparison keeps run IDs" | Santiago changed it in [Nav 6](m3-history.md#decisions-approved-by-santiago-for-navigation-a) |
| `DESIGN.md`: "none recorded" until "the product supplies an actual review" | `review-record` saves reviews since M4. The dashboard does not read them |
| `docs/m3-handoff.md`, "Next": it quotes the texts of M4 above | They will be corrected, and the control would find the quotes |
| `specs/dashboard/run-review.md`: "Later slices", the overload that `EvidenceChecker` "needs" and the link out of the repository that is followed "today" | All done before M3 closed |
| `docs/m3-handoff.md`: long records of merged work, and "Merge in this order" | Its own checklist sends them to the [history](m3-history.md), which keeps old statements as they were written |

On 2026-12-25 the [public preview](https://verdict-trail-demo.sanfctz.workers.dev/) served the same HTML as `main`, so it is out of
date too. Publishing it again needs Santiago's approval.

## Slices

Each one is a pull request that Santiago merges, also slice 1, whose only change is its record.

1. **Review of what is already public.** Read the whole history, the sample data, the public documents and the license for private
   data, secrets and material that is not ours. `docs/public-review.md` records the commit, what was read and how, and the result.
   A finding with private data goes only to Santiago and not to that file, because the file is public. M5 repeats the review only
   for what changed later.
2. **Texts and their control.** In one pull request, in this order:
   - The control, in a commit that fails. The review of PR #70 found texts that a closed milestone had left behind, and now
     there are more, so [AGENTS.md](../AGENTS.md#method) asks for one. A test in CI reads the milestones that the roadmap marks
     as complete, and fails if a document says that something is planned for one of them, arrives in it or waits for it. It
     reads the documents in the root, `docs/`, `specs/` and the landing. It leaves out the history, the design studies, the
     recordings and this plan, which quote old texts. It cannot find a stale text that names no milestone.
   - The page criteria, and then the page. It describes the commands of the agent workflow as they are, with their main limits. It
     keeps `noindex` and has no link to GitHub, as its test asks: both change in M5.
   - The rest of the table. The roadmap gets a row for M4.1, step 5 of the M3 walkthrough stops asking for the independent
     review, and the ideas of [decisions 2, 3 and 5](#decisions-for-santiago) go in a list for after M5. Also, the last line of `AGENTS.md` says
     what Santiago decided about skills and agents.
3. **Skills and agents**, as in the accepted [proposal](#proposal-for-skills-and-agents). First their contract in
   `specs/agent-workflow/`, with `.claude/` in `protected-paths.json`, and then the files and the last line of `AGENTS.md`.

The [visual pilot](m4-motion.md) is not a slice: it waits until after M5.

## Proposal for skills and agents

A skill is a procedure that a session loads when it needs it. An agent is a role with its own instructions and tools. Both are
files under `.claude/`, only for the development of this repository. The CLI and CI do not depend on them.

| Proposed | What it does | Why |
| --- | --- | --- |
| Skill `request-review` | Asks for a review of an exact range and publishes the answer | It was done by hand in almost every pull request of M4 |
| Skill `judge-change` | Leads one change through `guard`, `attempt`, the packet and the record of the review, and stops where a person decides | The recorded session needed its own scripts and notes for this |
| Agent `implementer` | Receives a narrow task and the allowed paths, commits, and hands in a bundle | It makes the task of the recorded session repeatable |

Rules for each one:

- **`request-review`** follows [REVIEW.md](../REVIEW.md#verdict): Astra or Neon by [ownership](../AGENTS.md#ownership) unless Santiago
  chooses, a pushed commit, the complete diff from Git and not a selection, a read-only reviewer, the whole answer, two rounds
  at most, no round for documentation after a `PASS`, and `Not reviewed: X..Y` when something is left. It publishes only in a
  pull request that Santiago allowed to open, and never writes `RISK-ACCEPTED`.
- **`judge-change`** needs an approval file that already exists. It never writes or changes it, and it does not start the
  implementer. It is a checklist over the commands, not the orchestrator of the table above, which would be part of the tool.
- **`implementer`** runs as the main agent of a session in another container, without the Stop hook. The judge starts the
  attempt, as in the recorded session. It never runs as a subagent of the judge, because they would share the computer, nor
  with the hook, whose [setup](../specs/agent-workflow/corrections.md#setting-it-up) leaves out the settings of the project for safety.

**No reviewer agent for Claude Code.** The [reviews contract](../specs/agent-workflow/reviews.md#the-reviewer) asks for a reviewer
without tools and, if possible, another model. Neon already does it, and the packet carries its instructions.

**These are instructions, not protections.** An agent with a terminal can ignore them. What stops a wrong change is `guard`,
`attempt`, a person, and the checks `verify` and `review-verdict`, which `main` requires (seen on GitHub on 2026-12-25).

**Acceptance.** Each file is used once in a real task, and the pull request says what happened. One that is not better than doing
it by hand is dropped.

## Known gaps

M4.1 closes only the first one, by [decision 4](#decisions-for-santiago). The [handoff](m3-handoff.md#open) has the rest.

- **Merged without a review**, and without a record that Santiago accepted the risk: the fixes to the reviews of PR #47, #48 and #50.
- **Merged without a review, with the risk accepted:** the last fix of `guard`, only for Windows, and `31ca0e5..284f59f` in the
  contract of the recorded session.
- **The recorded session** has no correction, used no hook, and nothing prevented its reviewer from using tools or the network.
  `stop-hook` was not tried with a real model.
- **Not checked:** the agent workflow on Windows, a screen reader, most of the dashboard in Firefox, a real phone, forced colors on
  Windows, and a computer that stops in the middle of a write.
- **Known, not fixed:** the test that failed once when it deleted its folder, `verdict-trail-visual.js` not waiting for the colors
  of the theme, the comparison not following late results, and no test for the default time limit of `review-record`.

## Decisions for Santiago

On 2026-12-25 Santiago accepted the proposal of point 1 as it is, and the recommended option of points 2 to 5. The visual pilot waits
until after M5.

1. Accept, change or reduce the proposal for skills and agents.
2. The independent review in the dashboard. Recommended: after M5, with its own specification, and correct step 5 of the M3
   walkthrough now so that it does not promise it. The other option is a slice of M4.1. It is larger than the rest, because the
   attempts are saved outside the repository and the dashboard only reads inside it.
3. Hooks for other agents, an orchestrator, a command that records, playback outside the CLI, a video and more recordings. Recommended: list them in the roadmap as
   ideas after M5, without a date.
4. The unreviewed fixes of PR #47, #48 and #50. Recommended: one review by Neon of only those ranges, before M4.1 closes. The
   other option is to accept the risk in writing.
5. The visual pilot. Recommended: leave it for after M5 or drop it.

## Exit criteria

- Every text of the second table is corrected. Every row of the first one is done, or has a decision by Santiago written in the
  repository.
- The review of slice 1 is recorded, and Santiago decided on each finding.
- The fixes of PR #47, #48 and #50 have a review, or Santiago accepted their risk.
- The control passes, and was shown to fail with the original texts.
- The landing was checked at 360, 1024 and 1440 px, with a keyboard, without JavaScript and with reduced motion, and Santiago
  accepted how it looks.
- Each skill and agent met its acceptance or was dropped.
- CI is green on the last commit of each pull request, with a `PASS` or a risk that Santiago accepted.
- The roadmap and this plan say that M4.1 is complete, and the handoff points to M5.
