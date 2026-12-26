# Product landing page

This is a standalone static introduction for developers reviewing .NET test evidence.
Opening it must not start a suite, read a workspace or replace the dashboard at /.

Santiago chose this order on 2026-12-25, because a visitor could not tell what the product was: first what it is, then what
it catches, then how an agent uses it, and only then the example.

- **What it is.** The opening names the coding agent and the requirements, and says that a person approves. The next section
  says that it is a command-line tool, why a passing suite can leave a requirement untested, what Passed, Failed and
  Unverified mean, that no AI decides, and what it needs today: the .NET 10 SDK and one test project in
  xUnit, NUnit, MSTest or TUnit.
- **What it catches.** Four cases, each with its result: a broken requirement, a test that was skipped or never linked, code
  edited after the last run, and a report that is not tied to this code.
- **How an agent uses it.** Three steps: link each requirement to its tests, the instructions for the agent, and what it
  reads back. The instructions have every exit code, the limit of attempts and the same command as the README, which runs as it is in
  a clone of this repository. While there is no installable package, say so, and say what to change in another repository.
- **Only what every suite gets.** VerdictTrail always says which requirement and which test failed. It shows the expected and the
  observed value only when the tests record them, as the sample does, so say that next to the example that has them.
- **What it does not do.** Say that an agent can ignore its instructions, that `verify` misses a rewritten test
  unless it gets the version that the person approved, and that no command knows if a test was too weak from the start.
- **The example has its background.** Before any result, say who booked what, what should happen, why, and what the bug does. Explain
  AC-01, 201 and 409 where they first appear. Use the three booking examples from the README and distinguish readiness
  from human approval.
- Keep texts short, with the key words in bold. Do not stack sentences without a structure.
- Let a visitor switch between the bug, the fix and the missing link with keyboard or
  touch. The buttons come before the painting. Keep the setup instructions and example readable without JavaScript.
- Provide the prerequisites, how to clone the repository, the local demo command and expected outcome. Name only
  features that a visitor can use today.
- Use the painted trail identity of [DESIGN.md](../../DESIGN.md), which Santiago chose on 2026-12-25. Check at 360,
  1024 and 1440 px. Keep third-party scripts, remote fonts and telemetry out of the page.
- Keep the run selector, the drawing of the two bookings, the illustration of the example and the four facts below it (all the
  tests, the 11:00 requirement, what VerdictTrail says and your approval) in sync. Changing the run must not move the rest of the page.
- Each fact takes the tone of its own value, with a symbol where the dashboard has one: green when it passed or is ready,
  amber when it is unverified or waits for a person, red when it failed. The verdict is red for the defect and amber for
  the missing link. The human decision is always amber.
- Show the dashboard with its shared header and without a side list of runs. Say
  that a person decides, and that a blocked run cannot be approved. At 360 px use the capture of a narrow window, so that
  the verdict and Human decision stay in view.
- Compare two illustrative agent changes. Distinguish changing an assertion
  from fixing the code.
- Describe the agent workflow with the commands that do each step: `guard`,
  `attempt` and `review-packet`. Say that today they run only in this repository, because they need its files.
- The owner-approved public preview serves only the static landing assets with
  noindex and no links to private resources. Its only address outside is the one of the public repository, in the
  header, with the GitHub mark and its name, in the footer and in the command that clones it. The mark comes inside the page. The M5 launch remains separate.

## The walk through the mist

Santiago chose it on 2026-12-25 among five prototypes. It says with the painting what the page says in words. There are two:
in the opening it tells how a change gets to a person, and in the example it shows the result of the chosen run.

- A person with a lantern climbs the trail, and the light clears the mist around the part already walked. It plays once when
  almost half of the painting is in view, and in the example once for each change of run. A run chosen before that waits, and
  its walk also plays only once. It ends in about 5 seconds or less, and then rests.
- In the opening, four numbered stops say "You agree on what it must do", "Your agent changes the code", "VerdictTrail runs the
  tests" and "Each requirement gets a result". At the refuge, "You decide". It has no key and no marks of a result. The rest of
  this list is about the example.
- **Nothing advances past the obstacle.** With the bug the person stops at the rocks, and with the test not linked at the missing
  bridge. What is further on stays in the mist.
- Five circles stand for the five criteria of the sample, each with its name. A circle takes a mark only when the walk
  reaches it. In a blocked run, only AC-01 has one: a green mark after it would look like progress towards approval.
- A circle without a mark means "Still in the mist". It must not say that its test did not run or that it is
  unverified, because those tests passed. The card says that the other four passed. A key explains the four marks, and each one has its own sign, not only a color.
- Next to the obstacle, a bubble says what happened to AC-01. Next to the refuge, another says "Approval unavailable" or, with the
  bug fixed, "Ready for review" and "A person decides". The flag and the lit window appear only with the bug fixed.
- The selector, the facts and the walk always agree. A change of run in the middle of a walk starts the new one.
- The drawing, its marks and its key are hidden from assistive technology, because the page has the same in words.
- With reduced motion, the page goes straight to the last image of the walk, without transitions.

## Pictures painted by the scroll

- The three pictures of the workflow start as a pencil drawing, and a brush colors them as they come into view. Each one is
  complete before it leaves the window.
- What is painted stays painted, also when the page scrolls back.
- A picture that is already in view is never turned back into a drawing.
- It works the same when the page is shown inside a page of another site.
- With reduced motion, without JavaScript, on paper or in a page opened as a file, they are the finished paintings.
- The captures of the dashboard are never drawn this way. They have to be readable at once.
- None of this moves the rest of the page.

## Illustrations

- The example shows one trail in three states: complete for the fixed run, blocked by rocks for the
  defect, and without its bridge for the missing link. Each has a text alternative that says so.
  The opening shows the complete one, and its text alternative tells the four stops.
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
  facts. A missing or invalid run parameter selects With the bug.
- With forced colors, every button, and every link that looks like one, has a border, the pressed one is distinct from the rest, and the focus is distinct from both.
- The text over the painting has a contrast of 4.5:1 or better.
- With reduced motion, the illustration changes without a transition.
- Without JavaScript, the page shows With the bug, hides the selectors and keeps every text and the command.
