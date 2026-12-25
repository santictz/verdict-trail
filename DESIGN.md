# VerdictTrail design

Santiago selected **A · Header** for M3. The run list is the only history.
A shared navy header holds Switchback, local context, Refresh or Retry and
the theme control. Light is the default. Dark mode keeps the same hierarchy.

These captures show the Blazor viewer with synthetic evidence. Santiago
accepted them on 2026-12-21.

![Run summary with criteria beside Human decision at 1440 px](docs/design/run-navigation/implementation/run.png)

[Run list · 1440 px](docs/design/run-navigation/implementation/list.png) ·
[Selected criterion · dark · 1024 px](docs/design/run-navigation/implementation/selected.png) ·
[Run summary · 360 px](docs/design/run-navigation/implementation/mobile.png) ·
[Comparison · 1440 px](docs/design/run-navigation/implementation/compare.png)

The [prototype](docs/design/run-navigation/index.html) and its
[captures](docs/design/run-navigation/captures) set the hierarchy and placement.
The [run review contract](specs/dashboard/run-review.md#navigation-contract)
governs data, states, routes and behavior. In particular, use the recorded variant
verbatim instead of the study's “Faulty” and “Corrected” labels. Use the contract's
cause order. [Comparison](specs/dashboard/comparison.md) uses the same titles, with the run ID below.

## Switchback

The folded V follows the path from a test to a verdict. Use the original 36 × 36
viewBox and preserve the triangular opening. Choose the file by the background
directly behind the mark. Use the dark-background version on the
navy header in both themes.

| Surface | SVG | Primary | Fold |
| --- | --- | --- | --- |
| White or pale | [Switchback](docs/design/verdict-trail-switchback.svg) | `#102032` | `#008876` |
| Navy or dark | [Switchback on dark](docs/design/verdict-trail-switchback-dark.svg) | `#F3F8FF` | `#62E4C2` |

- Set **Verdict** at weight 670 and Trail at 450, with no space. Use the system
  sans stack, 22 px type, −1 px tracking, a 34 px mark and a 10 px gap.
- In the compact header use 18 px type and a 28 px mark. Use the symbol alone
  for the favicon. Check the silhouette at 16, 24 and 36 px.
- Keep the mark flat and proportional. Its color stays constant across verdicts.
  Hide decorative SVGs from assistive technology. Give a symbol-only home link
  the accessible name “VerdictTrail”.

## Color

Use roles throughout the interface. The logo has its own fixed colors above.

| Role | Light | Dark |
| --- | --- | --- |
| Page | `#FFFFFF` | `#151F2D` |
| Primary text | `#172538` | `#EDF4FF` |
| Secondary text | `#536579` | `#AFBDCE` |
| Divider | `#DFE5EA` | `#334254` |
| Subtle surface | `#F5F8FA` | `#1D2939` |
| Passed / ready, foreground and fill | `#006B60` / `#E4F6F1` | `#66E1C5` / `#173B3B` |
| Failed, foreground and fill | `#B63728` / `#FFF1EE` | `#FF9989` / `#432C30` |
| Unverified / caution, foreground and fill | `#885108` / `#FFF5DC` | `#FFCF74` / `#433927` |

Text that needs attention takes a tone. It also has an icon or words that say why.

- **Failed:** errors, failed values and the causes of a run whose badge has this tone.
- **Caution:** an unavailable approval, a pending human approval, stale or missing data,
  uncommitted changes and a run that was not found.
- **Passed / ready:** confirmations, such as “Decision saved.”
- **Neutral:** plain facts, counts, “Changed” in a comparison and “Independent review: none
  recorded”, which every run shows. A tone that is always there stops meaning something.

The selected criterion uses the subtle surface with a neutral bar. Its badge carries the status.

Forced colors remove fills and shadows. There, the active filter swaps the system colors of its text
and fill, and the bar of the selected criterion is a border in the text color. `SelectedItem` can be too
pale against the page. Neither mark depends on focus.

Use navy `#102032` for the header, `#F2F7FC` for its text and `#A8B9CC` for
context. Header buttons use white text on `#20354B` and `#304963` on hover.

## Type and layout

Use `-apple-system, BlinkMacSystemFont, "Helvetica Neue", Arial, sans-serif`.
Reserve `ui-monospace, Menlo, monospace` for IDs, revisions, paths, test names,
reason codes and comparison values. Let long strings wrap anywhere.

| Element | Size | Weight |
| --- | --- | --- |
| Run title | clamp(29px, 2.5vw, 40px) | 650 |
| Criterion title | clamp(22px, 1.85vw, 30px) | 610 |
| Expected and observed values | clamp(22px, 2vw, 31px) | 600 |
| Region heading | 21 px | 610 |
| Section heading | 16 px | 600 |
| Body | 15 px, line height 1.48 | 400 |
| Navigation and actions | 14–15 px | 500–600 |
| Metadata | 14 px | 400 |
| Status labels | 13 px | 600 |
| Codes | 13 px | 400 |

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
4. Keep the other criteria visible on desktop. Pair the segmented progress
   bar with a count and each status with an icon and text. Use a check for
   Passed, a cross for Failed and an exclamation mark for Unverified.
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
