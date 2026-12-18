# Claude Code · VerdictTrail

@AGENTS.md

For dashboard work, start with the [M3 handoff](docs/m3-handoff.md) and the
[approved delivery table](specs/dashboard/run-review.md). Check current main and
existing PRs before starting a slice. Sonnet hands the minimal Razor markup to
Codex after PR A merges. Keep the dashboard read-only as defined in ADR-004.

Run `bash scripts/check.sh` for the local CI checks. Report the actual outcomes,
skipped checks and next owner in the handoff. A green demo includes intentionally
blocked scenarios. It does not imply that every run is ready for review.
