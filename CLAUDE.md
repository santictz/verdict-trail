# Claude Code · VerdictTrail

@AGENTS.md

For dashboard work, start with the [M3 handoff](docs/m3-handoff.md) and the
[approved delivery table](specs/dashboard/run-review.md). Read the code your change touches.
Do not review merged slices again unless asked. The dashboard may only add human decisions, as defined in ADR-006. It writes nothing else.

While working, run only the tests for what you changed. Run `bash scripts/check.sh` once at the end.
Repeat a passing check only if the code changed since. The red test and the deliberate fault
required by AGENTS.md still apply. For intermittent failures, evidence integrity or changes to
stored data, check as much as needed.

Report the actual outcomes,
skipped checks and next owner in the handoff. A green demo includes intentionally
blocked scenarios. It does not imply that every run is ready for review.
