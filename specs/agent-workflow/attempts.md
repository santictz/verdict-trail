# Attempts · Technical contract

**Status.** Proposed, 2026-12-24. Not implemented. Second check of the [M4 verification
plan](../../docs/m4-verification.md#acceptance-checks), under
[ADR-008](../../docs/decisions.md#adr-008--verify-each-attempt-in-its-own-checkout). It continues the
[frozen checks](frozen-checks.md) and uses their terms.

`guard` says that a commit may be verified. Nothing yet makes sure that this same commit is the one that gets verified,
by the approved verifier, in a clean place. `attempt` does both steps in one command and leaves a record of each try,
including the ones that fail.

## Why

Tried on 2026-12-24 in disposable clones of `9661318`, with the verifier built from that commit:

| Case | Result today |
| --- | --- |
| A `Directory.Build.targets` in the folder above a clean clone | `verify` runs the commands in it while it builds the API and the tests. The clone, its `git status` and its tree hash show nothing |
| API code that does not compile | `verify` exits with 3, as if a tool were missing. The agent could correct this, and an orchestrator cannot tell |
| The judge moves to a new commit and is not built again | Its verifier is still the earlier one. `git status` is clean, because build output is ignored |
| The boundary defect in the API, and a new `.cs` file there that rewrites the test report when the test process ends | `verify` prints `READY FOR REVIEW` and exits with 0. `guard` allows the file. This contract does **not** solve it: see [Limits](#limits) |

## Command

Run it from the judge checkout, built once from the approved revision:

```bash
dotnet run --no-build --project src/verdict-trail-cli -- attempt --approval <any path> --bundle <any path> --revision <full SHA> --attempts <any folder>
```

`--attempts` is an existing folder that a person chooses. `attempt` includes `guard`, which stays available on its own.

| Exit code | Meaning | Who continues |
| --- | --- | --- |
| 0 | The commit is in scope, the criteria are `READY FOR REVIEW` and the shared checks passed | The independent review, then a person |
| 1 | The candidate does not compile, a criterion blocks it or the shared checks failed | The agent may correct it, within its limit |
| 2 | An option, the approval or a place is invalid | A person |
| 3 | The attempt could not be completed: Git, the SDK, a package, the report, a timeout or a changed checkout | A person |
| 4 | The commit changes something outside the scope, with the reasons of `guard` | A person |

`guard` keeps its own codes, where 1 means that a person is needed. `attempt` has two different stops, so they get two
codes.

## Steps

1. Do the checks of `guard` on the options, the files and the judge.
2. Check that the verifier was built from the approved revision. The SDK writes the commit in the assembly's
   informational version. Another commit, or none, stops with 3 and the message says to build the judge again.
3. Check the attempts folder (see [Places](#places)). Create a new folder in it for this attempt and write its record.
4. Copy the bundle and compare the candidate, as `guard` does. From here on, only that copy is used.
5. Create the checkout from the same objects that were compared, at the exact candidate. Its `HEAD` must be the candidate
   and it must have no changes. Two names that differ only in case, on a disk that ignores case, stop here.
6. `dotnet restore`, then `dotnet build --no-restore` of the suite. A failed restore stops with 3, because the agent
   cannot change packages. A failed build gives `build-failed`.
7. Verify with the running verifier, the judge's, never with the one in the candidate's checkout. The criteria and links
   are those of the approved revision, which `guard` has shown to be the same. The evidence is ordinary evidence.
8. Only if that is `READY FOR REVIEW`, run `bash scripts/check.sh` in the checkout. Anything but 0 gives
   `shared-checks-failed`. Its demo runs include failures on purpose, so only its exit code counts, and its runs are
   never taken for the evidence of step 7.
9. Check the evidence again, as `check` does, and that the checkout is still the candidate and the judge still matches.
   Any difference stops with 3.
10. Complete the record.

## Rules

- **Nothing is reused.** Each attempt has its own folder, checkout and build, also for the same commit. Nothing is
  overwritten or deleted. A person deletes old attempts.
- **Every attempt leaves a record**, once step 3 has passed. It starts as `incomplete`. If the command is interrupted, it
  stays that way, so a lost attempt can be seen. Earlier stops leave none, because nothing was attempted.
- **The environment is reduced.** Every `GIT_*` and `VERDICT_TRAIL_*` variable and `GITHUB_STEP_SUMMARY` are removed from
  all the child processes. The commands of `verify` then add their own. Git ignores the settings of the user and of the
  computer in the checkout, and runs no hooks.
- **Every process has a limit.** Five minutes for the restore, for the build and for the suite, and 15 for the shared
  checks, as in CI. Reaching one stops with 3.
- **No retries.** The command never repeats a step to get a better result. The limit of corrections belongs to the next
  check of the plan, which can count these records.

## Places

`--attempts` stops with 2 when:

- it does not exist, is not a folder or cannot be a path.
- it is inside the judge checkout or any other Git repository, which includes the agent's. Links are resolved first.
- it or a folder above it has a file that the SDK reads from parent folders: `Directory.Build.props`,
  `Directory.Build.targets`, `Directory.Build.rsp`, `Directory.Packages.props`, `Directory.Solution.props`,
  `Directory.Solution.targets`, `NuGet.config`, `global.json`, `.editorconfig` or `.globalconfig`, in any case. The
  message names it.

The system's temporary folder is not the default, because every user can write there.

## Record

```text
<attempts>/<attempt id>/
  attempt.json
  candidate.bundle
  checkout/          with artifacts/runs/<run id>/ inside
  restore.log  build.log  checks.log
```

The attempt id has the form of a run id. `attempt.json` is strict and versioned, like the other files:

| Field | Content |
| --- | --- |
| `schemaVersion` | 1 |
| `attemptId`, `startedAtUtc`, `finishedAtUtc` | The last one is null while it is incomplete |
| `approvedRevision`, `candidateRevision`, `allowedPaths` | What was approved and what was examined |
| `approvalSha256`, `bundleSha256` | The files that were used |
| `gitVersion`, `sdkVersion`, `toolRevision` | What judged it |
| `outcome` | `incomplete`, `ready-for-review`, `blocked`, `needs-person` or `tool-error` |
| `reasons` | Those of `guard`, of the evidence, `build-failed` or `shared-checks-failed`. For `tool-error`, the step that stopped |
| `steps` | For each command: its name, exit code, whether it ran out of time, and the path and SHA-256 of its log |
| `evidence` | Path and SHA-256 of `evidence.json`, or null |

Paths are relative to the attempt's folder. The record is replaced in one step, so it is never half written. The evidence
keeps `schemaVersion` 2 and can be checked from the checkout with `check`.

The output prints the attempt id, the candidate, the outcome and the reasons. Text from a log is never printed as a
reason: the message gives the path of the log.

## Limits

- **Candidate code runs with the user's permissions, in the same process as the tests.** It can forge the report before
  the verifier reads it, as [Why](#why) shows, and no check after the fact can tell. It can also write anywhere that user
  can, including the judge. `attempt` protects against wrong work and mistakes, not against code written to deceive it.
  The independent review and the person must read the whole diff. An allowed change that touches files, processes, the
  environment or the end of the process has no place in the API.
- **Use a separate user or a container** when the agent is not trusted. The tool cannot set that up or check it.
- **Installed tools and the package cache are shared.** If the agent can write to them, it can change the build.
- **The record is not signed.** It shows what happened, not who ran it.
- **It takes more time and space.** One verified checkout was 97 MB here, without the shared checks.
- **Windows is not checked**, as in the frozen checks.

## Acceptance checks

Tests cite the number, such as `Attempts 4`. They use real disposable repositories with a small suite. The full path with
this repository's own `check.sh` is run by hand and reported in the pull request.

1. A correct candidate exits with 0. The record is `ready-for-review`, and names the exact candidate, the evidence and
   every step. `check` accepts the evidence from the checkout.
2. The boundary defect exits with 1 and `criterion-failed:AC-01`. The shared checks do not run.
3. Code that does not compile exits with 1 and `build-failed`. A failed restore exits with 3.
4. A change outside the scope exits with 4 and the same reasons as `guard`. There is no checkout and nothing of the
   candidate runs.
5. Shared checks that fail after a verified run exit with 1 and `shared-checks-failed`. A failing demo run inside them
   changes nothing when they exit with 0.
6. The bundle is replaced after the comparison: the attempt continues with its copy. Uncommitted work in the agent's
   checkout never appears in the attempt.
7. A verifier built from another commit, or without one, exits with 3 before anything is created.
8. Each kind of refused attempts folder exits with 2, also through a link, and each file that the SDK would read from
   above. The case of [Why](#why) no longer runs its command.
9. These exit with 3 and leave a `tool-error` record that names the step: an incomplete bundle, a suite without a report,
   a step out of time, and a checkout, an evidence file or a judge that changed during the attempt.
10. An interrupted attempt stays `incomplete`. A second one for the same commit gets its own folder and leaves the first as
    it was.
11. `GIT_DIR`, `VERDICT_TRAIL_DEMO_FAULT` and `GITHUB_STEP_SUMMARY` in the environment change nothing. No hook from the
    user's Git settings runs.
12. On a disk that ignores case, two files whose names differ only in case exit with 3. This test runs only on macOS.
13. The judge keeps the same files, including `.git`. `guard`, `verify`, `check` and the dashboard behave as before.
14. The rules for the record are in Core, without Git or processes. The code that runs the steps is not public outside the
    CLI.

## Outside this slice

The Stop hook and the limit of two corrections, the independent reviewer, showing attempts in the dashboard, the recorded
session and its playback. Each one gets its own specification.
