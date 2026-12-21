# Claude Code · Specify dashboard navigation A

Work in the VerdictTrail checkout containing this brief and the local study.
Report the current revision and any drift from `35e03bf` (PR #33). Read AGENTS.md,
CLAUDE.md, docs/m3-handoff.md, DESIGN.md, ADR-006, the three dashboard specs
and docs/design/run-navigation/README.md. Inspect the current components and contracts
before proposing changes. Communicate with Santiago in Spanish. Write repository documents in English.

Santiago chose A, the header without a history rail. Visual refinement is pending.
Your assignment ends with a **written specification and component contract**.

## Allowed edits

- Update specs/dashboard/run-review.md and specs/dashboard/decisions.md.
- Reconcile specs/dashboard/comparison.md only if shared navigation requirements conflict.
  Preserve comparison behavior and scope.
- Update docs/m3-handoff.md with the proposed contract, unresolved choices, checks and next owner.
  Record the pending DESIGN.md alignment for Codex. Leave visual guidance and prototypes untouched.

## Contract checklist

1. Reconcile existing rail, return-link and panel-placement clauses in place. Preserve
   existing acceptance IDs and add numbered, testable scenarios. Use the study's proposed
   Run review 19–23 and Decisions 18 as starting points. Keep implemented and proposed behavior distinct.
2. Document parameters, callbacks, state ownership and example values for RunWorkspace,
   RunListView, RunDetailView and DecisionPanel. Include the responsibilities of the host,
   RunBrowser and RunScreen. Put proposed signatures in Markdown only. Identify what can
   be removed or reused. Preserve one repository snapshot per check and one history read per run check.
3. Specify newest-first ordering and ties, search fields, verdict and reason filters,
   counts and pagination across the full snapshot. Cover refresh, retry, no matches,
   a vanished return key, direct entry and browser Back. Avoid paths in routes.
   Use RunSummary. Ready reflects Current. Do not query human history for list rows.
4. Define readable labels, imported and null fallbacks, shared IDs, mapping collisions
   and evidence-key identity. Specify primary cause selection for presentation, secondary
   counts, stable ties and unknown codes. Preserve every supplied code, Recorded and Current,
   and existing tone precedence. Mark proposed priority and defaults for Santiago's review.
   No verdict computation in markup. Do not infer a missing link from Unverified.
5. Specify focus and URL transitions for one Tab stop per row, Open run, All runs,
   criteria, Human decision, chained jumps, comparison, Swap, Back and same-run refresh.
   Cover a selected criterion, an unknown criterion and no selection. Preserve drafts
   and one mounted panel for the same key, isolate late results and clear drafts on key change.
   Cover unavailable history, saved plus failed refresh, blocked approval and permitted rejection.
   Keep ADR-006, server recheck, append-only decisions and independent review unchanged.
6. Describe synthetic acceptance cases for 0, 3 and 69 runs, 0 and 13 unreadable files,
   66 blocked, repeated IDs, row 41, multiple reasons, stale approval and imported evidence.
   Include both themes at 360, 1024 and 1440 px. Keep pixel targets provisional.
   Document future test coverage by criterion without adding executable tests.

## Stop condition

Review the documentation diff, links and cross-references. Run git diff --check.
Report changed files, contract deltas, outstanding decisions, checks run and skipped,
and the next owners. Stop for Santiago's review. Do not implement, scaffold, modify
source or tests, start M4, invoke other agents, commit, push, open a PR or publish.
