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

## The walk through the mist

Santiago chose it on 2026-12-25 among five prototypes. It says with the painting what the card says in words.

- A person with a lantern climbs the trail, and the light clears the mist around the part already walked. It plays once when
  the page opens and once for each change of run, ends in about 5 seconds or less, and then rests.
- **Nothing advances past the obstacle.** In Defect the person stops at the rocks, and in Link removed at the missing
  bridge. What is further on stays in the mist.
- Five circles stand for the five criteria of the sample, each with its name. A circle takes a mark only when the walk
  reaches it. In a blocked run, only AC-01 has one: a green mark after it would look like progress towards approval.
- A circle without a mark means "Still in the mist". It must not say that its test did not run or that it is
  unverified, because those tests passed. A key explains the four marks, and each one has its own sign, not only a color.
- Next to the obstacle, a bubble says what happened to AC-01. Next to the refuge, another says "Approval unavailable" or, in
  Fixed, "Ready for review" and "A person decides". The flag and the lit window appear only in Fixed.
- The selector, the facts and the walk always agree. A change of run in the middle of a walk starts the new one.
- The drawing, its marks and its key are hidden from assistive technology, because the card has the same result.
- With reduced motion, the page goes straight to the last image of the walk, without transitions.

## Pictures painted by the scroll

- The three pictures of the workflow start as a pencil drawing, and a brush colors them as they come into view. Each one is
  complete before it leaves the window.
- What is painted stays painted, also when the page scrolls back.
- A picture that is already in view is never turned back into a drawing.
- With reduced motion, without JavaScript, on paper or in a page opened as a file, they are the finished paintings.
- The captures of the dashboard are never drawn this way. They have to be readable at once.
- None of this moves the rest of the page.

## Illustrations

- The opening shows one trail in three states: complete for the fixed run, blocked by rocks for the
  defect, and without its bridge for the missing link. Each has a text alternative that says so.
- Each step of the workflow shows what its text says: a closed gate for the agreed checks, a checkpoint with
  a stamped logbook for the saved attempts, and a lookout over the whole trail with one bundle of papers for the review.
  They are decorative and have an empty text alternative.
- The README image and the image for shared links set the name and the text on a plain surface, never over
  the painting. The name reads at 320 px wide.
- Say in the repository that the images were generated with a model. They carry no text, people, brands or real places. The person
  of the walk is drawn by the page, not by the model.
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
