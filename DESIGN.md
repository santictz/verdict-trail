# VerdictTrail design

Santiago chose **Switchback (01)** and the second-round dashboard for M3. The dark
navigation rail keeps run history visible while the light reading area gives the
evidence room. Light is the default. The dark theme keeps the same hierarchy.

![Boundary defect with AC-01 selected](docs/design/verdict-trail-review-1440.png)

[Run list](docs/design/verdict-trail-runs.png) ·
[Dark theme](docs/design/verdict-trail-dark.png) ·
[1024 px](docs/design/verdict-trail-review-1024.png) ·
[360 px](docs/design/verdict-trail-review-360.png)

These are synthetic prototype captures. Use them for visual acceptance alongside
the [run review contract](specs/dashboard/run-review.md), which governs data,
states, routes and behavior. The Blazor implementation still needs visual review.

## Switchback

The folded V follows the path from a test to a verdict. Use the original 36 × 36
viewBox and preserve the triangular opening. Choose the file by the background
directly behind the mark. The rail always uses the dark-background version.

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

The rail uses navy `#102032`, text `#F2F7FC`, muted text `#A8B9CC`, dividers
`#2C4055` and selection `#20354B`. Use a 3 px mint `#64E1C0` selection bar.
Rail status icons use mint, coral `#FF978B` and amber `#FFD181`.

## Type and layout

Use `-apple-system, BlinkMacSystemFont, "Helvetica Neue", Arial, sans-serif`.
Reserve `ui-monospace, Menlo, monospace` for IDs, revisions, paths, test names,
reason codes and comparison values. Let long strings wrap anywhere.

| Element | Size | Weight |
| --- | --- | --- |
| Run title | clamp(29px, 2.5vw, 40px) | 650 |
| Criterion title | clamp(22px, 1.85vw, 30px) | 610 |
| Expected and observed values | clamp(22px, 2vw, 31px) | 600 |
| Section heading | 16 px | 600 |
| Body | 15 px, line height 1.48 | 400 |
| Navigation and metadata | 14 px | 400–550 |
| Code and status labels | 13 px | 400–550 |

Separate sections with whitespace and 1 px rules. Use 20–24 px between related
sections and 34–35 px between major regions. Keep corners modest (6–9 px).
Reserve tinted surfaces for selected rows, decisions and observed values.

- **Above 1160 px** use a 260 px fixed rail. Cap content at 1340 px with 4%
  horizontal padding. Give the criteria column 29% (285–365 px) and a 4% gap.
- **981–1160 px** use a 226 px rail, a 265 px criteria column and a 3% gap.
- **Up to 980 px** move the brand and Runs link into the header. Keep the
  variant and evidence origin visible.
- **Up to 740 px** stack the detail above the criteria and provide a keyboard
  jump to the selected criterion. Keep expected and observed side by side
  when they fit. Stack long values before they cause horizontal scrolling.

## Reading a run

1. Show the current decision beside the run title. Keep the variant, source,
   revision, working tree state, specification version and test count in view.
2. Explain the blocker in plain English. Include the supplied reason code,
   such as `criterion-failed:AC-01`. When the decision changes, show the
   recorded decision alongside the current one.
3. Lead with the selected criterion and its status. Keep expected and observed
   values aligned. Follow with Given, When, Then, the linked test, sanitized
   excerpt and evidence paths. Make the report path easy to find.
4. Keep the other criteria visible on desktop. Pair the segmented progress
   bar with a count and each status with an icon and text. Use a check for
   Passed, a cross for Failed and an exclamation mark for Unverified.
5. Distinguish readiness from human approval. Keep “Independent review: none
   recorded” visible until the product supplies an actual review.

### Prototype boundaries

The logo picker and demo labels belong to the prototype. The booking timeline
illustrates synthetic data only. Omit it from the generic viewer. Render supplied
values verbatim, including any units. Never add an HTTP prefix or infer a status
from a failure message. Use the contract's refresh and retry actions even where
the captures omit them.

## Visual acceptance

- Compare the rendered list and detail against the captures at 1440, 1024 and
  360 px. Check both themes, long excerpts and unavailable evidence.
- Navigate with Tab, Enter and Back. Use real links, mark the current item
  with `aria-current` and move focus to the newly opened heading. Keep focus
  visible and distinct from selection. Start with a 3 px `#388DED` outline
  and a 2 px offset. Verify contrast on the actual background.
- Check normal text at 4.5:1 or better and meaningful icons and focus indicators
  at 3:1 or better. Confirm decisions remain legible without color.
- Walk through the [M3 cases](docs/m3-handoff.md#cases-to-preserve). In
  particular, five passing tests with a missing link must still read as blocked.
