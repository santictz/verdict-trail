# Claude Code · VerdictTrail

@AGENTS.md

Follow the naming section in AGENTS.md. The demo command is `dotnet run --project src/verdict-trail-cli -- demo`.

The shared instructions above define repository constraints and ownership. Read
[the M3 handoff](docs/m3-handoff.md) and [the approved contract](specs/dashboard/run-review.md)
before starting dashboard work. Follow its delivery table. Sonnet creates minimal markup in
PR A and hands the Razor files to Codex after merge. Use the current main branch as the
source of truth and check for existing work before starting a slice.

- **Opus** starts with the smallest technical contract needed for the next screen.
  Resolve architectural questions with Santiago and give Sonnet concrete acceptance checks.
- **Sonnet** implements the agreed behavior and tests. Supply synthetic states and callback
  signatures to Codex. Preserve the visual design during integration and send visual changes
  back to Codex with reproduction steps.
- Keep the dashboard on the read-only verification boundary described in ADR-004.
  Do not expose process execution or put verdict logic in the UI.
- Before handing off, record the exact checks run and anything still blocked. Use the shared
  handoff instead of duplicating plans across sessions.
