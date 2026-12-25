# M4 verification plan

M4 followed this plan and closed on 2026-12-25. The CLI remains usable without an agent,
a provider account or a network connection once dependencies are installed.

## Acceptance checks

1. **Freeze the agreed checks.** After the failing test reproduces the approved defect,
   record the human-approved revision of the criteria, links, acceptance tests and
   verification code (including CI and scripts). Compare against that trusted revision
   outside the implementation agent's writable checkout. Include deletions, renames
   and newly added files in protected paths. A changed or unavailable baseline pauses
   the workflow until a person reviews it. A fresh tree hash alone cannot prove consent.
2. **Run the shared checks.** Use `bash scripts/check.sh` from a clean checkout.
   Keep the TRX, evidence, command status and revision for each attempt. Distinguish
   the real verification result from expected demo failures. Missing tools or missing
   evidence stop the run. Recheck freshness before a decision.
3. **Exercise an optional Claude Code Stop hook.** Check the current hook contract
   before implementation. Scope it to implementation sessions, guard against recursion
   and share a limit of two correction rounds with the orchestrator. Test cancellation,
   unavailable tools and exhausted retries. CI must work with hooks disabled.
4. **Review independently.** Give the read-only reviewer the approved criteria,
   diff and evidence. Follow [REVIEW.md](../REVIEW.md). Record findings separately
   from CLI verdicts. Repeat verification and review after each correction.
5. **Replay locally.** Record a real session and label playback as recorded.
   Demonstrate a passing suite with AC-01 unlinked, stale evidence after a source
   edit and an attempted weakening of a check. Show why each blocks progress.
   Keep final approval with a person. No automated merge or deployment.

Use native agent features for scheduling where available. Keep transition records,
retry accounting and evidence independent of the provider. Document which protections
were actually enforced in the recorded environment.
