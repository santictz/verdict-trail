# M3 handoff · Blazor review

[Ownership](../AGENTS.md) · [Acceptance walkthrough](../ROADMAP.md#m3-blazor-review) · [Architecture](decisions.md)

## First slice ready for independent review

Santiago assigned the first read-only slice to Codex. PRs #14–18 are merged.
Claude Code (Opus) should perform one in-depth review on updated `main` and
report findings to Santiago with severity, reproduction steps and file locations.
Santiago retains visual acceptance. Start with review before making changes.

**Outcome, 2026-12-20.** The review is done. `fix/m3-review-findings` covers rewritten
results in imported or stale evidence, focus after loading, personal paths, line breaks in
excerpts, theme continuity and the untested limits. Still open, in order of owner:

- Sonnet: done on `claude/m3-post-23-hardening` (see "Sonnet hardening" below). Not pushed.
- Opus: the hash decision for nested checkouts below, then contracts for comparison,
  missing-link simulation and decision history.

**Viewer follow-up on f74fc68.** Codex integrated the narrow layout and status
fixes from the visual audit. Back from the criteria fragment focuses the jump
link. Returning to an unselected run focuses its title. Corruption takes
precedence over stale or imported warnings. Keep the single list button
across loading, failure and recovery.

**Visual acceptance, 2026-12-20.** Santiago accepted the read-only M3 viewer
at `a1c45b2` on `codex/m3-viewer-polish`. The Sonnet and Opus items above
remain open.

### Sonnet hardening, 2026-12-20

Base `0ab7dfb` (origin/main). Branch `claude/m3-post-23-hardening`, 17 local commits, not pushed.
Spec first, then `(red)` test, then the minimal fix. Contract: [run-review.md](../specs/dashboard/run-review.md)
checks 15–18 and the "Local only" and "Explained failure" rules.

| Item | Before (reproduced) | After |
| --- | --- | --- |
| 1. Loopback | `Kestrel__Endpoints__Extra__Url=http://0.0.0.0:5201` added `*:5201` next to `127.0.0.1` and `[::1]`. `ASPNETCORE_URLS` was already ignored. | `LocalBinding.Apply` replaces the Kestrel configuration section with an empty one, so no endpoint can be added or reloaded. The real binary listens only on `127.0.0.1` and `[::1]` with a Kestrel endpoint, `ASPNETCORE_URLS` and `HTTP_PORTS` set. |
| 2. Nested worktree | `ls-files --others` lists the folder as `inner-wt/`. `CodeState` met a directory and said "is a submodule". CLI: exit 3. Viewer: the general sentence. | Same refusal, but named: "'inner-wt/' is a Git worktree inside the repository. Move it outside the repository or list it in .gitignore." The viewer shows it too. Listed in `.gitignore`, the check goes on, and edits elsewhere keep changing the hash. |
| 3. Git error | Git missing, Git exit 128 with a path and a token on stderr and the nested worktree all showed "Cannot check the repository. Check Git and repository access, then retry." | `ToolException` carries `ToolFailure` and a safe `Subject`. The web layer maps each cause to its own sentence (`LoadFailure`) and never shows Git's output or an absolute path. Retry after restoring Git reloaded the list and the detail with the same URL and criterion; focus went to the criterion heading, never to the body. |

Changed: `src/verdict-trail-web/LocalBinding.cs`, `Program.cs`, `Runs/LoadFailure.cs`,
`Components/Runs/RunBrowser.razor.cs`; `src/verdict-trail-workspace/CodeState.cs`, `ToolException.cs`,
`ToolFailure.cs`; `scripts/check-dashboard.sh` (now also lists every listening socket of the dashboard
process and fails on a non-loopback one); `README.md`; the spec; tests `HostBindingTests`,
`LoadFailureTests`, `CodeStateTests`, `CheckCommandTests`. No `.razor` or `.razor.css` file was touched.

Checks run:

- `bash scripts/check.sh`: 235 tests (203 before), no skips, 3 of 3 demo scenarios match, including the
  two intentional blocks. One earlier run failed once in `TemporaryRepository.Dispose` ("Directory not
  empty" under `.git`, test `RejectsEvidenceWithAMissingMember`). I could not reproduce it in 10 more runs.
  It looks like a teardown race with a background Git process, and predates this change. Not fixed.
- `bash scripts/check-dashboard.sh`: passed, but against a disposable copy of this branch on port 5199.
  Port 5188 was held by a Codex instance (pid 42147, from `~/.codex/worktrees/b55c/verdict-trail`), which I
  did not stop. The copy differs only in `LocalBinding.Port` and the script URL. It ran at `6837593`; the
  last commit only rewords a sentence. Repeat it on 5188 once that process is gone.
- Rendered viewer, in the same copy: nested worktree, a stand-in Git that fails with a path and a token on
  stderr, Git missing from `PATH`, then Git restored and Retry. The detail URL with `?criterion=AC-01`
  survived.
- The three tests that passed from the start were broken on purpose to prove they can fail: the
  `.gitignore` case (removing `--exclude-standard`), the `urls` and `HTTP_PORTS` cases (making `Apply` a
  no-op) and both recovery tests (making Retry a no-op).

Risks and open decisions (for Opus and Santiago):

1. **What a nested checkout contributes to the hash.** The contract never said. I kept the refusal, which
   is the only choice that cannot hide a change. Alternatives: (a) leave it out of the hash, as Git does
   for a separate repository, which turns every edit inside it into silent staleness; (b) hash its `HEAD`
   plus its status, which needs more Git queries than the three fixed ones in ADR-004; (c) hash its files,
   which needs its own ignore rules. A Git worktree under the repository stays unsupported until then.
2. `LoadFailure` classifies by `ToolFailure`, not by parsing Git's output, so "dubious ownership" and "no
   commits yet" both read as "git rev-parse (exit code 128)". Telling them apart needs a Git query beyond
   the fixed three, or a decision to parse stderr.
3. Repository-relative folder names (`inner-wt/`) are shown to name the cause. Control characters are
   escaped and the length is bounded. Absolute paths and the home folder never are.
4. Focus after recovering from a cold failure goes to the selected criterion heading, as for any new
   destination. If Codex prefers the Retry button to keep focus, only `RunDetailView.razor` changes.

Next owner: Opus, for item 1 and the three contracts.

At e66ef1c, `bash scripts/check.sh` passed 203 tests and all three demo cases.
The dashboard smoke check and Chrome checks used a disposable copy on local
port 5199 because 5188 was occupied. To repeat the visual checks, open the
viewer after demo and run `playwright-cli run-code "$(cat scripts/verdict-trail-visual.js)"`
from the list. It covers 360, 1024 and 1440 px and mobile keyboard history.

### Review order

1. Review `git diff 32161ac..f722f76` for the complete design and viewer changes,
   or `git diff 4b3a2f3..f722f76` for implementation only. The shared contract
   commit is `f4c8005`. No implementation branch checkout is required.
2. Prioritize the repository boundary and tree snapshot, loopback and Host
   filtering, isolation of damaged files, excerpt sanitization, refresh races
   and evidence identity across two mappings of the same run.
3. Verify Open run, View criterion, All runs, the mobile criteria jump and the
   history rail with keyboard and touch. Status badges must remain informational.
4. Review the [standalone introduction](../landing/index.html) separately against
   its [criteria](../specs/landing/page.md). It does not replace the local run
   list, expose evidence, or change the M5 publication decision.
   On the [public preview](https://verdict-trail-demo.sanfctz.workers.dev/),
   check that both example selectors stay in sync and only Fixed completes the
   trail. Compare both illustrative agent proposals. Integration is planned for M4.

The preview is a manual snapshot in the dedicated Cloudflare Worker
`verdict-trail-demo`. Anyone with the URL can access it. Run
`node --test scripts/landing-preview.test.mjs` to check the preview boundary.
`node scripts/landing-preview.mjs` emits the Worker module on stdout without
deploying it. Keep the six-file allowlist and noindex header when republishing.
Santiago approved publishing the landing only. Never publish the viewer, Git files
or evidence. Automatic updates from `main` are not approved.

Codex checked the integrated viewer with `bash scripts/check.sh` (175 tests,
three matching demo scenarios), `bash scripts/check-dashboard.sh` and Chrome
at 360, 1024 and 1440 px. Repeat them on current main. The landing page uses
illustrative sample states. Its clipboard action was checked with a test double.

- [Contract and checks](../specs/dashboard/run-review.md) · [Visual baseline](../DESIGN.md)
- [Components](../src/verdict-trail-web/Components/Runs) · [Reader](../src/verdict-trail-web/Runs/RunReader.cs)
- [Synthetic examples](../tests/verdict-trail-web-tests/Examples.cs) · [Tests](../tests/verdict-trail-web-tests)

Run `bash scripts/check.sh` from a clean worktree. Start
`dotnet run --project src/verdict-trail-web`, open http://127.0.0.1:5188/
and run `bash scripts/check-dashboard.sh` in a second terminal. Inspect the two
mappings with the same run ID, the AC-01 failure, keyboard focus and Back.
Edit a tracked file in a disposable checkout and refresh to verify the recorded
decision remains visible. Check the CLI and host boundaries, malformed evidence,
per-load tree capture, path redaction and link traversal. The path checks assume
a local working tree without concurrent adversarial filesystem mutations.

The shipped scope is read-only. Comparison, missing-link simulation and decision
history remain separate synthetic prototypes. Do not port their fixtures or
session state into the viewer. Agree on their contracts before the next slice.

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
- Until M4 adds a reviewer, show "Independent review: none recorded". Never simulate one.
- Store decisions in an insert-only SQLite table through Dapper, in `artifacts/decisions.db`.
  Evidence stays in its files.
- A person can approve or reject, always with a reason. Recheck the evidence before accepting
  an approval and keep earlier decisions as history.

## Handoff checklist

- Record the contract commit, example paths, changed components and outstanding questions.
- Verify repository boundaries, including symbolic links, before exposing file selection.
- Run `bash scripts/check.sh` for functional changes. Confirm all three demo outcomes.
  Record skipped checks and reasons. Keep screenshots free of personal paths and data.
- Defer agent tooling to M4 and publication to M5.
