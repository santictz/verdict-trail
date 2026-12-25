# Skills and agent · Contract

**Status.** Santiago accepted the [proposal](../../docs/m4-1-plan.md#proposal-for-skills-and-agents) on 2026-12-25. Each file stays only
if it is better than doing the work by hand in one real task.

Two skills and one agent for sessions of Claude Code that develop this repository. They are in `.claude/`. The CLI, the
dashboard and CI do not read them, and nothing in `src/` refers to them.

| File | For | Used by |
| --- | --- | --- |
| [`request-review`](../../.claude/skills/request-review/SKILL.md) | One round of review of an exact range, from the diff to the published answer | The session that wrote the change |
| [`judge-change`](../../.claude/skills/judge-change/SKILL.md) | One candidate, from its bundle to the recorded review | A session that did not write the change |
| [`implementer`](../../.claude/agents/implementer.md) | One narrow task inside the allowed paths, from the approved commit to a bundle | A separate session, in another container |

## Rules

- **They are instructions, not protections.** An agent with a terminal can ignore them. `guard`, `attempt`, a person and the required
  checks of `main` stop a wrong change.
- **They add no rule of their own.** Each step points to the contract that has it: [REVIEW.md](../../REVIEW.md#verdict),
  [frozen checks](frozen-checks.md), [attempts](attempts.md), [corrections](corrections.md) and [reviews](reviews.md). If they
  differ, the contract wins and the file is corrected.
- **They approve nothing.** None writes or changes an approval file, writes `RISK-ACCEPTED`, merges, or publishes where Santiago did
  not allow it.
- **The implementer and the judge do not share a computer.** The implementer is the main agent of its session
  (`claude --agent implementer`). It is never a subagent of the judge, and it does not use the [Stop hook](corrections.md#setting-it-up),
  whose setup leaves out the files of the project.
- **There is no reviewer agent.** The [reviewer](reviews.md#the-reviewer) has no tools and, if possible, is another model.
- **An agent that is judged cannot change them.** `.claude/` is in `protected-paths.json`, so no approval can open it.

## Acceptance checks

1. An approval that allows `.claude/` stops `guard` with exit code 2, with the real list of the repository.
2. Every relative link of the three files, and of the other documents, leads to a file and a heading that exist.
3. Each one is used once in a real task. The pull request says what happened, what it left out and if it stays.
