# Product landing page

This is a standalone static introduction for developers reviewing .NET test evidence.
Opening it must not start a suite, read a workspace or replace the dashboard at /.

- Explain why a passing suite can leave AC-01 unverified. Use the three booking
  examples from the README and distinguish readiness from human approval.
- Let a visitor switch between the defect, fix and missing mapping with keyboard or
  touch. Keep the setup instructions and example readable without JavaScript.
- Provide the prerequisites, local demo command and expected outcome. Name only
  features that a visitor can use today.
- Use the painted trail identity of [DESIGN.md](../../DESIGN.md), which Santiago chose on 2026-12-25. Check at 360,
  1024 and 1440 px. Keep third-party scripts, remote fonts and telemetry out of the page.
- Keep the run selector, the opening illustration and the four facts below it (test suite, AC-01, verdict
  and human decision) in sync. Changing the run must not move the rest of the page.
- Each fact takes the tone of its own value, with a symbol where the dashboard has one: green when it passed or is ready,
  amber when it is unverified or waits for a person, red when it failed. The verdict is red for the defect and amber for
  the missing link. The human decision is always amber.
- Show the dashboard with its shared header and without a side list of runs. Say
  that a person decides, and that a blocked run cannot be approved. At 360 px use the capture of a narrow window, so that
  the verdict and Human decision stay in view.
- Compare two illustrative agent changes. Distinguish changing an assertion
  from fixing the code.
- Describe the agent workflow with the commands that do each step: `guard`,
  `attempt`, `review-packet` and `replay`. Say that the hook is optional, that
  VerdictTrail does not start the reviewer, and that code written to deceive the
  tests can still forge a result.
- The owner-approved public preview serves only the static landing assets with
  noindex and no links to private resources. Its only link outside is the one to the public repository, in the
  header, with the GitHub mark and its name. The mark comes inside the page. The M5 launch remains separate.

## Illustrations

- The opening shows one trail in three states: complete for the fixed run, blocked by rocks for the
  defect, and without its bridge for the missing link. Each has a text alternative that says so.
- Each step of the workflow shows what its text says: a closed gate for the agreed checks, a checkpoint with
  a stamped logbook for the saved attempts, and a lookout over the whole trail with one bundle of papers for the review.
  They are decorative and have an empty text alternative.
- The README image and the image for shared links set the name and the text on a plain surface, never over
  the painting. The name reads at 320 px wide.
- Say in the repository that the images were generated with a model. They carry no text, people, brands or real places.
- Serve them from the page's own folder, with their size in the markup, and load the ones below the opening
  lazily. The page downloads less than 1.5 MB on its first complete scroll.

## Navigation checks

- Fragment navigation must not outline the entire destination section. Keep
  the next Tab inside the destination and show keyboard focus on controls.
  The outline is `#12352B` on pale surfaces and `#F3F7F2` on forest, at 3:1 or better against each one.
- Back and Forward restore the URL's sample in the selector, the illustration and the
  facts. A missing or invalid run parameter selects Link removed.
- With forced colors, every button has a border, the pressed one is distinct from the rest, and the focus is distinct from both.
- The text over the painting has a contrast of 4.5:1 or better in the three states.
- With reduced motion, the illustration changes without a transition.
- Without JavaScript, the page shows Link removed, hides the selectors and keeps every text and the command.
