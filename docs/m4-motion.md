# M4 visual pilot for the landing example

Deferred until [M4](../ROADMAP.md#m4-agent-workflow) under the [ownership rules](../AGENTS.md). Keep M3 and CI independent of installed skills. No change to the release schedule.

## Experiment

1. Before implementation, agree on the visual criteria in [the page spec](../specs/landing/page.md). Capture the existing [interactive example](../landing/index.html) as the baseline.
2. Claude Code may consult [Transitions.dev](https://transitions.dev/skill.html) locally. Use `transitions-dev` for the scenario change and `transitions-polish` to review existing timing. Try one short CSS emphasis on the changed AC-01 result. Keep the label immediately readable. Reuse page styles and avoid new runtime dependencies.
3. Keep the sample, evidence, decision policy, CLI, dashboard and generated demo assets unchanged. The page must work offline without agent tooling.

## Acceptance

- Switch rapidly between Failed, Passed and Unverified. The selected scenario and its visible decision must always agree. Never leave a previous verdict visible during an update.
- Check keyboard activation, focus retention and text labels without relying on color. With reduced motion enabled, update immediately without animation.
- Compare narrow and desktop recordings with the baseline. Report layout shifts, input delay and whether the changed criterion is easier to locate.
- Attach results to a separate PR for Santiago's visual review. Drop the effect if it adds delay or obscures evidence. Reverting the presentation change must restore the baseline without regenerating evidence.
