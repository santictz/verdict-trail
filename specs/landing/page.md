# Product landing page

This is a standalone static introduction for developers reviewing .NET test evidence.
Opening it must not start a suite, read a workspace or replace the dashboard at /.

- Explain why a passing suite can leave AC-01 unverified. Use the three booking
  examples from the README and distinguish readiness from human approval.
- Let a visitor switch between the defect, fix and missing mapping with keyboard or
  touch. Keep the setup instructions and example readable without JavaScript.
- Provide the prerequisites, local demo command and expected outcome. Name only
  features that a visitor can use today.
- Use Switchback and the approved type and color roles. Check at 360, 1024 and
  1440 px. Keep third-party scripts, remote fonts and telemetry out of the page.
- Keep both run selectors, the evidence trail and the dashboard in sync. Use
  text, symbols and contrasting badges to distinguish outcomes. Only the fixed
  run completes the animated trail. Stop at the suite for the defect and at the
  gap for a missing link. Respect reduced motion on desktop and mobile.
- Show the dashboard with its shared header and without a side list of runs. Say
  that a person decides, and that a blocked run cannot be approved.
- Compare two illustrative agent changes. Distinguish changing an assertion
  from fixing the code.
- Describe the agent workflow with the commands that do each step: `guard`,
  `attempt`, `review-packet` and `replay`. Say that the hook is optional, that
  VerdictTrail does not start the reviewer, and that code written to deceive the
  tests can still forge a result.
- The owner-approved public preview serves only the static landing assets with
  noindex and no links to private resources. The M5 launch remains separate.

## Navigation and trail checks

- Fragment navigation must not outline the entire destination section. Keep
  the next Tab inside the destination and show keyboard focus on controls.
- Back and Forward restore the URL's sample in both selectors, the dashboard
  and the trail. A missing or invalid run parameter selects Link removed.
- For Link removed, show 02 as passed. Stop the highlight at the amber marker
  between 02 (suite) and 03 (evidence) in both orientations. Do not break
  the line between 01 and 02. Preserve the stop with reduced motion.
- Node 03 uses the evidence label's color for its number and border in every
  layout, even when the highlight stops earlier. Keep the symbol and label.
