# Handoff · Dashboard and agent workflow

[Ownership](../AGENTS.md) · [Roadmap](../ROADMAP.md) · [Architecture](decisions.md) · [M3 history](m3-history.md) ·
[M4 verification plan](m4-verification.md) · [M4.1 plan](m4-1-plan.md)

## Current state

M3, M4, M4.1 and [M5](../ROADMAP.md#m5-public-release) are complete. The first slice of M5, the
[approved checks](#approved-checks), was merged with PR #82 (`af398b6`). The second one, the
[other test frameworks](#other-test-frameworks), was merged with PR #83 (`e6c6efb`) and PR #84 (`2a54ff4`). The contract of the third one, the
[NuGet tool](#nuget-tool), was merged with PR #86 (`320676e`), and its code with PR #87 (`95023c5`), PR #88 (`0c1e44a`) and PR #89 (`3978c9b`).
The [weak tests](#weak-tests) landed in PR #91 and PR #95 (`56ade64`).
[Guard and attempt in other repositories](#guard-and-attempt-in-other-repositories) was merged with PR #96 (`f750d43`) on 2026-12-27.
The [user guide](#user-guide) was merged with PR #98 (`fb0f185`). The [launch](#launch) ended on 2026-12-28.

| Milestone | Closed by Santiago | Main | Record |
| --- | --- | --- | --- |
| M3 | 2026-12-23 | `6152e30` | [History](m3-history.md#close-of-m3) |
| M4 | 2026-12-25 | `e32a96c` | Its five checks and [a recorded session](../recordings/adjacent-booking/recording.json) that can be replayed without a model |
| M4.1 | With the merge of PR #76 | PR #71 to #76 | Its [plan](m4-1-plan.md), the [review of what is public](public-review.md) and the [skills and the agent](../specs/agent-workflow/roles.md#first-use) |
| M5 | 2026-12-28 | `ee80977` | The six steps of the [launch](#launch), with the package on [nuget.org](https://www.nuget.org/packages/verdict-trail) and the [landing](https://verdict-trail.santiagocortez.com.ar/) |

Santiago accepted the design of the dashboard on 2026-12-21, and confirmed it on 2026-12-25. The change to the
[comparison choice](m3-history.md#after-closing-m3) was accepted on 2026-12-23. On 2026-12-25 Santiago chose the
painted trail among the alternatives for the landing. The landing and the dashboard have it, and he accepted how both look.
On 2026-12-26 he replaced it with the [five tracks](#five-tracks). On 2026-12-28 he approved [variant F](#identifiers-on-the-landing) for the landing.

## Next

| Owner | Work |
| --- | --- |
| Santiago | Review and publish the [letters in the middle of the tracks](#letters-in-the-middle-of-the-tracks), and look at them on his iPhone |
| Santiago | Choose what comes [after M5](../ROADMAP.md#after-m5). Nothing is planned yet |

## Launch

In this order, because the README, the guide and the landing give the command of the package [only once it is published](../specs/verify/nuget-tool.md#acceptance-checks).

1. **What is public since 2026-12-25.** [Reviewed](public-review.md#before-the-launch) on 2026-12-27 up to `fb0f185`. It found no secrets and no new private data.
   Neon asked for corrections at `38a7714`, and passed it at `0113a07` with one of wording, which this text has.
2. **Try it on Windows first.** Santiago decided it on 2026-12-27, because a published version cannot be replaced. He runs the demo, the guide with the installed
   package, the dashboard and the suite on his computer, at `fb0f185`. He did it, and [three things failed](#windows). PR #101 corrected them and added a job on Windows to CI.
3. **Prepare the release candidate**, which is one exact commit of `main`. The guide and the readme inside the package say what was tried on Windows. The
   [review](public-review.md#before-the-launch) covers what changed after `fb0f185`. CI passes on that commit. The demo gives its three scenarios from a clean checkout, and the
   walkthrough of the guide is repeated with the package built from it, in a repository with a suite that is not xUnit v3.
   - **Done on 2026-12-27 for `9a1f0ad`**, the merge of PR #101. That candidate is not published: Santiago chose to correct the end of the dashboard first, so this step was repeated. CI passed on Linux and Windows. The demo gave 3 of 3 from a clean clone, on macOS. The commit in the package is the same.
   - The walkthrough used NUnit on VSTest, on macOS: `verify`, `check`, `verify --approval`, `guard` and `attempt`, with good code, with a defect, with a changed test and outside the scope. The results were
     those of the guide. The dashboard listed those runs in Chrome, without errors in the page, and ended with Ctrl+C. No decision was saved in it.
   - That file, which is not the one to publish, is `verdict-trail.0.3.0-preview.1.nupkg`, SHA-256 `69d3bfb4bfe0867d75cffae8cd5d1fb4bb13f377a400d4a39eebd8b2ebd5a0ee`.
   - **A computer that already had a local `0.3.0-preview.1` can run the old one.** It happened in the first walkthrough, which does not count: .NET keeps the place of each version in
     `~/.dotnet/toolResolverCache`. The second one used its own folders.
   - **Repeated on 2026-12-28 for `8d75f61`**, the merge of PR #102, with the same demo and walkthrough on macOS and the same results. CI passed on Linux and Windows. The installed dashboard ended with
     Ctrl+C in less than 0.1 seconds, six times of six with a page open in Chrome.
   - Santiago tried that same file on [Windows](#end-of-the-dashboard), and it passed.
   - The approved file has SHA-256 `90990202d7b2b200706d549fd68aed5825cdce1f9d626bf2bf94c38b82cafc4d`. It has the same name and number as the first one.
4. **Publish the package.** Santiago approves the exact version and commit, and uploads the file on the page of nuget.org, so no key is kept anywhere.
   - **Done on 2026-12-28.** He approved `0.3.0-preview.1` from `8d75f61`, and uploaded it. It is on [nuget.org](https://www.nuget.org/packages/verdict-trail/0.3.0-preview.1).
   - The 67 files of the published package are the same as those of the approved file. nuget.org added its signature, so the SHA-256 of the whole file is another.
   - It was installed from nuget.org with the command of its readme, on macOS, in a new folder with its own caches. The walkthrough of the guide gave the same results. It was not installed from there on Windows or Linux.
5. **After it is on nuget.org:** the badge, and the command to install it in the README, the guide and the landing. PR #104, on base `8d0de17`, merged at `c2ea0ea`.
   The [contract of the landing](../specs/landing/page.md) and its checks changed first.
   - One check compares the commands of the three with those of the readme of the package. It failed before the change.
   - The button that said "Run the demo" says "Try it", because that section now installs the package first and then shows the demo.
   - On macOS, with its own caches: the two commands, `dotnet tool restore` and the Bash command that reads `toolRevision` were run with the package of nuget.org. `scripts/landing-browser.js` passed in Chrome.
     `scripts/check.sh` passed at `98221fc`: 1,952 tests, 1,943 passed and 9 skipped, and the demo 3 of 3. It was not run again after the fixes of the review.
   - Neon's first round, on `8d0de17..154b73a`, passed with five low findings, all fixed at `872eb2b`. The check accepted another source after the command, the guide read the package before restoring it, the README ran
     the local tool without `dotnet`, the contract did not name the link to the guide, and two links were grey. The check failed with the first and the third error. After the fixes, `UsageTests`, the checks of
     the scripts and `scripts/landing-browser.js` passed, and the last section was looked at in 3440 px.
   - Not checked: the PowerShell command that reads `toolRevision`, and the whole walkthrough with the new text.
6. **Open the landing** in a subdomain of Santiago's site, `verdict-trail.santiagocortez.com.ar`. He chose it on 2026-12-27. **Done on 2026-12-28.**
   - The [contract](../specs/landing/page.md) and its checks changed first, in PR #106 on base `c2ea0ea`, merged at `ee80977`. The page has no robots tag. The Worker sends `noindex` in every answer, and only the one written with
     `node scripts/landing-preview.mjs --index` leaves it out, for `https://verdict-trail.santiagocortez.com.ar/` exactly.
   - The new check and the one that changed failed before the change. Each of three deliberate faults made one of them fail: every path open, open without the option, and a robots tag in the page.
   - On macOS, `scripts/check.sh` passed at `480f569`: 1,952 tests, 1,943 passed and 9 skipped, and the demo 3 of 3. It was not run again after the fixes of the review.
   - Neon's first round, on `c2ea0ea..480f569`, did not pass, with two medium findings and two low ones, all fixed. With `--index`, a run in the address, `http` and other ports could also be listed. A misspelled option was
     ignored, and this text did not say which checks ran. The Worker now compares the whole address. The checks of those cases failed before the fix, and `node --test scripts/*.test.mjs` passed after it, 48 of 48.
   - Not run: `scripts/landing-browser.js`, because the only change in the page is the tag. The round on the fixes, `480f569..559746b`, passed with a low finding that stays
     open: an empty argument (`""`) is not an error. It gives a Worker with `noindex`, so it opens nothing.
   - Then Santiago approved each public step, from `ee80977` with CI green on Linux and Windows. The Worker `verdict-trail-demo` has the landing, and he accepted how it looks. The subdomain is a custom domain of that same Worker.
     Last, the version written with `--index` was published. Its id is `245e9edb-13a6-49cd-afc2-8e3e376abf74`. The one before the launch, to go back, is `faab6155-67ef-4652-a703-c2b711db55db`, from `03f43e2`.
   - Checked on the public addresses: every file is the same as in `ee80977`, and only the final address has no `noindex`. A run in the address, `/index.html`, port 8443 and the preview have it, and `http` redirects to `https`.
     `scripts/landing-browser.js` passed in Chrome on both addresses, before the header was opened. That last step changed no file of the page.
   - For some seconds after publishing, Cloudflare answers some requests with the version before. Compare again before saying that something is wrong.
   - Cloudflare adds a `robots.txt` that the Worker does not have. It has only comments and closes nothing.
   - Not checked: a real phone, Safari, Firefox, and whether a search engine already lists the page.

## Identifiers on the landing

Base `329b447`, branch `feat/landing-track-evidence`. Santiago approved variant F of an interactive prototype. Then he asked for a last picture with the look and the scale of the opening, and for the new
picture at every address that shows a preview. The [contract](../specs/landing/page.md) changed first.

- **Landing:** the mark with the cut in the header and the footer, AC-01 to AC-05 on every track, the dashed claim and the note of the agent, the claim of AC-01 that goes back once its blue gets to the block, and the movement
  between 40% and 86% of a longer scroll. The identifiers of the still pictures are SVG text, so they are there without JavaScript.
- **Last picture:** the same render of a complete run, now as wide as the opening from 1346 px. It was not rendered again, because Blender was not at hand. Its identifiers come from the edges of the default camera
  of the scene, computed apart and compared with the picture.
- **Previews:** `scripts/landing-share.js` draws the card and the README picture from the page. Two runs gave the same bytes. The card has a new address, and the first one is another name of it in the Worker.
- **Controls:** `scripts/landing-identifiers.js`, by hand, in one or two minutes. It failed before the change and with five deliberate faults: a claim that goes back early, the other claims that go back too, no white identifiers, one out
  of its track, and a smaller last picture. The first version of the check missed the early claim. A test fails if the opening changes and its captures do not.
- **First review**, on `329b447..10ff9e8`: it asked for changes with three high findings and a medium one. All were reproduced and accepted.
  - The identifiers of the still tracks were dark blue in Chrome and Firefox. In WebKit they were white, and the check read the style of the opening and not what is seen. It now reads the pixels, also without JavaScript.
  - The check of the 1200 × 630 pixels of the card was lost with another one. It is back, and the README picture has its own. A card of 2400 × 1260 makes it fail.
  - In wide windows AC-01 was cut, and the note of the agent was over the tracks there and in almost square ones. A wide window now looks at the tracks from the left and lower, and an almost square one has the view of a phone. The view
    of 1440 × 900 and 390 × 844 is the approved one. Only the note moves a little at 1440 × 900, because its corner was over the track.
  - The last picture was wider than the opening in low windows.
  - The new checks also found a step over a track in windows from 1.15 to 2.5 times as wide as high, and in the still tracks from 1001 to 1024 px. Both are corrected.
  - "AGENT" stays in capitals, as in the prototype that Santiago approved.
- **Checked on macOS after the corrections:** every part of `scripts/landing-identifiers.js` in Chrome, and in WebKit the pictures and the 21 windows, in parts and not in one run. Also `scripts/landing-preview.test.mjs`, and in
  Chrome the scroll at 360 and 1440 px of `scripts/landing-browser.js`, without its contrast. In Firefox the white letters were only looked at in a capture without JavaScript, because the script did not end there.
- **Not checked here:** the complete `scripts/landing-browser.js`, `scripts/check.sh`, a real phone and the cost of each frame. The dashboard, its mark and the icons did not change.

### Letters in the middle of the tracks

Base `9fd63bb`, branch `fix/center-static-track-labels`. Santiago saw on his iPhone that the letters of the opening and of the last picture were at the upper edge of their tracks. The
[contract](../specs/landing/page.md#pictures) changed first.

- **Two causes.** His iPhone shows what WebKit draws at 402 px without `dominant-baseline: central`: letters about 25% of the width of the track too high. Why his Safari does not follow it is not known.
  Apart from that, in every browser the letters were 2% to 10% too high, more on the far tracks, because their place came from the upper face of the track and not from all that is seen of it.
- **Correction:** the text is placed by its baseline, with the height of the capitals of Geist Mono. `docs/design/tracks/labels.mjs` calculates the middle and the direction from the rounded profile of the scene, along the whole word.
  The size of the letters, their order and the tracks that move did not change. The still tracks of the section with reduced motion use the same letters, so they are corrected too.
- **Card and README picture:** drawn again, twice with the same bytes. The card is `verdict-trail-share-df62d72f.jpg`, and its two earlier addresses are other names of it in the Worker.
- **Controls:** `scripts/landing-centering.js`, by hand, in less than a minute, compares the pixels of 90 identifiers at 402, 1024 and 1600 px, with and without the property. All 90 failed before, in Chrome and in WebKit.
  In CI, `scripts/landing-preview.test.mjs` fails if the page needs such a property, if a label is not where the scene puts it, or if an earlier address is lost. It failed with a label moved by hand, another geometry and no alias.
- **Checked on macOS:** the 90 in Chrome, WebKit and Firefox, at most 2% from the middle at 1024 and 1600 px, and at most two pixels of the screen on the phone. Also `scripts/landing-preview.test.mjs`, and in Chrome the pictures that do not
  move of `scripts/landing-identifiers.js`.
- **Not checked here:** a real iPhone, the tracks that move, the complete `scripts/landing-browser.js` and `scripts/check.sh`. Next: the complete browser suite, then Santiago on his iPhone.

## Card for shared links

Base `cd77fa2`. When Santiago added the landing to LinkedIn, the site had to guess the title and the picture, and found no description, because the page had no tags for shared links. The
[contract](../specs/landing/page.md#content) changed first. The page now has them, with the picture made for this on 2026-12-26, which moved from `docs/design` to `landing`.

- The new check and the one that lists the served files failed before the change. Each of four deliberate faults made the new one fail: a relative address, another title, a size that is not the one of the
  file, and a file of another size.
- On macOS, `scripts/check.sh` passed at `d2d9e05`: 1,952 tests, 1,943 passed and 9 skipped, and the demo 3 of 3. `node --test scripts/*.test.mjs` passed 49 of 49, and `scripts/landing-browser.js` passed in Chrome.
- Neon's first round, on `cd77fa2..f7bd0e7`, passed with three low findings about the check, all fixed. It left out the addresses inside the tags, took `name` for `property`, and looked for the picture only
  in the page and not in its styles and scripts. Four faults, one or two for each, passed before and fail now. Then `main` was merged, with PR #105. On macOS only the checks of the scripts ran again.
- Published on 2026-12-28 from `fe0362a`, with `--index` and the approval of Santiago. The version of the Worker is `522094b6-9fd1-4a2f-821a-83ea6e2fe2ea`. The one before, to go back, is
  `245e9edb-13a6-49cd-afc2-8e3e376abf74`. On both addresses the files were the same as in `fe0362a`. The final page came without `X-Robots-Tag`. The same page with a query, `/index.html`, the picture and the
  first page of the preview came with `noindex, nofollow`. On the final address `scripts/landing-browser.js` passed in Chrome, and LinkedIn drew the card with the title and the picture.
- Not checked: how other sites draw the card.

## List of reasons in the dashboard

Base `7752d4d`, PR #115, merged at `1caff83`. Santiago saw on Windows that the arrow of the list of blocking reasons touched its border, and asked to look at every control.

- **Two defects, both in that list.** Chrome put the arrow at the border, as in the picture that Santiago took on Windows, and the text further in than in the search. Safari ignored the height, so the list had 23 px beside the 39 of the search.
- **Correction.** The page draws the arrow, as its other icons, and the list has the height and the inner space of the search. It is still the list of the browser, with its keyboard and its options.
- **Looked at and not changed**, in Chrome, Firefox and WebKit, in both themes, at 360 and 1440 px: the verdict filters, the search, the unreadable files, Refresh, the theme, the reason of a decision with and without its error, Approve and
  Reject. After the merge, also Swap, Clear filters, Clear search and Retry. Only in Chrome: the cross of the search, the pages and the choice of a run to compare. The corrected list was looked at in the three browsers.
- **Control:** `scripts/verdict-trail-visual.js` compares the list with the search at 360, 1024 and 1440 px. It failed in Chrome and WebKit before the correction, and passes in both. It is run by hand, not in CI.
- **Not changed here:** the [notice of a lost connection](#notice-of-a-lost-connection).
- **Checks:** `scripts/check.sh` passed on macOS at `a1cbfeb`, with 2,125 tests, 2,111 passed and 14 skipped, and the demo 3 of 3. Neon's first round, on `7752d4d..a1cbfeb`, passed with three low findings. What this text left out is now here. The visual
  check does not see a change of the vertical space, an arrow without size or that takes the click, or a list wider than the window. That stays open.
- **Not checked:** the correction in Edge and on Windows, forced colors, a screen reader, and the visual check in Firefox.
- **Not in** the second preview, `7752d4d`.

## Website of the package

Base `1caff83`, PR #116, merged at `329b447`. On nuget.org, "Project website" of `0.3.0-preview.1` opens this repository, which has its own link there, "Source repository". Since `0.3.0-preview.3` it is the landing. `0.3.0-preview.2` was packed before, and a published version cannot be changed.

- **Checks:** `SaysWhatItIs` failed with the old address. `scripts/check.sh` passed on macOS before the rebase on `1caff83`, with 2,125 tests, 2,111 passed and 14 skipped, and the demo 3 of 3. CI passed after it on Linux and Windows. Neon's first round, on
  `1caff83..f856b8d`, passed with four low findings about these texts, corrected with the [notice of a lost connection](#notice-of-a-lost-connection).
- **Not checked:** the PowerShell command of the guide with the new version, and how nuget.org shows the new website.

## Third preview

Base `5a4feea`. `0.3.0-preview.3` takes the changes made after `7752d4d` to the users: the [list of reasons](#list-of-reasons-in-the-dashboard), the [notice of a lost connection](#notice-of-a-lost-connection) and the
[website of the package](#website-of-the-package). Santiago asked for it on 2026-12-28. Nothing changes in Core, in Workspace or in the code of the commands.

- **In this part:** the number and the notes. `SaysWhatItIs` failed with the number alone, and passes with the notes.
- **Saved evidence**, tried on macOS with the published `0.3.0-preview.2` and a package of this part: `check` of the new version accepts the evidence of the one before on the same code. After `dotnet tool update` it is
  `evidence-stale`, because `dotnet-tools.json` changed. The notes say so.
- **Review:** Neon's first round, on `5a4feea..101f47a`, asked for changes with four findings, all accepted. The notes did not name `toolRevision`, as the first notes of the second preview, and were not precise about the approval. They are written
  again, and `SaysWhatItIs` now asks every version for what an update needs. It failed with the notes before. The others were about this handoff.
  The second round, on `101f47a..b830431`, passed with one low finding: the notes said to run `verify` before `approvedRevision` is written. Santiago asked to correct the order.
  The third round, on `b830431..7305064`, passed with one low finding that stays open. The notes do not say that the judge has to be at the new `approvedRevision`, nor that their last step is only for those who use `verify`.
- **Checks of the part**, PR #119, merged at `cc0c545`: `scripts/check.sh` passed on macOS at `7305064`, with 2,125 tests, 2,111 passed and 14 skipped, and the demo 3 of 3. CI passed on Linux and Windows.
- **The candidate is `cc0c545`**, SHA-256 `8373cf55fd8ecde18bc61db91eb04b0329419c320bafe795faecca992005c27d`. On macOS, the demo gave 3 of 3 and the walkthrough of the guide what it says. An update from the published `0.3.0-preview.2` with the steps of
  the notes worked, also with `--approval`, `guard` and `attempt`. The dashboard ended 6 of 6 times with 0, in 57 to 84 ms. The [review](public-review.md) of what changed after `7752d4d` found nothing private.
- **On Windows 11**, the ten checks gave what was expected, with PowerShell 5.1, Git 2.56.1, the SDK 10.0.405, Chrome and Edge. Santiago opened the list with a click on its arrow in both browsers and themes. Three ends with a page open took from
  71 to 74 ms. A script sent their Ctrl+C.
  - **Not seen there:** the question of the browser before it leaves a page with an unsent reason, because the extension that drove Chrome answers it. The report does not describe how the list looks in Edge with the light theme.
  - **Open:** after Approve, the panel says "Human approval pending" and "Decision saved." together for about 0.4 seconds, measured once. The panel did not change since the second preview, where it was also seen.
    [Corrected](#approval-pending-after-a-save) after this preview.
- **Published on 2026-12-28.** Santiago approved `0.3.0-preview.3` from `cc0c545` and uploaded it. It is on [nuget.org](https://www.nuget.org/packages/verdict-trail/0.3.0-preview.3). Its 67 files are the ones of the approved package, and nuget.org added its signature.
  Installed from there on macOS with an empty cache, `verify`, `check`, `verify --approval`, `guard` and `attempt` gave what the guide says.
  - **Not checked from there:** `dashboard`, `weak-tests`, the PowerShell command of the guide that reads `toolRevision` with this version, and the installation on Windows or Linux.
- **After it**, done in PR #121, merged at `cce6c85`: the version in the two commands of the [guide](user-guide.md) that read `toolRevision` and in the [contract of the package](../specs/verify/nuget-tool.md), and the [review](public-review.md) of what became public.

## Second preview

Base `48a3dde`. `0.3.0-preview.2` takes the corrections made after `8d75f61` to the users: [links in the hash](#links-in-the-hash), [names that are not UTF-8](#names-that-are-not-utf-8),
[files that go away](#files-that-go-away) and [decisions saved at the same time](#decisions-saved-at-the-same-time). Evidence of the first preview is stale with it.

- **In this part:** the number, and notes in the package of what changed. `SaysWhatItIs` checks that the notes start with the number of the version, so they do not stay in the next one. It failed without the notes, and with notes that start with the number before.
- **Review:** Neon's first round, on `48a3dde..225f349`, asked for changes with six findings, all accepted. Two notes said more than the tool does: the dashboard gives two possible causes and not the cause, and a name that is not UTF-8 does
  not always end with 3. The notes are written again from the contracts. The others were about precision, `toolRevision` after an update, and this handoff.
  The second round passed with three low findings. Two notes stayed slightly imprecise with the agreement of Santiago: `attempt` and links, and the general message of the dashboard, which does not name the file.
- **Checks of the part**, PR #114, merged at `7752d4d`: `scripts/check.sh` passed on macOS at `53a4366`, with 2,125 tests, 2,111 passed and 14 skipped, and the demo 3 of 3. CI passed on Linux and Windows.
- **The candidate is `7752d4d`**, SHA-256 `bba19e5f8af2190dee9f6f1e6fd981fefa18c138a318fa00cb95c4bfc9161648`. On macOS, the demo gave 3 of 3 and the walkthrough of the guide what it says. The dashboard ended 6 of 6 times with 0, in 55 to 106 ms.
  Evidence of the published `0.3.0-preview.1` was `evidence-stale` after the update, and a new run was ready for review. The [review](public-review.md) of what changed after `8d75f61` found nothing private.
- **On Windows 11**, Santiago's ten checks gave what was expected, with PowerShell 5.1, Git 2.56.1 and the SDK 10.0.405. Three ends with Ctrl+C and a page open took from 0.05 to 0.06 seconds. They did not force the page to connect again. Seen once and not investigated:
  just after "Decision saved." the panel still said "Human approval pending", and a few seconds later it was right.
- **Published on 2026-12-28.** Santiago approved `0.3.0-preview.2` from `7752d4d` and uploaded it. It is on [nuget.org](https://www.nuget.org/packages/verdict-trail/0.3.0-preview.2). Its 67 files are the ones of the approved package, and nuget.org added its signature.
  Installed from there on macOS with an empty cache, the walkthrough gave what the guide says. For some minutes after the file could be downloaded, `--prerelease` still installed the version before.
- **After it**, done in PR #116: the version in the two commands of the [guide](user-guide.md) that read `toolRevision`, in the README and in the [contract of the package](../specs/verify/nuget-tool.md), and the [review](public-review.md) of what became public.

## Notice of a lost connection

Base `329b447`, PR #117, merged at `5a4feea`. When the dashboard stopped with the page open, the page showed the notice of Blazor, with another font and always light. Santiago asked to change it on 2026-12-28.

- **What it does:** the page has its own notice, in its type and theme, with the command that starts the dashboard. The [contract](../specs/dashboard/run-review.md#states-to-cover) has what it says in each moment. Blazor still decides when to try.
- **Review:** Neon's first round, on `329b447..0529791`, asked for changes with seven findings. The high one is not accepted: it said that the countdown never shows, and it shows in Chrome, Firefox and WebKit, because Blazor keeps the first class when it adds the second.
  The control now looks for it. The others are corrected. After Try again found another dashboard, a person who stayed to keep an unsent reason saw the wrong text and was asked again at each return to the tab. In Chrome, Try again lost the focus. The notice covered the
  reason, so it could not be copied: now it lets the page be used once the dashboard is back.
  The second round, on `0529791..18a175d`, passed with two low findings that stay open. In that last state the notice can cover the end of a page that cannot scroll further. The control does not check that the notice covers the page, nor two of its texts,
  and leaves little time for the return to the tab.
- **Control:** `scripts/installed-dashboard.mjs` stops the dashboard with the page open and looks at the text, the countdown, both themes and Esc. Then it starts the dashboard and uses the page. Last, it tries again by hand with an unsent reason. It did not pass with the notice
  of Blazor, nor with each of the two errors of Try again. It passes on macOS in Chrome, and the job of CI on Windows runs it with Edge.
- **Tried by hand** on macOS, in Chrome, Firefox and WebKit, with a real dashboard: the countdown, Esc, the return of the focus, Try again with and without the dashboard, and an unsent reason. The state in which Blazor stopped trying was set by the test, without waiting the
  minutes that it takes.
- **Checks:** `scripts/check.sh` passed on macOS at `18a175d`, with 2,125 tests, 2,111 passed and 14 skipped, and the demo 3 of 3. CI passed on Linux. On Windows the first run had one error, in a test of
  [saved decisions](#decisions-saved-at-the-same-time), and the second passed.
- **Not checked:** a screen reader, forced colors, and the return to the tab with a real change of tab.

## Links in the hash

Base `90012f0`. In the hash of the code, a symbolic link was equal to a file whose content is its target. If an approved file was replaced by such a link to other code, `check` still accepted the evidence.
`0.3.0-preview.1` has it.

- **The correction** is [ADR-019](decisions.md#adr-019--tell-a-link-from-a-file-in-the-hash): links have a mark, and the hash starts with its version. Santiago chose that every hash changes, so each repository has to run `verify` and approve again once.
  The first plan kept the hash of the repositories without links. Astra's critique of that plan found that old evidence of a link would then be equal to a new file.
- **Checks 26 and 27** of the [NuGet tool](../specs/verify/nuget-tool.md#files-and-the-first-run) failed before the correction. Their tests together also detect a missing mark, a mark in only one of the two readings, and a missing version. The test of check 27 has no links, so alone it detects only the last.
- **Review.** Astra's first round, on `90012f0..5056305`, did not pass. The hash was right, but the dashboard, its contract, the README and the guide said that a stale run means changed code, which is false after an update of the tool. Check 6 had the same
  mistake. Corrected in the five places. The second one, on `90012f0..2dac213`, did not pass either: the comparison of two runs said the same with other words, one rule still called old evidence valid, and the README named the earlier hash by
  a version that a build of this branch also has. Santiago asked for a third round.
  It passed, on `90012f0..958e5bd`, with two low findings about the documentation, corrected: what each check detects, and that imported evidence does not become stale.
- **Without a test of its own:** a whole `verify` while a link and a file change places, and a saved approval of a link that becomes a file. The parts of both have tests.
- **Not covered:** names and targets that are not valid UTF-8, in the hash and in the copy of the approved suite. Read in the code, not reproduced. It needs Linux for the names, and its own pull request. The tests with links are skipped on
  Windows, and the kind of a Windows link, to a file or to a folder, is not in the hash.

## Names that are not UTF-8

Base `3e0290a`. .NET gives a name or the target of a link as text, with U+FFFD in the place of each byte that is not valid UTF-8. An edit of a file with such a name left the hash as it was, two links to different places could have the same hash, and
an `--approval` through such a link was read from another file. `0.3.0-preview.1` has it.

- **The correction** is [ADR-020](decisions.md#adr-020--refuse-names-and-targets-that-are-not-valid-utf-8): the tool stops and names the path. Astra's critique of the plan added `attempt`, `weak-tests` and the paths of the options, and kept the contract of `--approval`.
  The version of the hash stays at 2, because no published package makes it.
- **`SymbolicLink`** in Workspace is the only reader of a target. `RunCode.ReadToCompareAsync` is the only reading that keeps such names, for `ApprovedVerifier`, which blocks on them.
- **Checks 28 to 31** of the [NuGet tool](../specs/verify/nuget-tool.md#acceptance-checks) and 13 of the [attempts](../specs/agent-workflow/attempts.md) failed before the correction. The part of 31 about one run and the valid targets of 29 passed before it.
- **Control.** `TheseLookForALink` and `ReadsNoTargetOfALink` list, in the compiled CLI, Workspace and dashboard, each method that asks .NET for a link, and `NoTargetIsReadWithReplacedBytes` looks in the sources for one that uses the target. Inside a method of that list, a
  target read with a pattern is not found if the number of calls stays the same. `TheseMakeTextFromBytesThatAreNotNamesOrTargets` has the list of each call of the CLI and Workspace that makes text from bytes with an `Encoding`, or asks Git for text, so a new one fails
  until someone says what it reads. `OnlyARunWithAnApprovalKeepsNamesThatCannotBeRead` keeps the other reading in one place. Deliberate faults in the paths of `attempt`, the options, the approved revision, `weak-tests`, a closed folder, the summary and the four expressions
  that the reviews name were each detected.
- **Review.** Astra's first round, on `3e0290a..3e99677`, did not pass, with six findings, all accepted. `--summary-file` was not checked, and `weak-tests` gave 2 for its manifest. `attempt` lost the path, and a file in a closed folder was called a link. A backslash in a
  name was printed as a slash, and the first control did not see the conversion that `SuiteCopy` had. Two had the same cause: `Repository.Resolve` said that any such link is invalid input. Now only `Options.RequiredIn` and `RealPath.OfOption` say it. That also corrected the
  suite, the files of the evidence and `artifacts/runs`, which the review did not name. `EveryPathOfTheHelpHasItsCase` compares the cases of the options with the help.
- **Second review.** Astra read `3e0290a..2af7fcb` and asked for changes, with five findings. `--summary-file` was checked in one place and written in another, so it also refused a path that works. A folder of the approved checks was taken for an option. The dashboard
  cut a long path before the byte to correct, and the control did not see a target read with a pattern. Those four are corrected.
- **Not reproduced: a closed file on Windows that counts as deleted.** Astra read it in the code of .NET. CI on Windows tried a closed folder, and a closed file in a closed folder. In both, Windows says that the file exists, and reading it stops. Santiago decided not to add code for it. `AClosedFolderIsNotAnEmptyOne`
  keeps both cases. Other combinations of permissions were not tried.
- **What that test found.** `verify`, `check`, `evaluate` and `weak-tests` ended with an unhandled exception when they could not read an ordinary file, also before this change. `Repository.ReadBytes` now names the file, with 3. The 17
  cases of `AFileWithoutPermissionToReadItIsNamed` run on macOS and Linux.
- **Third review.** Astra read `0d2d36f..0af91ce`, withdrew the finding about Windows and asked for changes, with five findings. All are corrected. The high one: the last step of `attempt` hashed `evidence.json` through any link, so it could end with 0 with evidence that `check` refuses. Both now use `Attempt.ReadEvidence`.
  The case was wider than the review said: a link to a file outside the repository did it too, and that one also runs on macOS. The others: an option in a closed folder gave 2 without the path, `global.json` could end with an unhandled exception, the dashboard cut a long path of one run, and the control did not know `GetDecoder`.
- **Why one was missing.** The compiled suite had the same defect as `global.json`. `ExistingFile` now asks for the name of the file in each reading and gives the 3 itself, so a caller cannot forget it. `FilesThatCanGoAwayAreReadInOnePlace` lists those that open a file in another way, and `TheseHashAFileWithoutLookingForLinks`
  those that may follow any link. Neither knows whether one of the listed methods stops handling its errors.
- **Fourth review.** Astra read `0d2d36f..bb76fbf` and asked for changes, with four findings. All are corrected. The medium one was there before this change: `File.Exists` says no when the folder is closed, so `verify` ended with 0 and evidence without the hash of the compiled suite. `ExistingFile` now asks for the attributes
  to tell a file that is not there from one that nobody may look at. The dashboard shows a path as Workspace wrote it, without a limit and without replacing a part that is equal to the path of the repository. The control of text made from bytes now knows `StreamReader` and `BinaryReader`. It is a list of ways, so one that is not in it is not found.
- **Base.** The branch started at `3e0290a` and has `main` at `0d2d36f` since the third review.
- **Only on Linux:** the cases with such a file on disk, because a Mac refuses to create it. CI runs them. On a Mac the same names come from the index of Git.
- **Not covered:** names found by listing the folders of the tool, and the two scripts that read the names of the documents of this repository.

## Files that go away

Base `8d0de17`, PR #105. A test of the dashboard failed once in CI, and the review of its correction found a defect of the tool behind it. `0.3.0-preview.1` has it. `0.3.0-preview.2` has the correction.

- **The defect.** The tool asked whether a file was there and read it afterwards. If another program deleted it in between, `check` ended with an unhandled error, and the dashboard said that access permissions were the
  problem. In both, the file now counts as deleted, as when it is missing a moment before. The contract is rule 2 and checks 23 and 24 of the [NuGet tool](../specs/verify/nuget-tool.md#files-and-the-first-run).
- **Measured with `check` on macOS**, while two programs wrote and deleted 80 files without pause: before, 9 of 306 runs ended with the error. After, none of 491. The others ended with 0 or 1.
- **The test** deleted its file while the last check still read it, so the notice came back. It now waits for that check. Two other waits could end before the last check started: with that start delayed on
  purpose, the old wait ended one check too early.
- **A run uses one state of the code.** `verify --approval` and `weak-tests` read the code twice, for the hash and to compare and copy it. A file that was there only for one of the two gave evidence ready for review of
  code that never ran. `0.3.0-preview.1` has this too, and the first correction made it easier to happen. Both readings now have to see the same files with the same content. If not, or if a file goes away
  while any command that runs a suite reads it, the command stops with 3 and names the file. `RunCode` is the only place that reads the code for a run.
  The same holds for `global.json`, the assembly of the suite and its reports, which counted as missing if they went away in that moment.
- **`attempt`** names the file in its problem when the code changes while the suite runs. In its last step it does so only when a file goes away while the hash is read, which has no test there. It does not name a report that goes away. When Git finds the change first, the problem says that the
  checkout is not exactly the candidate. The evidence that an earlier step saved stays, as its contract says, and the result is `stopped`.
- **In the message of a change**, a quotation mark in a name is escaped. One file named `a', 'b.cs` looked like two.
- **Controls**, each seen to fail with the original error. Three look at the compiled program, so names and spaces change nothing: the only places that may read a file directly, the only place that reads the code
  for a run, and the only tests that compare both counters of a page. They look at who calls, not at what is done with the result: they do not see a place that stops handling its error, nor a library that reads files.
  For what they do not see, tests delete a file in the exact moment and ask each reading of the code to stop, without a race, and another asks that a wait for two checks does not end with one.
  Also, a reading now gives a result that has to say what a file that went away means, and a list has the only places that take it for a deleted one. The end of a dashboard test deletes its folder only when
  every check and save ended.
- **Found here, corrected apart:** the hash of the code did not tell a file from a symbolic link. See [Links in the hash](#links-in-the-hash).
- **Reviews.** Neon read `8d0de17..a4199e8`, and Astra `a4199e8..05e6e28`, `05e6e28..c21c497`, `c21c497..29e51d2` and `29e51d2..583e3eb`. None of the five passed. Their findings are corrected, except the one above.
  Not reviewed: what came after `583e3eb`. Santiago decided that five rounds are the maximum.
- **Not covered:** the state of the code is not read in one instant, as before. A file that changes its name during a check can be missing from that check, and the next one finds it. The reading of the reports has a test, but no test
  makes a report or the assembly go away inside a whole run.

## Decisions saved at the same time

Base `3e0290a`. `FirstDecisionsAtTheSameTimeAreAllKept` failed in 5 runs of CI, only on Windows, with "database is locked".

- **Probable cause.** Only the library waited, and it tries again each 150 ms, so those that wait together try together and about one gets in each time. On macOS the slowest of 8 saves needed 1.1 seconds of the 2 that
  [the contract](../specs/dashboard/decisions.md#storage) gives, and with 16 or 32 some were lost. On Windows neither the time nor the step that found the lock was measured, so CI there is the proof.
- **Correction.** `DecisionStore.Open`, the only place that opens the database, sets the `busy_timeout` of SQLite to the same 2 seconds. On macOS, in 12 rounds each, the slowest of 8 saves needed 89 ms, of 16 needed 450 ms and of 32 needed
  1.6 seconds, and none was lost. A database that stays locked is still reported after 2 seconds. The contract does not change.
- **Tests.** Astra criticized the plan before the code: 32 saves in CI could be another intermittent test. So `SqliteItselfWaitsForALockedDatabase` asks for the setting, and failed before the correction. Two more cover a lock that ends and one that does not, and the
  second one failed with a wait of 1 second.
- **Review.** Astra's first round, on `3e0290a..4ca777f`, found no defect in the correction and asked for changes in the tests and here. The test of a lock that ends depended on the threads of the pool, so it could pass without a wait or stop without a defect.
  The setting is now asked for reading too. All are corrected.
- **Not covered:** a commit that waits for a reader.
- **Seen again on 2026-12-28**, once, in CI on Windows at `18a175d`, which has this correction: `AHistoryReadDuringTheFirstDecisionIsNotAProblem` ended with "database is locked" while it read. The next run passed.
  - **Probable cause, not confirmed on Windows.** A save keeps the database locked until the disk confirms three writes. On macOS, with each one delayed by 700 ms, the test failed 2 of 2 times with the same error in the same query. With 600 ms it passed 2 of 2.
    On Windows it had taken 11.9 seconds when it failed, and on macOS it takes 0.3. The log does not say how long the lock lasted or what was slow.
  - **Correction.** Criterion 20 said that this read never reports a problem, and Storage that a lock is reported after 2 seconds. Santiago chose on 2026-12-29 to limit criterion 20 to those 2 seconds. Only tests change.
    If a read waits at least 1.5 seconds and reports the lock, the test is skipped. It does not pass, because on such a disk it cannot see a read outside a transaction. On a normal disk it still detects that, 5 of 5 times.
  - **Review.** Neon's first round, on `cce6c85..a92f289`, asked for changes in the tests and here. Two more tests read while a decision was being saved, and now they wait until it ends. A new test reads a database that is locked for a moment.
    The second round, on `cce6c85..cfc48e3`, passed. Two low observations stay open: the new test can pass without a wait if its thread stops for more than 300 ms before it reads, and the skipped test does not check that the save was the slow part. Other tests cover both.
  - **Not covered:** `FirstDecisionsAtTheSameTimeAreAllKept` saves eight in a row, and on macOS it failed with 100 ms for each write. It can stop CI on a slow disk. It was the only one of the web tests that failed with 900 ms.
    `AnotherRunStartsEmptyAndNeverShowsTheResultOfTheFirst` also loads a run during a save. It did not fail in 11 runs with 700 to 1,500 ms, but by its code it could.
- **Merged** with PR #113 (`0d2d36f`), after Astra's second round passed. One low observation stays open: the test of a lock that ends can pass without a wait if the save stops for more than 300 ms right before it opens the database. Two other tests cover the wait.

## Approval pending after a save

Base `f1abce4`. The panel said "Human approval pending" next to "Decision saved." until the check that follows a save ended. The [contract](../specs/dashboard/decisions.md#on-the-run-page) already asked for that text only without decisions.

- **Cause.** The panel looked only at the history, and the page reads it again after that check.
- **Correction.** The page remembers that a decision was saved after it read the history, and says so to the panel with `Decided`. The moment when the row appears and the focus do not change.

| Place | What its contract asks for | Test |
| --- | --- | --- |
| Panel, right after a save | Not pending | `ApprovingKeepsTheRunOnScreenAndShowsTheSavedRow` |
| Panel, while a second decision is saved before the first row is shown | Not pending | `ApprovalIsNotPendingWhileASecondDecisionIsSavedBeforeTheFirstRowIsShown` |
| Panel, after a decision that an earlier visit sent | Not pending, without "Decision saved." | `ApprovalIsNotPendingAfterADecisionOfAnEarlierVisitIsSaved` |
| Panel, another ready run without decisions | Pending | The same |
| List | Not pending. It was right, because it reads the rows when a save ends | `TheListShowsTheLatestHumanDecisionOfEachRun` |

- The first three failed before the correction. The fourth failed when the page never forgot the saved decision.
- **Checks**, on macOS at `21d09e4` with this section still uncommitted: `scripts/check.sh` passed with 2,128 tests, 2,114 passed and 14 skipped, and the demo 3 of 3. In Chromium and WebKit, with the check after the save held, the code before said
  "pending" in 4 of 4 cases and the new one in none. That scenario was temporary and is not in the repository.
- **`scripts/late-decisions.mjs` does not work as it is.** It waits for an exact `git status` command, and the tool now gives Git more settings. A temporary copy that accepts them passed its 56 scenarios in each browser, 708 checks with no
  failures. The script is not corrected here.
- **Not covered:** a decision saved in another tab. This page does not know it until it checks again.
- **Next:** nothing here. Neon passed `f1abce4..0ea30e2` with three low findings, and Santiago approved the merge, at `7754c05`. One finding is corrected [below](#wording-after-the-third-preview). Two stay open: no test of the panel checks `Decided` directly, and the page keeps that value until it loads another run, which nobody can see.

## Wording after the third preview

Base `0ea30e2`, on top of the [approval pending after a save](#approval-pending-after-a-save). It corrects the four low findings of Neon in PR #121 and one of PR #123. No behavior changes.

- **Corrected:** what was run from nuget.org and what was not, the [website of the package](#website-of-the-package), the sentence of the README about the hash, the links of each version in the [contract of the package](../specs/verify/nuget-tool.md#publishing), and
  the parameters `Decided` and `NotSaved` in the [table of components](../specs/dashboard/run-review.md#components-and-state).
- **M5 was still open in two places of the README.** `scripts/closed-milestones.test.mjs` did not see them, because it looked only for work left for a closed milestone. Now it also looks for one that is said to be not finished, by its name or by a link to the
  roadmap. It failed with those two sentences and with nothing else.
- **Checks:** `scripts/check.sh` passed on macOS at `56d807f`, with 2,128 tests, 2,114 passed and 14 skipped, and the demo 3 of 3. After it, only documents, contracts and that control changed, so it was not repeated on macOS. CI runs it.
- **Review.** Neon's first round, on `0ea30e2..39fa3b4`, passed with four low findings, all accepted:
  - Four contracts still spoke of finished parts of M5 as the next ones, or said that [weak tests](../specs/verify/weak-tests.md#limits) had not been tried on two systems. They are corrected in `d03303a`.
  - The control did not see a closed milestone linked without its anchor, a link of the landing, or one named after an open milestone. It also took one milestone for another. Now it reads links as names and does not go past another milestone. It also looks for parts of a closed milestone that are still to come.
  - At `11a2641` it failed with the five sentences about M5 in three contracts, and with nothing else. The sixth, about the two systems, names no milestone, so no control covers it.
  - This document did not name the tests of documents. `scripts/closed-milestones.test.mjs` and `scripts/links.test.mjs` passed on macOS, 7 of 7, with this text.
- **Limit of the control.** It knows a list of expressions, so another way to say it can pass. When one expression follows two milestones, it only sees the nearest one.
- **Open:** no test compares the tables of components with the code.
- **Second round.** It passed on `39fa3b4..5b0b971` with three low findings. All are right and none is corrected:
  - A link whose text does not name the milestone is not seen after an expression such as the next slice, and one after the word "After" is reported by mistake.
  - A word such as `m3-handoff` between the milestone and the expression hides it.
  - The [end of the contract of weak tests](../specs/verify/weak-tests.md#outside-this-slice) says that the README, the landing and the readme of the package still have to change. They already did.
- **Next:** Santiago decides the merge, and whether those three are corrected.

## End of the dashboard

Base `9a1f0ad`, PR #102, merged at `8d75f61`. Santiago tried the package of `9a1f0ad` on Windows 11 on 2026-12-27, with PowerShell 5.1, Git 2.56.1 and the SDK 10.0.405. The ten checks gave what was expected: the
guide with an NUnit suite, the dashboard without runs, and `attempt` with a judge in CRLF and no `bash` in the PATH. PowerShell 7 is not on that computer.

- **Ctrl+C took 30 seconds with a page open**, also on macOS. The dashboard closes the connection of the page, and the page connects again before the port closes. Now it refuses those connections while it ends.
  - It depends on who is faster. In Chrome on macOS, with the limit lowered to 3 seconds, 7 of 12 ends reached it before the fix and none of 12 after it, which took at most 0.04 seconds.
  - A decision that was being saved while another program held the file was saved whole before the end, 2 of 2 times. One whose click came with the end was not saved, and the page did not say that it was.
  - `scripts/installed-dashboard.mjs` now asks for less than 5 seconds, but it also passed once without the fix. The test that always finds the error is `ShutdownTests`.
- **The tests added a folder to the PATH of the user on Windows** each time that they used another home of the SDK. The two places that did it now have the setting of the SDK that avoids it, and `ArchitectureTests` looks for that setting. Nobody has looked at the PATH of Windows after running them.
- `bash scripts/check.sh` passed on macOS at `ee99293`: 1,952 tests, 1,943 passed and 9 skipped, and the demo 3 of 3.
- Neon's first round, on `9a1f0ad..5f382ce`, passed with four low findings. The one of this document is corrected. The others stay: the control looks for the name of the setting and not for its value, `ShutdownTests`
  opens only the last of the two addresses that a page uses, and `447338f` leaves a test red until `580af07`, without saying so.
- **On Windows 11, with the package of `8d75f61`**, on 2026-12-28: six ends with Ctrl+C and a page open took from 0.11 to 0.18 seconds, a saved decision was still there after the next start, and `attempt` passed.
  - Those six do not prove the fix, because the first package also ended at once, two of two times. With clients that connect again on purpose, the first one took 15.13 seconds and the new one 0.17, in one run of each.
  - The page was in the browser of the Claude app. Chrome, Edge and Firefox were not tried there. In that trial, with the setting that the tests now have, the PATH of the user stayed the same.

## Windows

Base `4de041e`. Santiago tried `fb0f185` on 2026-12-27 on Windows 11 Pro, with PowerShell 5.1, Git 2.56.1 and the SDK 10.0.405. The demo, `verify`, `check`, `weak-tests`, folders with spaces and
accents, and Ctrl+C on the dashboard worked. Of the suite, 401 of 1,927 tests did not pass. Three were of the tool, and the rest were of the tests and that computer.

- **The dashboard listed no run.** Git shared the input that the dashboard reads and did not answer. Now each child process has [its own, already closed](../specs/verify/nuget-tool.md#the-dashboard).
- **An unchanged clone looked changed**, because Git writes CRLF there. Santiago chose to accept [only that conversion](../specs/agent-workflow/approved-checks.md#what-changed), of a whole file. The approved
  run and the judge always use the approved bytes.
- **`attempt` did not find Bash.** It now uses [the one of Git](../specs/agent-workflow/portable-judge.md#commands).
- The tests deleted folders with the read-only files of Git, which Windows refuses. There is one place to do it, and `ArchitectureTests` refuses any other. It was tried with the original error.
- The job of CI on Windows runs `scripts/check.sh` and `scripts/installed-dashboard.mjs` with Edge, on clones that Git converted to CRLF. The runner does not convert them by itself, so the first green run, at
  `2289d7d`, did not prove it. At `5d0dbb7` it passed: 1,946 tests, 1,305 passed and 641 skipped, almost all because a shell script stands in for the SDK or Git. Demo 3 of 3. The browser
  check did not pass with the shared input back, at `1283f44`.
- **Astra's first round, on `d0aa11a..83933ac`, did not pass.** Fixed: a Bash above the installation of Git could be used, evidence of `attempt` that was stale at once when the commit asks Git for CRLF, a
  test that could not see the wrong Bash, and a sentence that promised too much.
  - Not accepted here: `check` does not see a change in the permission to execute. [ADR-016](decisions.md#adr-016--hash-every-file-that-git-does-not-ignore) decided it, and it is a
    [limit](../specs/verify/nuget-tool.md#limits). It also does not see a file replaced by a link whose target is the text of that file. That is older than this change, and Santiago decides if it needs a slice.
- **Astra's second round, on `83933ac..61f3e8e`, did not pass.** It confirmed the other fixes and found one more way to the Bash of another program: a Git with `libexec` one folder higher. It is fixed: the
  folder has to have a `cmd\git.exe` too. A first fix asked for known names of the folder of the architecture, and the Windows job showed that this version of Git has another.
- **Astra's third round, on `61f3e8e..4041a80`, which Santiago asked for, did not pass.** That `cmd\git.exe` could be of another Git that has the one in use inside. Now it has to say the same folder of programs.
- **Astra's fourth round, on `4041a80..8ccfa83`, which Santiago asked for, did not pass.** Two folders of programs that differ only in case, where Windows distinguishes it, count as the same. It is not fixed: it also
  needs one Git inside the other, and an exact comparison could stop `attempt` in a normal installation, which was not tried. Santiago accepted the risk for `8ccfa83`, and PR #101 is merged.
- The Windows job also found the wrong Bash when the choice was taken out on purpose, at `81d98cf`: it ran the one of WSL.
- On macOS, the whole suite passed at `5d0dbb7` in separate groups. Later, the tests of the search for Bash.
- Not checked: PowerShell 7, the Bash of WSL, the stop hook on Windows, version 1 approvals on Windows, and the tests on a Windows account that cannot create symbolic links, where 16 did not pass.

## Wide windows on the landing

Base `4de041e`. Santiago saw the opening blurred and the tracks still in a 3440 × 1305 window on Windows. The opening stretched its 2000 px picture, and the
tracks only moved up to 2.5 times as wide as high. The tracks now move up to 4 times, set lower so the text stays off them, and the canvas has up to five million pixels
instead of three. A first version used the 2880 px render that the tracks had, and Santiago still did not see it well.

- **Pictures:** rendered again from [the scene](design/tracks/scene.py) at 3840 px with 256 samples and saved with quality 90. The opening keeps a 2000 px copy for smaller windows.
  The camera of the first renders was not written down. It was recovered from the coordinates of the tracks, and `scene.py` has it now. The last section has the default one.
- `scripts/landing-preview.test.mjs` passes 5 of 5 and `scripts/landing-browser.js` passes in Chrome on Windows, both in a clone without CRLF. With the CRLF
  that Git writes on Windows by default, two tests of the first one fail, also without this change, because they compare lines and hashes.
- In Chrome at 3440 × 1305 the pictures of 3840 px and of 2880 px take the same time per frame, measured in turns: from 7 to 13 ms, as the computer is more or less busy.
- Not reviewed, as Santiago asked. The public preview has these pictures since 2026-12-27, with the approval of Santiago.
- Next owner: Santiago, who accepts how it looks.

## User guide

Base `7c6a1e9`. [The guide](user-guide.md) is the first half of the last slice of M5. No behavior changed. The README and the readme of the package link to it.

- Its commands were run as they are written, on macOS with the SDK 10.0.404: the package built from a clone of `main`, installed with an empty cache in a
  new repository with an MSTest suite on VSTest, and then `verify`, `check`, `verify --approval`, `guard` and `attempt`. Correct code, a defect, a skipped
  test and a test changed to accept the defect gave the results that the guide shows. `weak-tests` gave `WEAK` for a test that checks nothing. The dashboard started and stopped with SIGTERM.
  This is the installed tool in a repository with a suite that is not xUnit v3, which the exit criteria ask for. Repeat it with the release candidate.
- **Found while trying it:** with a version number that was already installed, the SDK ran an older build of the package and did not say so. The guide asks for
  another number in each local build.
- `UsageTests` compares its examples with those of the readme of the package, which `PackageTests` runs.
- In another repository, an independent review cannot be recorded: `review-packet` and `review-record` read only version 1 approvals. The guide says so and
  explains how to keep it by hand. Santiago decides if that needs a slice.
- `scripts/check.sh` passed on macOS: 1,919 tests, 8 skipped, demo 3 of 3. So did the 45 tests of the scripts. Only documents changed after it, and CI passed on Linux at `b881649`.
- Neon's first round did not pass at `b881649`, with three medium and three low findings. Five were reproduced with the installed tool and fixed: what level 2 lets
  through, the name of a test in `results.trx`, the exit code of `guard`, which new tests block and one more cause of `UNVERIFIED`. The sixth did not happen: with SDK 10.0.404,
  `dotnet tool install` with a new number updates the tool. The second round passed at `4affa3e` without findings.
- Not checked: Windows, Linux for this walkthrough, and saving a decision in the browser from the guide.

## Guard and attempt in other repositories

Base `56ade64`. Santiago assigned implementation to Codex and review to Neon for this slice.
[ADR-018](decisions.md#adr-018--approve-the-application-and-the-verifier-separately) keeps v1 approvals and
records intact. The external workflow uses v2 only for guard and attempt.
The first Neon critique at `9519ea0` found six issues. The revised contract at `578bc3a` covers output
directories, the candidate script, mixed records, validation order, Git modes and script identity.

Neon's second round returned FAIL on `6811a2e`. The follow-up tests (`c3c3ad1`) and fixes (`6565253`)
cover solution paths, attempts folder precedence, isolated Git queries for quoted names and gaps in the
acceptance matrix. Santiago allowed two more rounds, which passed at `a08e845` and `9aca9c5`.

On macOS the clean run at `6811a2e` had 1,896 passes, eight skips and one failure. The review fixture
prompted before deleting read-only Git objects on a terminal. All four variants passed on a terminal
after the fixture fix. The 57 portable tests passed after the follow-up, as did the installed NUnit
cases (including a broken secondary project), the replay regression and all three demo scenarios.
`scripts/check.sh` passed on macOS at `9aca9c5`: 1,918 tests, 8 skipped, demo 3 of 3. CI passed on Linux.

## Weak tests

Base `3978c9b`. The [contract](../specs/verify/weak-tests.md) and ADR-017 were accepted by Santiago. A command apart, `weak-tests`, runs Stryker.NET with the linked tests
and says which faults no criterion notices and which criteria a person has to read again. It does not change the decision of `verify`.

- Stryker.NET 5.2.0 was tried on the sample, on two changed copies of it and on small projects of the seven suites, on Linux with the SDK 10.0.404. The results are in the contract.
- Neon's first round did not pass at `d04a454`: eight findings, all accepted. Each one that depends on what Stryker does was tried, and the contract changed. The rule for a criterion compares it only with those that run the same fault, and has two results, `WEAK` and `REVIEW`.
- The second round did not pass at `59c6969` (eight findings), and neither did the third one, which Santiago allowed, at `6b946be` (four findings, three of them about static fields on VSTest). All are accepted and answered in the contract. Those faults are now left out on both platforms, which removes the case.
- Neon's fourth round passed on the specification changes from `6b946be` to `96de535`. It did not cover implementation.
- On macOS with SDK 10.0.404 and Stryker.NET 5.2.0, the six acceptance cases missed `existing.Start <= requested.End` on line 7. With only a non-null response check in AC-03, its detections fell from 21 to 5 of 28. All six cases detected those five. The overall mutation score was 84.62% in both runs. These were direct Stryker runs in a temporary copy.
- **Found while trying them:** on Microsoft.Testing.Platform, Stryker gives wrong results when the code has static fields. The faults of their initial values are left out on both platforms. Values kept while the code runs stay as a limit.
- The new rule was applied to eight reports of the sample: only AC-03 is `REVIEW`, when its checks are removed. With fewer criteria a false `REVIEW` is possible, and the contract says when it was seen.
- **A finding about our sample:** no criterion has a booking that ends when another one starts. The unit tests cover it. Santiago decides if a criterion should.
- PR #95 implements the command on top of #91. The first Neon review at `cb4fec2` failed. The changes through `0255275` address the five findings, including duplicate display names across methods, conditional project references and directory permissions.
- On macOS, `node scripts/weak-tests.mjs` ran the sample five times, including the weakened assertions, exclusions and an architecture criterion. The opt-in framework matrix passed all seven combinations with Stryker 5.2.0. Run it with `VERDICT_TRAIL_TEST_STRYKER=1 dotnet test --project tests/verdict-trail-cli-tests --filter-method "*.MeasuresLinkedMethods"`.
- The three open dashboard process findings from [the NuGet tool](#nuget-tool) remain separate. This PR keeps dashboard behavior unchanged under ADR-017.

## NuGet tool

Base `320676e`. Santiago accepted the [contract](../specs/verify/nuget-tool.md), ADR-015 and ADR-016 on 2026-12-26. Neon reviewed it in five rounds, and
the last one passed at `900589e`. Astra reviewed the design at `27e8123`.

The first part of the code is [Files and the first run](../specs/verify/nuget-tool.md#files-and-the-first-run), merged with PR #87. Neon's second round passed at `8135da3`.

- The hash includes every file that Git does not ignore, for `verify`, `check` and the dashboard. This repository follows nothing in the root `artifacts`, `bin` or
  `obj`, so its hash is the same as before.
- `RunsFolder` in the CLI is the only place that creates the folder of a run. Before anything runs, it asks for a commit, refuses links and asks Git about every name
  that a run and the dashboard write.
- `RepositoryGit` in Workspace runs the queries that `CodeState` had, without the `GIT_` variables of the person.
- `CodeChange` names the files that changed during a run. `attempt` still keeps its own message, without names.
- `scripts/check.sh` passed on Linux: 1,750 tests, 2 skipped, demo 3 of 3. Only this file changed after it. Fifteen deliberate faults in the new code each made a test
  of its rule fail. The six classes with the new tests passed on a Mac at `405502d`. Not checked: Windows, and the rest of the suite on a Mac.
- A file whose name is not valid UTF-8 was not in the hash, because .NET cannot open it. Since [names that are not UTF-8](#names-that-are-not-utf-8), the commands stop there.

Neon's first round, at `405502d`, did not pass, with one medium and two low findings, all accepted. The medium one: a test of the `GIT_` variables gave Git a file of
the index that does not exist, which Git reads as an empty one, so it could not fail. A similar error was found in PR #84. Now the helper of those tests refuses such a
file, and the unusable values are first tried with Git.

The second part, merged with PR #88, is [the package](../specs/verify/nuget-tool.md#the-package) with the CLI, and its `--version` and `--help`. Nothing is published.

- `dotnet pack` built `verdict-trail` `0.3.0-preview.1` then. New evidence has the version of the package. `ToolVersion` is the only place that reads it.
- `PackageTests` packs these sources, installs the package from its folder only, with an empty cache, and uses it in a new repository with an NUnit suite. The files of
  that repository are the examples of the readme of the package.
- A build in Release has no path of the computer, also when it writes outside the repository. That is in `Directory.Build.props`.
- `scripts/check.sh` passed on Linux: 1,775 tests, 2 skipped, demo 3 of 3. Only this file and the README changed after it. Thirteen deliberate faults each made a test
  fail. One was not detected at first: a PDB saves the path of each source in pieces, so a search for the whole path misses it. Now a test reads those paths.
- Neon's first round passed at `dfb7722` with four low findings, all fixed in the last part: the tests that look for these sources failed in Release, a relative
  `ArtifactsPath` left a local path in the package, and two tests checked less than they said. The classes with the new tests passed on a Mac there.

The last part, on base `0c1e44a`, is [the dashboard](../specs/verify/nuget-tool.md#the-dashboard) inside the package, of about 8 MB.

- `DashboardCommand` starts the published dashboard and `AttachedProcess` waits for it. The CLI keeps the input of the dashboard open, and the dashboard ends when it
  closes. So it needs no signal, and it also ends when the CLI is killed.
- The dashboard now takes its settings and files from its own folder, also in a clone, and writes only its address and its errors. `DashboardHost.Build` receives the repository.
- The CLI has no reference to the dashboard. When it is published, `verdict-trail-cli.csproj` publishes the dashboard into its folder.
- `third-party-notices.txt` has the licenses of others. A test asks for a line for each library of the dashboard.
- `DashboardCommandTests` uses the installed package and the real port. Saving an approval needs a browser: `scripts/installed-dashboard.mjs` does it with an NUnit
  suite in a new repository, and passed in Chromium on Linux.
- `scripts/check.sh` passed on Linux at `54d88f4`, with `main`, its new fonts and SDK 11 installed: 1,803 tests, 2 skipped, demo 3 of 3. Only documents changed after it. Deliberate faults, three of them new, each made a
  test fail. On a Mac, at `6d11961`, the classes with these tests passed, and the browser script in Chromium and WebKit.
- Neon's first round did not pass at `1aebe8c`: two medium findings, about tests that could not fail, and two low ones. All are fixed. The dashboard now says which
  repository it shows, so a test can read it, and the tests start it in a folder with settings of its own, as the command and as a clone.
- CI found a defect that no run with .NET 10 could show. The `dotnet` of .NET 11.0.101, which GitHub's computers have, dies with SIGTERM without passing it on, and
  the dashboard stayed open with the port taken. Now the CLI also ends with the `dotnet` that started it. The tests use the newest SDK of the computer, because the
  installed tool runs outside this repository. They passed with SDK 11.0.101, 10.0.405 and 10.0.404. After SIGTERM the exit code with .NET 11 is 143, the one of `dotnet`.
- Neon's second round, the last, passed at `8464c52` with three low findings. The classes with these tests (492) and the browser script passed on a Mac there. For the next code change:
  - `scripts/installed-dashboard.mjs` expects 0 and a free port at once, so it does not pass where the newest SDK is 11.0.101. CI does not run it.
  - If `dotnet` dies while the CLI is starting, the CLI does not see it and the dashboard stays open.
  - A program that runs with `dotnet` and starts `verdict-trail dashboard` also ends it when it ends.
  - Not accepted: that on Windows the SDK leaves its tools alive when it is killed. In 10.0.405 and 11.0.101 its `ProcessReaper` puts the tool in a job that ends with it. This was read, not run.
- Not checked: Windows and a global installation.

## Five tracks

Base `e6c6efb`. Santiago found that the painted trail had little to do with code or with the product, rejected ten first concepts and approved
this one on 2026-12-26: five blue tracks, one per requirement, that go as far as their evidence. [DESIGN.md](../DESIGN.md) is new, and the
contracts of the [landing](../specs/landing/page.md) and the [run page](../specs/dashboard/run-review.md) changed first.

- **Landing:** new markup, styles, pictures and animation, with the same facts. He asked for a smoother animation, marked key words, no gaps
  between sections, a better footer and the GitHub mark. He accepted how it looks on 2026-12-26, and asked for his name in the footer,
  with a link to his portfolio.
- **Dashboard:** colors, type, mark, badges and the drawing of the criteria, which has one track per criterion. No text, route, state or order changed.
- **Images:** README, shared links and the five captures. The pictures are renders of [our own scene](design/tracks/scene.py).
- The CLI, Core, the evidence and the saved decisions did not change.

- **Gemini, through `agy`, criticized the first version** of the landing from its code and 34 captures. Used: tracks that move for the whole step, a label on
  the block, code that wraps on a phone, a footer with the project links, the tracks of the example on a phone and fewer bold words. Not used:
  labels in capitals, numbers such as 01, a pulse in the second step and a sentence that promised to detect every rewritten test. It was an opinion, not the review of the code.

Checked in Chromium on Linux: `scripts/landing-browser.js`, rewritten for this page, `scripts/verdict-trail-visual.js`, `scripts/verdict-trail-navigation.js` on its
69 synthetic runs, and `scripts/check-dashboard.sh`. The landing checks fail, as they should, with tracks that fill before the tests run, with
no block, with an empty gap between sections and with pale text. They found the text of the last section over the tracks and code that made the page too
wide at 701 px. While a wheel scrolls through the tracks, half of the frames take 16.7 ms, also at twice the pixels, without a graphics card.
`scripts/check.sh` passed at `e0e67ef` on a clean clone: 1,558 tests, 2 skipped, demo 3 of 3. As root, one test of a read-only database cannot pass,
so it ran as a normal user.

- **Neon's first round, on `764fe27`, did not pass**, with three medium and three low findings. All were reproduced and fixed, each with a check that
  failed before: the frozen drawing over the last picture when reduced motion is turned on with the page open, the focus of the command
  block, the signs and tracks in a dark system theme, outlines that became solid with 29 or more criteria, the sign of a stale or imported
  report, and links of less than 44 px on a phone. The checks now measure the text over the moving tracks and the focus of every control.
  After the fixes and with `main` at `2a54ff4`, `scripts/check.sh` passed at `a871220` on a clean clone: 1,646 tests, 2 skipped, demo 3 of 3. So did
  `landing-browser.js`, `verdict-trail-visual.js` and `check-dashboard.sh`. The navigation check did not run again: only the drawing of the unverified track changed in the dashboard.
- **Astra's review of the whole pull request, on `7435e55`, did not pass**, in place of Neon's second round. It confirmed the six fixes and found four medium
  and three low problems, and five checks that accepted a broken page. All were reproduced and fixed: the drawing of the dashboard with forced
  colors, the track of the example that kept its evidence for half a second, the text over the tracks in low and wide windows, the meaning
  of Unverified without its third cause, an exception between two frames, the empty place of a missing picture and a pale focus in Firefox.
  The checks now look at the tracks as they are painted, at AC-01 beyond its block in every position and at the exact words of each run.
  They reject the mutations of the review that they accepted before.
  With all of it, `scripts/check.sh` passed on a clean clone: 1,646 tests, 2 skipped, demo 3 of 3. So did the script tests, `landing-browser.js` and
  `verdict-trail-visual.js`, in Chromium on Linux.
- **Astra's third round, on `7435e55..4ab413c`, did not pass.** It confirmed five of the seven fixes and all the mutations. Fixed: a new size of the window
  that jumped over the end of the section, the text over a track in almost square windows, and five checks that accepted an empty drawing,
  blue just after the block, missing steps or a late frame, or that waited forever in WebKit and Firefox. The checks now reject those
  mutations too. **Not fixed:** without JavaScript and without the last picture at the same time, its place stays empty, because nothing can
  know that it is missing. The contract says so.
- **Astra's fourth round, on `4ab413c..36ce661`, did not pass.** It confirmed the fixes of the third and accepted the open limit. Fixed: going back in
  Firefox moved the page 1300 px, a new size of the window lost the step when the section was a fraction of a pixel from its edge, and a check
  made more changes of the address than WebKit allows. The checks now repeat every change of size at and outside both edges, and restore the
  place before the script runs, as Firefox does. If the window changes while another page is open, the browser decides the place. The contract says so.

Not checked by us: Firefox, WebKit, a real phone, a screen reader and Windows. Astra used Firefox and WebKit in its three rounds.
The fixes after `36ce661` are not reviewed. Santiago accepted that risk on 2026-12-26 and asked to merge.

**Colors of the statuses.** On 2026-12-26, after he saw the page in Safari, Santiago asked for a color for Failed, Unverified and Blocked, and for green
and red in the compared code. Failed is red, Unverified is amber and Blocked keeps the black of the block, for every cause. Passed stays blue, so
green only means added code. The drawings and the pictures did not change. The dashboard has the same colors in both themes. Base `3978c9b`. Not reviewed.

### Icon of the tab

Base `ab1c6ab`. Santiago still saw the old icon. The landing had the new mark at the address of the old one, so a browser could keep the old
drawing, and `favicon.ico` of the dashboard was still the mark before the tracks. Now both have the same `.ico`, and the address of every icon
changes with its content. `scripts/landing-preview.test.mjs` fails if the mark changes and the icon or its address does not, and
`scripts/check-dashboard.sh` asks the running dashboard for both of its icons.

Neon's first round, at `90bc37b`, did not pass, with one medium and three low findings, all accepted and fixed: the `.ico` of the dashboard kept
its address, the one of the landing would have kept it at the next change, DESIGN.md said that the landing also has the SVG icon, and the tests
did not look at the served page or at the sizes. Not checked: the tab of Safari. Next owner: Neon, for the second round, and then Santiago, to
merge and to approve the update of the public preview.

## Other test frameworks

Base `e6c6efb`. `verify`, `demo` and `attempt` run suites of xUnit v2 and v3, NUnit, MSTest and TUnit
([contract](../specs/verify/test-frameworks.md), ADR-014). The format of the evidence is the same.

- `TestSuite` in the CLI finds the platform, the assembly and the options. `TrxReader` in Core gives each test its name.
- `verify` and `demo` now build in a step of their own, and keep `build.log` in the folder of the run.
- The suites of [`fixtures/frameworks`](../fixtures/frameworks) ran with the SDK 10.0.404 on Linux, and the reports in
  [`fixtures/trx`](../fixtures/trx/README.md) come from them. `TestFrameworksTests` runs all of them again with the real SDK, so the tests need NuGet.
- Twelve deliberate faults in the new code each made a test of its rule fail.
- The low finding that was open in the approved checks is fixed: `ApprovedRunRules` compares paths as they are printed, and refuses a specification in a
  path that is not ordinary.
- Neon reviewed the contract twice and the second round passed at `b8459fa`. Its low finding, on old evidence with `InnerResults`, is corrected in the contract.

- Neon's first round on the code, at `a7eb972`, did not pass, with two medium and two low findings. All are answered: a `global.json` that starts with a byte order
  mark was read as VSTest, an invalid suite that is also a solution gave 3 and not 2, and two tests could not see the error that they name. One part is not accepted:
  the SDK 10.0.404 refuses a trailing comma in every command, so no suite runs with it. The comma is accepted anyway, in case another SDK does.
- `TestSuiteTests` and the seven classes of `TestFrameworksTests` passed on a Mac at `a7eb972`.
- The second round passed at `cb9f3e7` without new findings.

Not checked: Windows, the rest of the suite on a Mac and any SDK other than 10.0.404. xUnit v3 with `xunit.v3.mtp-off` was tried by hand, and the tests only check its command.

## Approved checks

Base `bc2a124`. `verify --approval <file>` compares the working tree with a revision that a person approved, and runs the approved tests on
the current code ([contract](../specs/agent-workflow/approved-checks.md), ADR-013). Evidence of these runs has `schemaVersion` 3. Without the option the
evidence is the same as before.

- Tried on this repository with the boundary defect and the acceptance test edited to expect it: AC-01 is `PASSED` with the edited test and
  `FAILED` with the approved one, and the run is blocked. With no change it is ready, in about 20 seconds.
- The four low findings of the last round on the contract are settled in it and in the code.
- Six deliberate faults, such as leaving replacements of Git on or skipping the rules of the evidence, each made the tests of that rule fail.
- `check` now gives Git the root of the repository as its work tree, for every evidence. This also changes the dashboard, which uses the same code.

- Neon's first round on the code did not pass, with five findings, all reproduced first and fixed. The main one: a rewritten result of the approved
  run was not found when the current criteria or links had changed later. One part is not accepted: criteria that Git no longer shows can be
  `deleted`, and a test shows it.
- A real test of the file system monitor, which that round asked for, found that `check` and the dashboard started the one of the repository. They
  no longer do.
- `git status` had missed a setting that hides new files for the second time. Now one place writes that command, and a test keeps it so.
- `scripts/check.sh` passed on Linux: 1,555 tests, 2 skipped, demo 3 of 3. The detail of a blocked run was looked at in Chromium at 1280 and 360 px,
  and `scripts/landing-browser.js` passed there with the changed sentence.

- The second round passed at `ed1e5f5`, with one low finding: `ApprovedRunRules` compared the printed path of a difference with the
  path of the criteria, the links or the suite as it is. With special characters it accepted evidence that `verify` cannot write. `check` and the
  dashboard are not affected. The next slice fixed it.
- The 98 tests of `ApprovedChecksTests` passed on a Mac, where the case of a name that is not valid UTF-8 cannot run.

Not checked: Windows, and the rest of the suite on a Mac.

## Landing that explains the product

Base `faa6a8b`. On 2026-12-25 Santiago noticed that a visitor could not tell what VerdictTrail is, and that the example had no background.
He chose one of three prototypes and accepted how it looks. The page now says what it is, what it catches, how an agent uses it and what it
does not do, and then shows the example with the two bookings, the rule and the bug. The [contract](../specs/landing/page.md) changed
first. Only the landing and its checks changed.

- The opening has its own walk, with the four steps of a change. The walk of the example starts when it comes into view, on With the bug.
- The scroll did not paint the pictures when the page was inside another one, because an observer ignores its margin there. The page now
  measures the distance itself.
- At 901 to 1280 px the text of the opening went under the second stop. The new checks found it.
- Neon read the prototype before this change, as a visitor who did not know the project. That was an opinion, not the review of the code.
- Neon's first round on the code did not pass, with seven findings, all fixed. The main ones: expected and observed values appear only when
  the tests record them, the command did not run as written, and `guard`, `attempt` and `review-packet` need the files of this repository.
  The commands of the page are now compared with the README, and `verify` was run from a clone on a copy of the sample in another folder.

`scripts/landing-browser.js` passed in Chromium on Linux and, before the last fixes, in Chrome and WebKit on a Mac. It failed, as it should,
with the landing of `main`, with the old painting script, with an example that starts before it is in view, with pictures that stay in
pencil and with a bubble cut by the edge of the painting. Not checked: Safari itself, Firefox, a real phone and a screen reader.

The limits that the page names (.NET, no installable package, rewritten tests) are those of today. Change them when the tool does. The one of
rewritten tests changed with the [approved checks](#approved-checks).

## Motion of the landing

Base `8fc8c39`. A person with a lantern walks the trail of the opening, and the scroll paints the three pictures of the workflow. The
[contract](../specs/landing/page.md) says what each run may show. Only the landing, its preview and its
checks changed. The dashboard, the CLI and the evidence did not.

Neon's first round found a bubble over the AC-01 mark with reduced motion or after a resize, a bubble cut between 1101 and 1180 px, and
a picture in view that turned back into a drawing. They are fixed. Its finding about the plate of AC-01 in Fixed did not happen in
Chrome or WebKit. The name is now hidden in a way that can always be measured, because Firefox was not tried. The browser checks now
measure every bubble and name in the three runs at 12 widths, before and after a resize.

Round 2 passed at `6c856de` and noticed that the key covered part of the AC-01 bubble from 901 to about 990 px. That is fixed, with its
check. Santiago asked for a third, short round for it on 2026-12-25.

`scripts/landing-browser.js` passed in Chromium on Linux. It failed, as it should, with green marks after the obstacle, a person who goes
past it, a walk that survives a change of run, a picture that is never finished, and the landing of `main`.
On a Mac, the approved prototype passed by hand in Chrome and in Playwright's WebKit, at 1440 and 390 px, at 60 frames per second.
The code of the page is that prototype, tidied up. With slow fonts, a phone moves a little more at load than before (0.058
against 0.050), and some loads reached 0.106. Not checked: Safari itself, a real phone and a screen reader. `scripts/check.sh` passed at `6c856de`, with the three demo outcomes.

## Review of the fixes of PR #47, #48 and #50

Neon reviewed them on 2026-12-25: `34b2ea4..55ce5bf`, `91be9df..9645ca5` and `b5a75f9..0359872`. It found nothing in the first one and
four problems in the others.

| Finding | Result |
| --- | --- |
| P3. The search came back after choosing for a run that was not found or could not be checked | Fixed. `LookingForARunWithoutChoicesDropsTheSearch` |
| P3. No test had exactly 12 other runs | Added. It fails with `>=` instead of `>` |
| P2. Refresh on a screen that was about to go away left the focus on the body of the next one | Fixed. A new scenario of `scripts/late-decisions.mjs` reproduces it |
| P2. After a press that never reached the server and another Refresh, the result of a save does not take the focus. The scenario for it could not fail | Not fixed: the count of the button cannot tell a lost press from one on its way. The contract says so, and the scenario is gone |

Checked in Chromium, on Linux: 56 scenarios of `scripts/late-decisions.mjs`, 354 checks, no failures. WebKit was not run.

## Open

Closing a milestone does not mean that everything was checked.

- **A test failed once on Windows in CI**, at `8d0de17`, and passed when the job ran again. [Its cause was reproduced on macOS](#files-that-go-away). That Windows had exactly the same one is not confirmed.
- **Merged without a review, with the risk accepted:** the last fix of `guard`, only for Windows, and `31ca0e5..284f59f` in the
  contract of the recorded session.
- **The recorded session** has no correction and used no hook, and nothing prevented its reviewer from using tools or the
  network. `stop-hook` was not tried with a real model.
- **The skills and the agent:** `claude --agent implementer` and a correction that goes back to the implementer were not tried,
  nor `judge-change` with a reviewer without tools or an implementer that had read no hint.
- **The sample API:** a request with many later reservations still reads their entries in the index, and two processes of the API that
  start at once on an old database were not tried.
- **Not checked:** the agent workflow on Windows, a screen reader, most of the dashboard in Firefox, a real phone, forced colors on
  Windows, and a computer that stops in the middle of a write.
- **Known, not fixed:**
  - `scripts/verdict-trail-visual.js` presses the theme button and does not wait for the new colors. That is the likely cause of its
    one failure under load.
  - `AResultThatArrivesAfterLeaving...`, a dashboard test, failed once because its folder was not empty when it deleted it. Its class now waits for
    every check and save before it deletes the folder, which is the likely cause. That failure was never repeated, so it is not confirmed.
  - The comparison does not follow late results, so its verdicts can be out of date until Refresh.
  - If a press of Refresh never reaches the server, that one and the next ones keep the focus on the button, also when a save ends,
    until the person uses something else. See [URL and focus](../specs/dashboard/run-review.md#url-and-focus).
  - No test covers the default time limit of the answer that `review-record` reads.

## Run and check

Start `dotnet run --project src/verdict-trail-web`, open http://127.0.0.1:5188/ and run
`bash scripts/check-dashboard.sh` in a second terminal. Use a disposable checkout to test edits to tracked files.

[Contract and checks](../specs/dashboard/run-review.md) · [Comparison](../specs/dashboard/comparison.md) ·
[Decisions](../specs/dashboard/decisions.md) · [Visual baseline](../DESIGN.md) ·
[Components](../src/verdict-trail-web/Components/Runs) · [Tests](../tests/verdict-trail-web-tests)

The [landing](https://verdict-trail.santiagocortez.com.ar/) and its [preview](https://verdict-trail-demo.sanfctz.workers.dev/) are the same Worker and a manual snapshot. Write it with `--index`, or the landing
is closed to search engines again. Santiago approves each publication. He approved publishing the landing only, and automatic updates from `main` are not approved. Never publish the viewer, Git files
or evidence. Keep the allowlist of `scripts/landing-preview.mjs` and the noindex header, which only `--index` leaves out, for the final address. The rules are in the [contract](../specs/landing/page.md#content).

## Cases to preserve

| Example | Expected presentation |
| --- | --- |
| Boundary defect | AC-01 failed, HTTP 201 expected and 409 observed, review blocked |
| Corrected run | All five criteria passed, ready for human review |
| Same passing report without the AC-01 link | AC-01 unverified, review blocked |
| Imported or stale evidence | Explain the blocking reason and disable approval |

## Decisions approved by Santiago

- Identify evidence by the SHA-256 of its file. The [demo](../src/verdict-trail-cli/DemoCommand.cs)
  reuses a run ID for two mappings with different verdicts.
- The dashboard may run the fixed, read-only Git queries behind `check`, and no other process.
- Show "Independent review: none recorded" while the dashboard does not read one. Never simulate one.
- Store decisions in an insert-only SQLite table through Dapper, in `artifacts/decisions.db`.
  Evidence stays in its files.
- A person can approve or reject, always with a reason. Recheck the evidence before accepting
  an approval and keep earlier decisions as history.

## Handoff checklist

- Keep this file to the current state. Move the record of merged work to the [history](m3-history.md).
- Record the contract commit, example paths, changed components and outstanding questions.
- Verify repository boundaries, including symbolic links, before exposing file selection.
- Run `bash scripts/check.sh` for functional changes. Confirm all three demo outcomes.
  Record skipped checks and reasons. Keep screenshots free of personal paths and data.
- Publish only what Santiago approves, each time: a version of the package, or the landing.
