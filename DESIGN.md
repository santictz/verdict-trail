# VerdictTrail design

On 2026-12-26 Santiago chose the **five tracks** identity for the [landing](specs/landing/page.md), the dashboard and the images.
It replaces the painted trail. It changes no route, text, state or order of the dashboard.

Three ideas hold it together:

1. **The drawing is the result.** Five parallel tracks, one per requirement. A track is blue as far as its evidence goes.
2. **Few colors.** Blue, white, grey and black. Blue means proven, or something that a person can act on. Red, amber and green are small
   and have one meaning each: failed, unverified and added code.
3. **Understood in seconds.** Short sentences, the key words in bold, and one large picture instead of many small ones.

## The language of the tracks

| Result | Track | Status label |
| --- | --- | --- |
| Passed | Blue from end to end | Blue text with a check |
| Failed | Blue, then a solid block, then grey | Red block with a cross |
| Unverified | Only a dashed outline | Amber dashed outline with an exclamation mark |
| Blocked, the result of the whole run | None | Black block, white in dark. A cross if something failed, or an exclamation mark if nothing did |

- On the landing a track can carry the identifier of its requirement, in Geist Mono 600: dark on an empty track and white on a blue one. A thin dashed line along the
  middle of a track is what the agent claims. It is never blue, and it is not the dashed outline of Unverified.
- A track never goes past its block. No track is blue before its tests run.
- The drawings stay in blue, black and grey, as in the pictures. Red and amber go only in the words, signs and notices of a status.
- Never use the color alone: a word and a sign always say the same. Green is never a result, because a passed one is blue.
- In a comparison of code, the removed line is red with its minus and the added one is green with its plus.
- Every status, notice and drawing uses these three forms, so what a person learns on the landing also reads in the dashboard.

## Mark

Three of the tracks. The nearest one stops at its block. Choose the file by the background directly behind the mark.

| Surface | SVG | Tracks | Block |
| --- | --- | --- | --- |
| White or pale | `docs/design/verdict-trail-mark.svg` | `#8FB2FB`, `#1D4FE0` | `#0B1220` |
| Dark | `docs/design/verdict-trail-mark-dark.svg` | `#B9CFFD`, `#5B8CFF` | `#FFFFFF` |

- Set the name in Instrument Sans 600 with no space, one color and −0.025em tracking. The gap is a third of the mark.
- The name is `#0B1220` on light and white on dark. In the landing header use 20 px type and a 30 px mark, and in the dashboard 21 px and
  34 px, or 18 px and 28 px on a phone.
- The header and the footer of the landing, and the picture for shared links, use the mark with a white diagonal cut, the start of the evidence:
  `landing/verdict-trail-mark-cut.svg`, and `landing/verdict-trail-mark-cut-dark.svg` on dark, where the cut has the color of the footer. The dashboard and the icons keep the mark without it.
- Use the mark alone for the favicon. Keep it flat and proportional. Its colors do not change with a verdict.
- The favicon is an `.ico` file with the mark at 16, 32 and 48 px, the same on the landing and in the dashboard. The dashboard also offers
  the SVG one. Draw the `.ico` again when the mark changes. The address of each icon changes with its content.
- Hide it from assistive technology beside the name. Give a link that has only the mark the accessible name “VerdictTrail”.

## Color

Use roles. The dashboard has light and dark. The landing is light, with one dark section and a dark footer.

| Role | Light | Dark |
| --- | --- | --- |
| Page | `#FFFFFF`, landing `#FAFBFD` | `#0B1220` |
| Primary text | `#0B1220` | `#EEF2F9` |
| Secondary text | `#4F5D75` | `#AEBBD1` |
| Divider | `#D9E1ED` | `#2A3750` |
| Subtle surface | `#F1F5FC`, landing `#EDF2FB` | `#141E31` |
| Track that passed | `#1D4FE0` | `#5B8CFF` |
| Link and passed text | `#1540BD` | `#A9C4FC` |
| Selected filter, fill and text | `#1D4FE0` / `#FFFFFF` | `#A9C4FC` / `#0B1220` |
| Blocked, block and its text | `#0B1220` / `#FFFFFF` | `#FFFFFF` / `#0B1220` |
| Failed, text and block | `#B3261E` | `#FF9D92` |
| Failed, notice | `#FCEBE9` | `#452022` |
| Unverified and caution, text | `#8A5200` | `#F0C36A` |
| Unverified and caution, notice | `#FDF4E3` | `#33290F` |
| Removed and added code, only on the dark section of the landing | | `#FF9D92` / `#7EDBA4` |

The main button of the landing is ink and turns blue on hover. Controls have corners of 7–8 px, like the block, and never the shape of a pill. The dashboard header is `#0B1220` in light and `#060B15` in dark, with white text
and `#AEBBD1` for context. Its buttons are `#1C2740`, and `#2B3A5A` on hover.

Text that needs attention takes a tone. It also has an icon or words that say why.

- **Failed:** errors, failed values and the causes of a run whose badge has this tone.
- **Caution:** an unavailable approval, a pending human approval, stale or missing data,
  uncommitted changes and a run that was not found.
- **Passed / ready:** confirmations, such as “Decision saved.”
- **Neutral:** plain facts, counts, “Changed” in a comparison and “Independent review: none
  recorded”, which every run shows. A tone that is always there stops meaning something.

A passed criterion is colored text with its check, without a fill, so that fills mark what needs attention.
Notices have a fill and no colored bar at their side. The selected criterion uses the subtle surface with a neutral bar. Its badge carries the status.

Forced colors remove fills and shadows. There, the active filter swaps the system colors of its text
and fill, and the bar of the selected criterion is a border in the text color. `SelectedItem` can be too
pale against the page. Neither mark depends on focus.

## Type

Instrument Sans for everything that is read, with Arial as its fallback. Geist Mono, with the monospace of the system, only for commands, code,
IDs, revisions, paths, test names, reason codes and comparison values. Serve both from the project, with their Open Font License, and never from
another host. Weights go from 400 to 700. Let long strings wrap anywhere.

| Dashboard | Size | Weight |
| --- | --- | --- |
| Run title | clamp(29px, 2.5vw, 40px) | 600 |
| Criterion title | clamp(22px, 1.85vw, 30px) | 600 |
| Expected and observed values | clamp(22px, 2vw, 31px) | 600, mono |
| Region heading | 21 px | 600 |
| Section heading | 16 px | 600 |
| Body | 15 px, line height 1.48 | 400 |
| Navigation and actions | 14–15 px | 500–600 |
| Metadata | 14 px | 400 |
| Status labels | 13 px | 600 |
| Codes | 13 px | 400, mono |

| Landing | Size | Weight |
| --- | --- | --- |
| Title | clamp(42px, 5.3vw, 80px), line height 1.04 | 500 |
| Section heading | clamp(32px, 3.7vw, 54px) | 500 |
| Subheading | 20–26 px | 500–600 |
| Lead text | clamp(18px, 1.45vw, 21px) | 400 |
| Body | 18 px, and 17 px on a phone | 400 |
| Code | 13–16 px | 400, mono |

Sentence case everywhere. No labels in capitals, no small label above a heading and no single colored word inside one.

## Emphasis

- Mark the idea that a hurried reader must keep: 600 weight in the primary color, inside secondary text.
- One mark per paragraph, or two when they are different ideas, of two to six words. Do not mark what the heading already says. A whole sentence only when it is the rule itself, such as “One gap blocks the change.”
- Never mark a word with color, italics or an underline. Underlines are for links.

## Layout

**Landing.** Content up to 1240 px with 48 px gutters, or 20 px up to 700 px. Text starts on the left. Leave 80 px above and below a section, and
56 px on a phone. A tinted, a dark and a white
background tell the sections apart. Do not put text over a track, except its own identifier.
The footer is dark and closes the page: the name, the repository with the GitHub mark, the sections and the project links. On a phone, code wraps
instead of going out of view, and every link has 44 px to touch.

**Dashboard.** Santiago selected **A · Header** for M3 and accepted its hierarchy on 2026-12-21. The run list is the only history. A shared header
holds the mark, local context, Refresh or Retry and the theme control. Light is the default. Dark mode keeps the same hierarchy.

Separate sections with whitespace and 1 px rules. Use 20–24 px between related
sections and 34–35 px between major regions. Keep corners modest (6–9 px).
Reserve tinted surfaces for selected rows, decisions and observed values.

- **Above 740 px** center content up to 1180 px wide with at least 4% gutters.
  Align the header with the content. Place selected evidence and criteria on
  the left and Human decision on the right. Use a 4% gap above 1100 px and
  20 px otherwise.
- **Up to 740 px** use 16 px gutters. Stack the summary, selected evidence
  (if any), Human decision, criteria and evidence files. Keep expected and
  observed side by side when they fit. Stack long values before they overflow.

Use the same source order at every width. Position columns with CSS so the
[decision panel](specs/dashboard/decisions.md#on-the-run-page) stays mounted
when a criterion opens.

### Captures

The Blazor viewer with synthetic evidence, at twice its size.

![Run summary with criteria beside Human decision at 1440 px](docs/design/run-navigation/implementation/run.png)

[Run list · 1440 px](docs/design/run-navigation/implementation/list.png) ·
[Selected criterion · dark · 1024 px](docs/design/run-navigation/implementation/selected.png) ·
[Run summary · 360 px](docs/design/run-navigation/implementation/mobile.png) ·
[Comparison · 1440 px](docs/design/run-navigation/implementation/compare.png)

The [prototype](docs/design/run-navigation/index.html) and its
[captures](docs/design/run-navigation/captures) set the hierarchy and placement, not the colors.
The [run review contract](specs/dashboard/run-review.md#navigation-contract)
governs data, states, routes and behavior. In particular, use the recorded variant
verbatim instead of the study's “Faulty” and “Corrected” labels. Use the contract's
cause order. [Comparison](specs/dashboard/comparison.md) uses the same titles, with the run ID below.

## Pictures and motion

- Every picture comes from [one scene](docs/design/tracks/scene.py), rendered with Blender on the CPU or on a graphics card. Render a new one from it instead of drawing
  another style. Its background is the one of the page, without a frame.
- One moment of the landing moves with the scroll: the tracks that fill while VerdictTrail runs the tests. The drawing is continuous and follows
  the native scroll. Do not replace it with a sequence of frames, which looked jerky.
- The identifiers of a still picture are in the middle of [what is seen of its tracks](docs/design/tracks/labels.mjs), and are placed by their baseline. The ones for shared links and the README are captures of
  [the opening](scripts/landing-share.js).
- The tracks start as soon as their step does and end with it. The label of the block appears when it is the turn of the person. A stretch of the
  scroll in which nothing changes looks broken.
- Everything else moves only as the answer to an action. No entrances on scroll and no loops.
- Reduced motion and no JavaScript show the final picture and all the text.

## Finding a run

Group unreadable files in one counted disclosure. Keep search, verdict and
reason filters above the list. Show 12 runs per page. Each row is one link
with a visible “Open run” action. Show the title, date, origin, run ID, full
mapping path, criteria count and current tool verdict. For blocked runs, show
the primary cause and a count of additional causes. Let paths wrap on mobile.

Choosing a run to compare uses the same search and pages, only when there are
more than 12 other runs.

## Reading a run

1. Place one “All runs” link above the title. Show the current tool verdict
   beside the title and follow it with Human decision, View criteria and Compare.
   Repeat the section jumps beside selected evidence.
2. Show every current blocker in plain English with its original code, such
   as `criterion-failed:AC-01`. Show the recorded verdict and reasons when they
   differ. Follow with origin, revision, working tree state, specification
   version and test count.
3. Lead with the selected criterion and its status. Keep expected and observed
   values aligned. Follow with Given, When, Then, the linked test, sanitized
   excerpt and evidence paths. Make the report path easy to find.
4. Keep the other criteria visible on desktop. Pair the tracks
   with a count and each status with an icon and text. Use a check for
   Passed, a cross for Failed and an exclamation mark for Unverified.
   On the run page the drawing has one track per criterion, in the order of the specification. It is
   decorative: the count and the list say the same in text.
5. Distinguish readiness from human approval. Keep “Independent review: none
   recorded” visible while the dashboard does not read the reviews that `review-record` saves.

### Prototype boundaries

The study simulates refresh and human decisions. Use the supplied evidence
verbatim, including units. Never add an HTTP prefix or infer a status from
a failure message. Follow the contract for saving, retrying and restoring focus.

## Visual acceptance

- Check list and detail at 1440, 1024 and 360 px in both themes. Compare the
  hierarchy with the captures. Include long variants, paths, excerpts and
  unavailable evidence. Check the panel with and without a selected criterion.
- Navigate with Tab, Enter and Back. Use real links and mark the current
  criterion with `aria-current`. Verify [URL and focus](specs/dashboard/run-review.md#url-and-focus)
  after chained jumps. Check that All runs and Back restore the filtered page
  and focus the originating row by evidence key. Keep focus
  visible and distinct from selection. Start with a 3 px `#388DED` outline
  and a 2 px offset. Verify contrast on the actual background.
- Check normal text at 4.5:1 or better and meaningful icons and focus indicators
  at 3:1 or better. Confirm decisions remain legible without color.
- Walk through the [M3 cases](docs/m3-handoff.md#cases-to-preserve). In
  particular, five passing tests with a missing link must still read as blocked.
