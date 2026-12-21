# Claude Code · VerdictTrail

@AGENTS.md

For dashboard work, start with the [M3 handoff](docs/m3-handoff.md) and the
[approved delivery table](specs/dashboard/run-review.md). The first slice is on main.
Review the integrated implementation there before starting the next slice. The dashboard may only add human decisions, as defined in ADR-006. It writes nothing else.

Run `bash scripts/check.sh` for the local CI checks. Report the actual outcomes,
skipped checks and next owner in the handoff. A green demo includes intentionally
blocked scenarios. It does not imply that every run is ready for review.
