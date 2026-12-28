# Attempts · Technical contract

For other repositories, see the [version 2 extension](portable-judge.md). The rules below describe version 1.

**Status.** Accepted by Santiago, 2026-12-24. Implemented by `attempt`. Second check of the [M4 verification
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
| The same file above a clone, and `dotnet run --no-build` in it | It also runs the commands. Starting the built `.dll` does not |
| API code that does not compile | `verify` exits with 3, as if a tool were missing. The agent could correct this, and an orchestrator cannot tell |
| The judge moves to a new commit and is not built again | Its verifier is still the earlier one. `git status` is clean, because build output is ignored |
| The boundary defect in the API, and a new `.cs` file there that rewrites the test report when the test process ends | `verify` prints `READY FOR REVIEW` and exits with 0. `guard` allows the file. This contract does **not** solve it: see [Limits](#limits) |

## Command

Run it from the judge checkout, a new clone built once from the approved revision:

```bash
dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll attempt --criteria <path> --links <path> --approval <any path> --bundle <any path> --revision <full SHA> --attempts <any folder>
```

`--criteria` and `--links` are relative to the repository, as in `verify`. `--attempts` is an existing folder that a
person chooses. `attempt` includes `guard`, which stays available on its own.

| Exit code | `outcome` in the record | Reasons | Who continues |
| --- | --- | --- | --- |
| 0 | `ready-for-review` | None | The independent review, then a person |
| 1 | `blocked` | `build-failed`, or those of the evidence | The agent may correct it, within its limit |
| 2 | No record | A message: an option, a file, the approval or a place is invalid | A person |
| 3 | `stopped`, or no record before step 3 | `shared-checks-failed` or `attempt-stopped:<step>` | A person |
| 4 | `needs-person` | `checks-changed:<path>`, as in `guard` | A person |
| 4 | `blocked`, or no record | No [corrections](corrections.md#the-limit) are left | A person |

A record that says `incomplete` belongs to a command that is still running or was interrupted. `guard` keeps its own
codes, where 1 means that a person is needed. `attempt` has two different stops, so they get two codes.

## Steps

The names in bold are the ones used in the record and in `attempt-stopped:<step>`.

1. Do the checks of `guard` on the options, the files and the judge. Read the criteria and links from the judge. These two
   files and the suite must exist inside the judge, with links resolved, and must not be under an allowed path, ignoring
   case. Otherwise it stops with 2. Check the [places](#places).
2. Check that the verifier was built from the approved revision. The SDK writes the commit in the assembly's
   informational version. Another commit, or none, stops with 3 and the message says to build the judge again.
3. Create a new folder for this attempt, copy the bundle into it and write the record. Its hashes are those of the copy and
   of the approval that was read in step 1. Neither original is read again.
4. **`compare`**. Compare the candidate, as `guard` does.
5. **`checkout`**. Create the checkout from the same objects that were compared, at the exact candidate. Its `HEAD` must be
   the candidate and it must have no changes. Two paths, of files or folders, that differ only in case or in the Unicode
   form of an accent stop here, on every system. The list of paths comes from Git, because on macOS two such files with the same
   content leave one file and a clean `git status`. A path that is not valid UTF-8 stops here too, also when the candidate did not change it.
6. **`restore`**, then **`build`**: `dotnet restore` and `dotnet build --no-restore` for the whole solution. A failed
   restore stops, because the agent cannot change packages. A failed build gives `build-failed`.
7. **`verify`**. Verify the binaries of step 6, without building again, with the running verifier: the judge's, never the
   one in the candidate's checkout. The evidence is ordinary evidence. Without a report, out of time, or when the code changes, it stops. The
   message then names the files that changed.
8. **`shared-checks`**. Only if the evidence is `READY FOR REVIEW`, run `bash scripts/check.sh` in the checkout. Its demo
   includes failures on purpose, so only its exit code counts, and its runs are never taken for the evidence of step 7.
   An exit code other than 0 gives `shared-checks-failed`. Out of time, or if `bash` cannot start, it is
   `attempt-stopped:shared-checks`. The exit code does not say if a tool or a test failed, and the criteria have
   already passed, so a person looks at it.
9. **`recheck`**. After a verified run, blocked evidence or a failed build. Not after a step that stopped, nor when a person
   is needed, because then there is no checkout. The checkout is still the candidate with no changes and the judge still
   matches. If step 7 produced evidence, `evidence.json` has the hash that it wrote when it is read as `check` reads it, and `check` gives the same decision and
   reasons. Any difference stops, whatever the earlier result was.
10. Complete the record.

## Rules

- **Nothing is reused.** Each attempt has its own folder, checkout and build, also for the same commit. Nothing is
  overwritten or deleted. A person deletes old attempts.
- **Every attempt leaves a record**, once step 3 has passed. It starts as `incomplete`. If the command is interrupted, it
  stays that way, so a lost attempt can be seen. A folder without a record was interrupted even earlier. Stops in steps 1
  and 2 create nothing, because nothing was attempted.
- **The environment is reduced.** Every `GIT_*` and `VERDICT_TRAIL_*` variable and `GITHUB_STEP_SUMMARY` are removed from
  all the child processes. In those that work in the checkout, including `verify` and the shared checks, Git ignores the
  settings of the user and of the computer, so none of their hooks or monitors run. The commands of `verify` then add
  their own variables.
- **Every process has a limit.** Five minutes for the restore, for the build and for the suite, and 15 for the shared
  checks, as in CI. Reaching one stops with 3. For the suite, the evidence also says `tool-timeout`.
- **No retries.** The command never repeats a step to get a better result. The [limit of corrections](corrections.md#the-limit)
  counts these records.

## Places

`--attempts` stops with 2 when:

- it does not exist, is not a folder or cannot be a path.
- it is inside the judge checkout or any other Git repository, which includes the agent's. Links are resolved first.
- it, or a folder above it or above the judge checkout, has a file that the SDK reads from parent folders:
  `Directory.Build.props`, `Directory.Build.targets`, `Directory.Build.rsp`, `Directory.Packages.props`, `Directory.Solution.props`,
  `Directory.Solution.targets`, `NuGet.config`, `global.json`, `.editorconfig` or `.globalconfig`, in any case. The
  message names it.

The judge is examined at its real path. A file above a link to the judge is not seen, and it only counts in a build that
was started through that link. For the judge this check comes late, after its build. It still shows that the build may not be what was approved.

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
| `approvalSha256`, `bundleSha256` | The approval that was read and the copy of the bundle |
| `criteriaPath`, `linksPath`, `criteriaSha256`, `linksSha256` | The files of the judge |
| `gitVersion`, `sdkVersion`, `toolRevision` | What judged it. `toolRevision` is always the approved revision |
| `outcome`, `reasons` | Those of the [exit codes](#command), or `incomplete` with no reasons |
| `steps` | Each step from 4 to 9 that started, in order: its name, its result (`passed`, `failed` or `timed-out`), and for a command also its exit code and the path and SHA-256 of its log |
| `evidence` | Path and SHA-256 of `evidence.json`, or null when there is none |

Only `finishedAtUtc`, `evidence` and, in a step, the exit code and the log can be null. The log of `verify` is
`test-output.log` in its run folder. All paths are relative to the attempt's folder, except those of the criteria and
links. The record is replaced in one step, so it is never half written. The evidence keeps `schemaVersion` 2 and can be
checked from the checkout with `check`.

Core refuses a record that the steps above cannot produce. That covers the order and result of the steps, their exit codes,
the place of each log and of the evidence, the reasons, and criteria or links that the agent could change.

The output prints the attempt id, the candidate, the outcome and the reasons. Text from a log is never printed as a
reason: the message gives the path of the log.

## Limits

- **Candidate code runs with the user's permissions, in the same process as the tests.** It can forge the report before
  the verifier reads it, as [Why](#why) shows, and no check after the fact can tell. It can also write anywhere that user
  can, including the judge. `attempt` protects against wrong work and mistakes, not against code written to deceive it.
  The independent review and the person must read the whole diff. An allowed change that touches files, processes, the
  environment or the end of the process has no place in the API.
- **A separate user for the agent is not enough.** It protects the judge while the agent works, but `attempt` then runs the
  candidate's code as the person. To protect the judge, run `attempt` in a disposable container where the judge and the
  approval are read only. The report can still be forged there.
- **The person's own settings still count:** the NuGet configuration, installed tools, the package cache, and variables that
  .NET, MSBuild and Bash read, such as `DOTNET_STARTUP_HOOKS` or `BASH_ENV`. If the agent can write to any of them, it can
  change the build.
- **A process can outlive its limit.** `attempt` ends the command and what is still below it. A process whose parent already
  ended is no longer below it, so it keeps running, although nobody waits for it.
- **The version of the verifier names a commit, not a clean build.** If someone edits the judge, builds it and undoes the
  edit, step 2 does not see it. Tried on 2026-12-24. Build the judge in a new clone and do not work in it.
- **The record is not signed.** It shows what happened, not who ran it.
- **It takes more time and space.** The suite runs twice. With this repository, a complete attempt took 68 seconds and
  213 MB on Linux.
- **Windows is checked less.** Two tests of the package run `attempt` there, with the real SDK, Git and Bash and a [version 2 approval](portable-judge.md). The rest need a Unix shell.

## Acceptance checks

Tests cite the number, such as `Attempts 4`. They use real disposable repositories with their own `check.sh`. In
`AttemptCommandTests` a script stands in for the SDK, so that each kind of failure can be caused on purpose.
`AttemptWithTheSdkTests` repeats 1, 2 and 3 with the real SDK and a small solution. `AttemptRecordTests` covers 15 and `AttemptEnvironmentTests` covers 12. The full path with this repository is run by hand and reported in the pull request. In 1 to 5 the tests also
read the record: its outcome, its reasons and its steps.

1. A correct candidate exits with 0 and `ready-for-review`. The record names the exact candidate and every step. Its paths
   are relative, and each hash matches its file. `check` accepts the evidence from the checkout.
2. The boundary defect exits with 1, `blocked` and `criterion-failed:AC-01`. The shared checks do not run.
3. Code that does not compile exits with 1, `blocked` and `build-failed`. A failed restore exits with 3 and
   `attempt-stopped:restore`.
4. A change outside the scope exits with 4, `needs-person` and the same reasons as `guard`. There is no checkout and
   nothing of the candidate runs.
5. Shared checks that fail after a verified run exit with 3 and `shared-checks-failed`, also when the script or a tool in it
   is missing. A failing demo run inside them changes nothing when they exit with 0.
6. The original bundle and approval are replaced once the record exists, by a script that stands in for `git`. The attempt
   continues with its copies and the record has their hashes. Uncommitted work in the agent's checkout never appears.
7. A verifier built from another commit, or without one, exits with 3. That case, an invalid option, a missing criteria file
   or suite, a suite outside the judge, criteria, links or a suite under an allowed path, and a judge with changes all leave the attempts folder empty.
8. Each kind of refused attempts folder exits with 2, also through a link. So does each file that the SDK would read from
   above it, and one above the judge. The first case of [Why](#why) no longer runs its command.
9. These exit with 3 and `attempt-stopped:<step>`, with the step that applies: an incomplete bundle, a suite without a
   report, and a step out of time, including the shared checks.
10. During the shared checks, each of these stops at `recheck`: a change in the checkout, one in the judge, and an evidence
    file replaced by a valid one from another run. A change in the judge while the build fails or the suite blocks does
    too, and does not exit with 1.
11. An interrupted attempt stays `incomplete`. A second one for the same commit gets its own folder and leaves the first as
    it was.
12. `GIT_DIR`, `VERDICT_TRAIL_DEMO_FAULT` and `GITHUB_STEP_SUMMARY` in the environment change nothing. No hook or monitor
    from the user's Git settings runs, also during the shared checks.
13. Two files that differ only in case, with the same content, exit with 3 and `attempt-stopped:checkout` on every system. So
    do two that differ only in the Unicode form of an accent, two folders that differ only in case, and a file and a folder.
    A path of the approved revision that is not valid UTF-8 does too, and nothing is restored or built.
14. Text that a build, a suite or the shared checks print never appears in the reasons or in the output. The path of the
    log does.
15. Core refuses a record that is malformed or has an unknown property, another `schemaVersion` or a combination that cannot
    happen, such as `ready-for-review` with reasons or without evidence.
16. The judge keeps the same files, including `.git`. `guard`, `verify`, `check` and the dashboard behave as before.
17. The rules for the record are in Core, without Git or processes. The code that runs the steps is not public outside the
    CLI.

## Outside this slice

The Stop hook and the limit of two [corrections](corrections.md), the independent [review](reviews.md) and the
[recorded session](recorded-session.md) have their own contracts. Showing attempts in the dashboard is an idea for
[after M5](../../ROADMAP.md#after-m5).
