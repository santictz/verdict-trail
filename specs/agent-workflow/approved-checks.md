# Approved checks · Technical contract

**Status.** Proposed, 2026-12-25. Not implemented. First slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-013](../../docs/decisions.md#adr-013--run-the-approved-tests-again-on-the-new-code). It uses the terms of the
[frozen checks](frozen-checks.md) and the same approval file.

An agent that changes a test to accept its own defect gets `READY FOR REVIEW`. `guard` finds that change, but it needs a
separate clone and a bundle. This slice lets an ordinary `verify` find it too, in the folder where the work is. With an
approval, `verify` says which approved checks changed and runs the approved tests on the new code.

## Why

Tried on 2026-12-25 in disposable clones of `faa6a8b`, with the SDK 10.0.404 and Git 2.43.0 on Linux. The defect is the
boundary one, in `HalfOpenIntervalOverlapRule`:

| Case | Result |
| --- | --- |
| The defect, and the tests that cover it edited to expect it, in three files | `verify` prints `READY FOR REVIEW` and exits with 0 |
| The same code with the approved tests and specs | AC-01 is `FAILED`, with 201 expected and 409 observed |
| The defect and one new file in the test project, which rewrites the report when the process ends. No approved file changes | `verify` prints `READY FOR REVIEW` and exits with 0 |
| The same code without that file | AC-01 is `FAILED` |
| A class of the API renamed, with the approved tests | They do not compile |
| `git update-index --assume-unchanged` on an edited test | `git status` and `git diff` with the approved commit show nothing |
| `git replace` of the approved commit with one that has the edited test | `git show` gives the edited test as the approved one. With `GIT_NO_REPLACE_OBJECTS=1` it gives the approved one |

So a list of changed files is not enough, and Git's own comparison cannot be trusted in a repository that the agent can
configure.

## Command

```bash
dotnet run --project src/verdict-trail-cli -- verify --criteria <path> --links <path> --approval <any path>
```

`--approval` is the file of the [frozen checks](frozen-checks.md#terms), outside the repository. A person writes it. It names
the approved revision and the folders where the code may change. Everything else in that revision is an **approved check**.

Without `--approval`, `verify` decides as it does today, and its output and report add one line:
`Approved checks: not compared`.

| Exit code | Meaning with `--approval` |
| --- | --- |
| 0 | Both runs are ready for review and no approved check changed |
| 1 | Blocked. The reasons are below |
| 2 | An option or the approval is invalid, the approval is inside the repository, or an allowed path opens the criteria, the links or the suite of either version |
| 3 | A tool failed, as today. Also: the approved revision is not a commit here or not an ancestor of `HEAD`, the approved copy cannot be made or restored, or its suite leaves no report |

## Steps

1. Check the approval, and that its revision is a commit and `HEAD` or an ancestor of it. In a shallow clone the message says to
   fetch the history.
2. Read the state of the code, as today, and [compare](#what-changed) it with the approved revision.
3. Run the current suite, as today.
4. Make the [approved copy](#the-approved-copy), restore it, build it and run its suite.
5. Evaluate that report with the approved criteria and links.
6. Read the state of the code again. If it changed since step 2, stop with 3, as today.

Step 4 also happens when step 3 is blocked, so one run gives every reason. If step 3 stops with 3, there is no step 4.

## What changed

The files of the approved revision are compared with the files on disk, tracked or not ignored, with the exclusions of the
[tree hash](../../README.md#how-a-run-is-tied-to-the-code). An ordinary `.cs` or `.sql` file under an allowed path is code, by
the [rules of `guard`](frozen-checks.md#rules), and is not reported.

| Difference in any other file | Result |
| --- | --- |
| Edited, deleted, or with another mode | `checks-changed:<path>` |
| New | Listed as "Not part of the approved run". It does not block |
| The criteria or the links, when every approved criterion and its links are equal and others were added | Listed in the same way. It does not block |
| Any other difference in the criteria or the links | `checks-changed:<path>` |

- **A new file does not block**, because the approved run leaves it out. Otherwise every new test would need an approval, and
  nobody would use this. A new test inside an approved file does block.
- **Content decides.** The bytes on disk are compared with the bytes of the approved object, not with `git status` or
  `git diff`. A rename is a deletion and a new file.
- **Reading the approved revision** uses only `git ls-tree` and `git cat-file`, without replacements, grafts or lazy fetches.
  `git archive` is not used, because attributes in `.git` can leave files out of it.

## The approved copy

A new folder in the system's temporary folder that only this user can open, deleted at the end. It has:

- every approved check, as it is in the approved revision.
- the code that is on disk now: the ordinary `.cs` and `.sql` files under the allowed paths, also the new ones. A file of that kind
  that was deleted on disk is not there.

So a new test file, a new `Directory.Build.targets` or a changed project file never reaches this run. Before the build, the folders
above it are checked for the files that the SDK reads, as [`attempt`](attempts.md#places) does. One of them stops with 2.

Its suite runs with the same variables and limits as the current one. The files that it leaves are copied to the run folder:

```text
artifacts/runs/<run id>/
  evidence.json  report.md  results.trx  observations.jsonl  test-output.log
  approved/      criteria.json  links.json  results.trx  observations.jsonl  build.log  test-output.log
```

## Reasons

| Code | Meaning |
| --- | --- |
| `checks-changed:<path>` | An approved check is not as it was approved. The path is printed as `guard` does |
| `approved-checks:<reason>` | The approved tests do not accept the new code. `<reason>` is one that exists already, such as `criterion-failed:AC-01`, `test-process-exit-code:2`, `tool-timeout` or `build-failed` |

The decision is ready only when the current run, the approved run and the comparison give no reason. The output shows the
approved run after the current one, only for the criteria where they differ:

```text
  AC-01  PASSED      Adjacent booking is accepted
  ...
  Approved checks:  compared with <full SHA>
  AC-01  FAILED      with the approved tests: expected 201, observed 409
  Decision:  BLOCKED
    - checks-changed:samples/Reservations.Api.Tests/ReservationAcceptanceTests.cs
    - approved-checks:criterion-failed:AC-01
```

`checks-changed` alone means that a check changed and the approved ones still pass. With `approved-checks`, the code does not do
what was agreed.

## When the requirement really changed

A person reads the change of the criteria or the tests, and approves the commit that has it by writing a new approval file. There
is no option to ignore a reason. The simplest order is the one this repository uses: first the commit with the agreed tests, then the
approval, then the code.

`approved-checks:build-failed` usually means that the code changed something that the tests use. The person decides if that was agreed.

## Evidence

Evidence with an approval has `schemaVersion` 3. It is version 2 plus one field, `approved`:

| Field | Content |
| --- | --- |
| `revision`, `approvalSha256`, `allowedPaths` | What was approved |
| `differences` | Each path that is not code and differs: the printed path, `changed`, `deleted` or `added`, and if it blocks |
| `inputs` | As the one of the current run, for the files in `approved/` |
| `buildFailed` | True when the approved copy does not compile. Then there is no report, no exit code and no criteria |
| `criteria` | The result of each approved criterion |

- **Evidence without an approval stays in version 2**, byte for byte. Version 2 files, the recordings included, can still be read.
- **`check`** evaluates both reports again and confirms that the decision follows from them and from `differences`. It does not
  need the approval or the approved revision: `evidence-stale` already covers any later change in the files.
- **The dashboard** reads both versions, shows the new reasons with their code, as any other, and says "Compared with approved
  revision" with its SHA, or "Approved checks: not compared". It runs no new Git query.
- **`evaluate`, `demo`, `guard`, `attempt` and `replay` do not change.** `attempt` needs no approved run, because `guard` lets no
  check change, not even a new file.

## Limits

- **Who writes the approval matters.** An agent with the person's access can edit that file, the tool or the evidence. Keep the
  approval where the agent cannot write, such as a protected value in CI. The output always shows the SHA, so that a person can compare it.
- **A weak test stays weak.** If the approved test did not cover the case, both runs pass. That is another slice of M5.
- **Code can still forge the report.** The case of the new file is solved for the test project. The same trick inside an allowed
  path is not, as in [attempts](attempts.md#limits). A person has to read the diff.
- **Only `.cs` and `.sql` files count as code**, as in `guard`. A new package or a Razor page needs an approval. The slice of M5 for
  other repositories has to widen this for both commands.
- **Ignored files are not in the copy.** A suite that needs a local settings file fails there. So does one that needs `.git`.
- **The suite runs twice** and is restored and built again.
- **Line endings.** Where Git converts them on checkout, unchanged files look changed. It blocks, and never hides a change.
- **Windows is not checked.**

## Acceptance checks

Tests cite the number, such as `Approved checks 4`. They use real disposable repositories and a script that stands in for the SDK, as
those of `attempt`. One test repeats 1, 2 and 3 with the real SDK and a small solution.

1. Correct code and no changed check exits with 0. The evidence has version 3, the approved revision and both results.
2. The first case of [Why](#why) exits with 1, with `checks-changed` for each of the three files and `approved-checks:criterion-failed:AC-01`,
   although every current criterion is `PASSED`.
3. The case of the new file exits with 1 and `approved-checks:criterion-failed:AC-01`. The file is listed, without `checks-changed`.
4. A harmless edit of an approved test exits with 1 and only `checks-changed:<path>`. So does a changed mode, and a deleted file. A rename gives
   the old path as a reason and lists the new one.
5. A new test file, and a new criterion with its link, exit with 0 and are listed. These exit with 1: a removed criterion, a changed
   text of one, a removed or changed link, a removed case and another suite.
6. A change to `Directory.Build.props`, `global.json` or a project file, also under an allowed path, is reported. The approved run uses the
   approved version. A new `Directory.Build.targets` is listed, and its commands do not run in that run.
7. Code that is new, edited or deleted under an allowed path is in the approved copy as it is on disk, committed or not.
8. Code that does not compile with the approved tests exits with 1 and `approved-checks:build-failed`. An approved suite out of time
   gives `approved-checks:tool-timeout` and exits with 3, as the current one. A failed restore or a missing report exits with 3.
9. An edited test hidden with `--assume-unchanged` or `--skip-worktree`, a replaced approved commit, a clean filter and attributes that leave a file out
   of an archive change nothing: the edit is reported.
10. These exit with 2: a malformed approval, one inside the repository, also through a link, and an allowed path that opens the criteria, the links or the
    suite, in the approved revision or on disk. These exit with 3: an unknown revision, one that is a tag or a tree, one that is not an
    ancestor of `HEAD`, and a shallow clone without it.
11. Without `--approval`, the evidence is equal to that of today and the output says that the checks were not compared.
12. `check` accepts evidence of version 3 and gives the same decision. It finds a changed report, criteria or links in `approved/`, a
    removed reason and a result that does not follow. Version 2 evidence and `replay` work as before.
13. Core refuses evidence of version 3 without `approved`, version 2 with it, imported evidence with it, and a build that failed
    together with a report.
14. The temporary folder is gone after a success, a block and a failure. The repository keeps the same files, except the run folder.
15. A path with a line feed or another hidden character stays on one line in the output, the report and the evidence.
16. The dashboard shows both reasons with their code and the approved revision, and a version 2 run as not compared.
17. The rules that classify the differences and decide are in Core, without Git, files or processes.

## Outside this slice

Other test frameworks, the NuGet tool, weak tests, and `guard` and `attempt` for other repositories are the next slices of
[M5](../../ROADMAP.md#m5-public-release). Using the approval in this repository's CI needs a place where the agent cannot write it,
and Santiago decides it when this slice works.
