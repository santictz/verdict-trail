# Product landing page

This is a standalone static introduction for developers reviewing .NET test evidence.
Opening it must not start a suite, read a workspace or replace the dashboard at /.

On 2026-12-26 Santiago replaced the painted trail of the first landing with the **five tracks** of [DESIGN.md](../../DESIGN.md), and asked for a
page that is understood quickly, in blue, white, grey and black, with a small color for each status, with the key words marked and no empty gaps between sections.
On 2026-12-28 he chose variant F of an interactive prototype: every track has the identifier of its requirement, and what the agent claims is drawn apart from what is proven.

## Content

The page goes in this order:

- **What it is.** The opening names the coding agent and the requirements, says that it is a command-line tool for .NET, and shows five
  tracks of which one stopped. The next section says why a passing suite can leave a requirement untested, what Passed, Failed and
  Unverified mean, that one gap blocks the change, that no AI decides, and what it needs today: the .NET 10 SDK and one test project in
  xUnit, NUnit, MSTest or TUnit.
- **From request to decision.** Four steps: you agree on what it must do, your agent says it is done, VerdictTrail runs the tests, you decide.
- **What it catches.** Four cases, each with what the tool reports, Failed or Unverified for a requirement and Blocked for the whole run: a broken requirement, a test that was skipped or never linked, code
  edited after the last run, and a report that is not tied to this code. The last two have the dashed sign of Unverified, as in the dashboard,
  because nothing failed: the evidence does not count.
- **The example.** Before any result, say who booked what, what should happen, why, and what the bug does. Explain AC-01, 201 and 409 where they
  first appear. Then a panel shows the run, with its five criteria and the human decision.
- **Two changes with the same green result.** Compare changing an assertion with fixing the code, side by side. Say that
  VerdictTrail runs the approved tests only when it gets the approved version.
- **How an agent uses it.** Three steps: link each requirement to its tests, the instructions for the agent, and what it
  reads back. The instructions have every exit code, the limit of attempts and the same command as the
  [user guide](../../docs/user-guide.md), which runs in a repository that has the package installed. The step says so and leads to its command.
  `guard`, `attempt` and `review-packet` follow. The page says that the first two also run in the visitor's repository, and that
  `review-packet` runs only in this one, because it needs its files.
- **What it does not do.** Say that an agent can ignore its instructions, that `verify` misses a rewritten test
  unless it gets the version that the person approved, and that `weak-tests` can expose missed faults but cannot prove a test is sufficient.
- **Try it.** First, how to install the package in the visitor's repository, with the commands of
  [its readme](../../src/verdict-trail-cli/package-readme.md) and a link to the user guide for the rest. Then the demo: how to clone the
  repository, its command and the expected outcome. Each one says what it needs. The links that lead here do not promise only one of the two.
- **Footer.** The sections of the page, and the repository, its documentation, issues and license. It says who developed it.

Rules for all of it:

- Keep texts short, with the key words in bold. A paragraph marks one idea, or two that differ, not whole sentences by habit.
- **Only what every suite gets.** VerdictTrail always says which requirement and which test failed. It shows the expected and the
  observed value only when the tests record them, as the sample does, so say that next to the output that has them.
- Name only features that a visitor can use today.
- Keep third-party scripts, remote fonts and telemetry out of the page. It downloads less than 1.5 MB on its first complete scroll.
- The header and the footer have the mark with a [diagonal cut](../../DESIGN.md#mark). The panel of the example keeps the mark of the dashboard.
- The icon of the tab is one `.ico` file, `verdict-trail-favicon-<hash>.ico`, with the first 8 characters of its SHA-256. Browsers keep an icon
  by its address, so a new drawing needs a new address.
- The page is served only by the Worker that `scripts/landing-preview.mjs` writes. It has the static landing assets and nothing else, and no links to
  private resources. The only addresses outside are those of the public repository, in the
  header and in the footer with the GitHub mark, in the link to the user guide and in the command that clones it, the portfolio of its author in the footer,
  and the page's own final address in the tags for shared links.
- **Shared links.** The page has the Open Graph tags that other sites read to draw a card: its title and its description, the same as those of the page,
  the final address and the picture for shared links, 1200 × 630, with its size and a text alternative. They name the final address in full, because those
  sites do not complete a relative one, so a link to the preview or to a run also shows the card of the final page. The page itself never downloads that picture.
  It shows the opening, with its mark and its identifiers. Its file is `verdict-trail-share-<hash>.jpg`, with the first 8 characters of its SHA-256, because
  other sites also keep a picture by its address. The addresses that were public before, `verdict-trail-share.jpg` and `verdict-trail-share-66c9183e.jpg`, are other names of that
  file in the Worker, so whoever asks for them gets the current picture. They are not other files or other copies.
- **Search engines.** Every answer of the Worker has `X-Robots-Tag: noindex, nofollow`. The page itself has no robots tag, because the file is the same at
  every address and the strictest of the two rules wins. Written with `--index`, the Worker leaves the header out of one answer only: the address
  `https://verdict-trail.santiagocortez.com.ar/`, exactly. The public preview and any other address keep it, also the same page with a run in the address,
  over `http` or at another port, so there is one copy to list. Any other option is an error. Creating the subdomain
  does not open it to search engines: Santiago approves each of the two, and each publication.

## The example panel

- A visitor switches between With the bug, Bug fixed and Test not linked with keyboard or touch. The URL keeps the run, Back and Forward
  restore it, and a missing or invalid run parameter selects With the bug.
- The verdict, its reason, the status and values of AC-01, its track and the human decision always agree, also in the first
  frame after a change. Changing the run does not move the page.
- The panel follows the run page of the dashboard and says that its data is a sample. A blocked run cannot be approved. Its Approve and Request
  changes are drawings and not controls, so they do not take the focus.
- Every status has a sign and a word, not only a color. Failed is red, Unverified is amber, Blocked is black and Passed is blue.
- In the two changes that are compared, the removed line is red and the added one is green. Both keep their minus and plus.

## The tracks that fill with the scroll

- Each track is one of the five requirements of the sample. They start empty and stay empty while the agent says that it is done. They advance
  only while VerdictTrail runs the tests. Four get to the end. **AC-01 never advances past its black block.**
- **Identifiers.** AC-01 to AC-05 appear on their tracks during the first step, from the farthest to the nearest, and stay until the end. They are dark on an
  empty track and white on a blue one, and the blue uncovers the white letters as it passes under them.
- **The claim.** When the agent says that it is done, a dashed line goes out from each identifier in both directions, and a note says “Done.” The tracks
  stay without blue. The note goes away as the tests start. The dashed line stays ahead of the blue.
- **The claim that fails.** The dashed line of AC-01 stays whole until its blue gets to the block. Only then the part beyond the block goes back towards it, from the
  far end, with a soft edge and without jumps, until nothing of it is left. It is gone before the label of the block appears.
- The scroll stays native. The drawing follows it without jumps: two consecutive positions of the page never differ by a visible step. It goes back
  when the page scrolls back. In every window the tracks move from the start of their step until its end, and then a label says that the change is
  blocked.
- One step of the four is marked at a time, and its text is shown. The others stay readable.
- With reduced motion, also when it is turned on with the page open, without JavaScript, if a picture does not load or in a window too low or too wide
  for the text to stay off the tracks (more than four times its height), the section shows the last picture with its identifiers and the four steps with their texts, at
  its natural height. If that picture is the one that does not load, only the steps stay, without an empty place.
  Without JavaScript nothing can know that the picture is missing, and its place stays.
- Turning the phone, resizing the window or changing the preference leaves the reader in the same step, also when the tracks stop or start moving
  and also at the edges of the section, where the link of the header leads. Going back to the page restores its place. If the window changed while
  another page was open, the place is the one that the browser restores.
- The drawing is hidden from assistive technology, because the four steps say the same in words.

## Pictures

- The opening shows a blocked run and the last section a complete one, without a block. The opening has a text alternative. The last one is decorative.
- Both have the five identifiers in white, one on each track, whole and inside the window at every width. The page draws them as text over the picture, also without JavaScript,
  and hides them from assistive technology.
- The letters of each identifier are in the middle of what is seen of its track, its upper face and the rounded side towards the camera, and follow its direction from the first letter to the last. In these two
  pictures and in the still one of the section of the tracks, the middle of the white of each letter is at most 2% of the width of the track away from the middle of its two edges, or two pixels of the screen where that is more.
  It is the same on a phone and in a browser that ignores `dominant-baseline`: the text is placed by its baseline. [The check](../../scripts/landing-centering.js) compares pixels at 402, 1024 and 1600 px.
- The last picture is as wide as the one of the opening from 1346 px, and at least as wide as the window below that. Its tracks do not touch the text or the commands of its section.
- They are renders of one scene of our own, made with Blender. [The scene](../../docs/design/tracks/scene.py) is in the repository. The files carry no text, people or brands.
- The README image, 1920 × 660, and the image for shared links are captures of the opening, with its mark and its five identifiers. When the opening changes, draw both again.
  They set the name and the text on a plain part of the picture. The name reads at 320 px wide.
- The opening and the section of the tracks show the same render, so a window that needs more than 2000 px gets the 3840 px file of the tracks, and nothing is downloaded twice.
- Serve them from the page's own folder, with their size in the markup, and load the ones below the opening lazily or with the script that uses them.

## Checks

- Check at 360, 768, 1024, 1440, 1920 and 3440 px. Nothing overflows, and no text crosses a track, also in low windows such as 844 × 390.
- Fragment navigation must not outline the entire destination section. Keep
  the next Tab inside the destination and show keyboard focus on controls, at 3:1 or better against its background.
- Every text has a contrast of 4.5:1 or better.
- With forced colors, every button, and every link that looks like one, has a border, the pressed one is distinct from the rest, and the focus is distinct from both.
  The signs and the tracks use the system colors, also in a dark theme.
- Without JavaScript, the page shows With the bug, hides the controls that need it and keeps every text and the command.
