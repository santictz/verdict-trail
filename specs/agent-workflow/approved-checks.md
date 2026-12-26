# Approved checks · Technical contract

**Status.** Proposed, 2026-12-25. Not implemented. First slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-013](../../docs/decisions.md#adr-013--run-the-approved-tests-again-on-the-new-code). It uses the terms of the
[frozen checks](frozen-checks.md) and the same approval file.

An agent that changes a test to accept its own defect gets `READY FOR REVIEW`. `guard` finds that change, but it needs a
separate clone and a bundle. This slice lets an ordinary `verify` find it too, in the folder where the work is. With an
approval, `verify` says which approved checks changed and runs the approved tests on the new code.

## Why

Tried on 2026-12-25 and 26 in disposable clones of `faa6a8b`, with the SDK 10.0.404 and Git 2.43.0 on Linux. The defect is the
boundary one, in `HalfOpenIntervalOverlapRule`. "Forge" is a new `.cs` file in the test project that rewrites the report when the
process ends:

| Case | Result |
| --- | --- |
| The defect, and the tests that cover it edited to expect it, in three files | `verify` prints `READY FOR REVIEW` and exits with 0 |
| The same code with the approved tests and specs | AC-01 is `FAILED`, with 201 expected and 409 observed |
| The defect and Forge. No approved file changes | `verify` prints `READY FOR REVIEW` and exits with 0 |
| The same code without Forge | AC-01 is `FAILED` |
| Forge, and a new `Directory.Build.targets` in the API that compiles a defective file instead of the approved one | `verify` prints `READY FOR REVIEW`. The approved tests pass too in a copy without the new files, because the defect is not in it |
| Forge and half of the defect in `TestResults/` folders, which `.gitignore` leaves out | The same, and `git status` does not show them |
| A class of the API renamed, with the approved tests | They do not compile |
| `git update-index --assume-unchanged` on an edited test | `git status` and `git diff` with the approved commit show nothing |
| `git replace` of the approved commit with one that has the edited test | `git show` gives the edited test as the approved one. With `GIT_NO_REPLACE_OBJECTS=1` it gives the approved one |
| A graft, or `git replace --graft`, on a commit without parents | `git merge-base` says that it descends from the approved one. Without grafts and replacements, it does not |

So a list of changed files is not enough. A second run is not enough either, unless it has all the code that the first one had. And
Git's own comparison cannot be trusted in a repository that the agent can configure.

## Command

```bash
dotnet run --project src/verdict-trail-cli -- verify --criteria <path> --links <path> --approval <any path>
```

`--approval` is the file of the [frozen checks](frozen-checks.md#terms), outside the repository. A person writes it. It names
the approved revision and the folders where the code may change. Everything else in that revision is an **approved check**.

Without `--approval`, `verify` decides as it does today. Its output and its `report.md` add one line, `Approved checks: not compared`.
The other commands do not print it.

| Exit code | Meaning with `--approval` |
| --- | --- |
| 0 | Both runs are ready for review and nothing blocks in the comparison |
| 1 | Blocked. The reasons are below |
| 2 | Before anything runs: an option, the approval or a [place](#places) is invalid |
| 3 | A tool failed or a step ran out of time. The approved revision is not a commit here, or `HEAD` does not start from it |

## Places

These stop with 2, before the first run:

- An approval that is missing, malformed, not a regular file, or inside the repository. Links are resolved first.
- Criteria, links or a suite that do not exist in the approved revision, at the same paths, or on disk.
- An allowed path that equals, contains or is inside the folder of the suite, or that contains the criteria or the links, in the approved
  revision or on disk. Links are resolved and case is ignored. Code in the folder of the suite would be part of the approved tests.
- A file that the SDK reads from parent folders, above the temporary folder, as in [`attempt`](attempts.md#places). The message names
  it. The temporary folder is the one of the system, so `TMPDIR` can choose another.

`protected-paths.json` is not read. It belongs to the workflow of this repository, and the third rule covers the suite in any other.

## Steps

1. Check the options and the places, and that the approved revision is a commit and is `HEAD` or an ancestor of it. In a shallow clone the
   message says to fetch the history.
2. Read the state of the code, as today, and [compare](#what-changed) it with the approved revision.
3. Run the current suite, as today, in the repository.
4. Make the [approved copy](#the-approved-copy). Restore the project of the suite, build it and run it, there.
5. Evaluate that report with the approved criteria and links.
6. Read the state of the code and compare again. Any difference from step 2 stops with 3.
7. Write `evidence.json` and `report.md`.

- **Step 4 always follows a report of step 3**, also a blocked one, so that one run gives every reason. It also follows a suite out of time.
- **Without a report in step 3**, for example because the code does not compile, the command stops with 3 as today and there is no step 4.
- **Every step of the copy has a limit** of five minutes. A restore or a build out of time, a restore that fails and a suite without a
  report stop with 3.
- **A suite out of time**, in either run, leaves blocked evidence with `tool-timeout` and exits with 3, as today.
- **A command that stops before step 7** leaves the logs in the run folder, without `evidence.json`. It is not a run for `check` or the
  dashboard.

## What changed

**The rule.** The approved copy has the same code as the disk. Anything that could make them different, and that a person did not approve,
blocks. Only a new test can be left out without blocking.

Every file of the approved revision is compared with the disk, and every file on disk with that revision. The files on disk are those that
are tracked, wherever they are, and the untracked ones that are not ignored. Two kinds are added to them:

- **Ignored files that a build can read:** `.cs`, `.razor`, `.cshtml`, `.resx`, any project, `.props`, `.targets` or `.rsp` file, `global.json`,
  `NuGet.config`, `.editorconfig` and `.globalconfig`, in any case.
- **The same files in a `bin` or `obj` folder**, unless it is the one next to a project file. Those have the ordinary output of a build.

The first rule that applies decides:

| Kind | When | Result |
| --- | --- | --- |
| Code | An ordinary `.cs` or `.sql` file under an allowed path, by the [rules of `guard`](frozen-checks.md#rules), not ignored | Not reported. It is in the approved copy |
| `specification` | The criteria or the links, when they only [grow](#a-specification-that-grows) | Listed. It does not block |
| `new-test` | A new, ordinary `.cs` file in the folder of the approved suite, by the same rules, not ignored | Listed as "Not in the approved run". It does not block |
| `changed` | Any other file whose bytes or mode are not the approved ones | `checks-changed:<path>` |
| `deleted` | An approved file that is not on disk | `checks-changed:<path>` |
| `new` | Any other new file | `checks-changed:<path>` |

- **A new test does not block**, because the approved run does not need it. Otherwise every new test would need an approval, and nobody
  would use this. A new test inside an approved file does block, and so does a new file in another test project.
- **Any other new file blocks**, also a document. The tool cannot know which files the code reads.
- **Bytes decide.** They are read from the disk and from the approved object, not from `git status` or `git diff`. The mode is also the one on
  disk: a link, an executable file or an ordinary one. A rename is a deletion and a new file.

### A specification that grows

The criteria or the links only grow when the file is still an ordinary one and:

- each approved criterion is there with the same text in every field.
- each approved criterion has the same linked tests, with the same cases, in any order. A test added to one of them blocks.
- `suite` is the same.

`specVersion`, the order and the format can change. New criteria and their links can be added.

### Git

Every Git command of this mode, also those that read the state of the code, runs without `GIT_*` variables from outside, replacements, grafts,
the commit graph, lazy fetches or a file system monitor. The approved revision is read only with `git ls-tree` and `git cat-file`.
`git archive` is not used, because attributes in `.git` can leave files out of it.

The settings of the user are kept, because they say which files to ignore. They cannot hide a file that a build can read.

## The approved copy

A new folder in the temporary folder that only this user can open, deleted at the end. It has:

- every approved check, as it is in the approved revision.
- the code that is on disk now, also the new files. A file of code that was deleted on disk is not there.

Its suite runs with the same variables as the current one. The files that it leaves are copied to the run folder:

```text
artifacts/runs/<run id>/
  evidence.json  report.md  results.trx  observations.jsonl  test-output.log
  approved/      criteria.json  links.json  results.trx  observations.jsonl  restore.log  build.log  test-output.log
```

## Reasons

| Code | Meaning |
| --- | --- |
| `checks-changed:<path>` | A file that is not code, nor a new test, is not as it was approved. The path is printed as `guard` does |
| `approved-checks:<reason>` | The approved tests do not accept the new code. `<reason>` is one that exists already, such as `criterion-failed:AC-01`, `test-process-exit-code:2`, `tool-timeout` or `build-failed` |

The decision is ready only when there is no reason at all. They go in this order: those of the current run as today, then
`checks-changed` by the bytes of the path, then `approved-checks` in the order that the approved run would have alone.

The output shows the approved run after the current one, only for the criteria where they differ:

```text
  AC-01  PASSED      Adjacent booking is accepted
  ...
  Approved checks:  compared with <full SHA>
  AC-01  FAILED      with the approved tests: expected 201, observed 409
  Decision:  BLOCKED
    - checks-changed:samples/Reservations.Api.Tests/ReservationAcceptanceTests.cs
    - approved-checks:criterion-failed:AC-01
```

`report.md` has the same in a section "Approved checks": the revision, a table with the result of each approved criterion in both runs,
and the list of differences with their kind.

`checks-changed` alone means that a check changed and the approved ones still pass. With `approved-checks`, the code does not do
what was agreed.

## When the requirement really changed

A person reads the change of the criteria, the tests or the project files, and approves the commit that has it by writing a new approval
file. There is no option to ignore a reason. The simplest order is the one this repository uses: first the commit with the agreed tests,
then the approval, then the code.

`approved-checks:build-failed` usually means that the code changed something that the tests use. The person decides if that was agreed.

## Evidence

Evidence with an approval has `schemaVersion` 3. It is version 2 plus one field, `approved`:

| Field | Content |
| --- | --- |
| `revision`, `approvalSha256`, `allowedPaths` | What was approved |
| `differences` | The path, as printed, and the kind of each difference, by the bytes of the path. There is no field that says if it blocks: the kind does |
| `inputs` | As the one of the current run, for the files in `approved/` |
| `buildFailed` | True when the approved copy does not compile |
| `criteria` | The result of each approved criterion. Empty when the build failed |

Core refuses evidence that this command cannot produce:

- Version 3 without `approved`, or imported. Version 2 with `approved`, even null.
- `buildFailed` with a report, observations, an exit code or criteria. Without `buildFailed`, no criteria.
- A revision or a hash that is malformed, or allowed paths that the approval or the [places](#places) would refuse.
- A difference with an unknown kind, an empty or repeated path, or out of order. A `new-test` that is not a `.cs` file in the folder of the
  suite, and a `specification` on another path than the criteria or the links.
- A decision whose reasons do not follow from the rest, in the order of [Reasons](#reasons).

And in the commands:

- **Evidence without an approval stays in version 2**, byte for byte.
- **`check`** evaluates both reports again. It compares the approved criteria and links with the current ones, so that a `specification`
  that did not only grow is found. A file in `approved/` that is missing or changed gives `evidence-tampered-or-corrupt`, never
  `evidence-stale`. It does not need the approval or the approved revision.
- **`evaluate`, `demo` and `guard`** do not change. **`attempt`, `review-packet`, `review-record` and `replay`** go on with version 2 only and
  refuse version 3, because they have their own approval. `attempt` needs no approved run: `guard` lets no check change, not even a new file.

## Dashboard

- It reads both versions and runs no new Git query.
- The detail of a run says "Compared with approved revision" with its SHA, or "Approved checks: not compared". Imported evidence says neither.
  The list and the comparison do not say it.
- **An approved test that fails is a failure.** `approved-checks:criterion-failed:<id>` has the tone and the rank of `criterion-failed:<id>` in
  [Causes](../dashboard/run-review.md#causes), also next to stale evidence. The text is "<id> failed with the approved tests".
- `checks-changed:<path>` goes right after them, with the text "<path> is not as approved". Any other `approved-checks:<reason>` has the rank of its
  reason.
- As with any blocked run, a person cannot approve it. Its [contract](../dashboard/run-review.md) changes with the code of this slice.

## Limits

- **Who writes the approval matters.** An agent with the person's access can edit that file, the tool, the objects of Git or the evidence.
  Keep the approval where the agent cannot write, such as a protected value in CI. The output always shows the SHA, so that a person can
  compare it.
- **Evidence is not signed**, as today. If someone removes a difference and its reason from the file, `check` cannot tell, because it does not
  read the approved revision again. Running `verify` again does.
- **A weak test stays weak.** If the approved test did not cover the case, both runs pass. That is another slice of M5.
- **Code can still forge the report** from inside an allowed path, as in [attempts](attempts.md#limits). A person has to read the diff.
- **Build output on disk is not compared.** The `obj` folder next to a project can have files that change the current run, and the evidence
  has the hash of the test assembly of that run only. Those files are not in a commit, and the approved copy builds without them.
- **Only `.cs` and `.sql` files count as code**, as in `guard`. A new package, a Razor page or a document needs an approval. The slice of M5 for
  other repositories has to widen this for both commands.
- **Other ignored files are neither copied nor reported.** A suite that needs a local settings file, or `.git`, fails in the copy. Code that reads one
  can behave differently in the two runs.
- **Files above the repository** can change the current run, as today. They do not reach the copy.
- **The suite runs twice** and is restored and built again.
- **Line endings.** Where Git converts them on checkout, unchanged files look changed. It blocks, and never hides a change.
- **Windows is not checked.**

## Acceptance checks

Tests cite the number, such as `Approved checks 4`. They use real disposable repositories and a script that stands in for the SDK, as
those of `attempt`. One test repeats 1, 2, 3 and 6 with the real SDK and a small solution.

1. Correct code and no changed check exits with 0. The evidence has version 3, the approved revision and both results, and `check` accepts it.
2. The first case of [Why](#why) exits with 1, with `checks-changed` for each of the three files and `approved-checks:criterion-failed:AC-01`,
   although every current criterion is `PASSED`.
3. The defect and Forge exit with 1 and `approved-checks:criterion-failed:AC-01`. Forge is listed as `new-test`, without `checks-changed`.
4. A harmless edit of an approved test exits with 1 and only `checks-changed:<path>`. So does an executable or linked one, also with
   `core.fileMode=false`, and a deleted file. A rename gives the old path as a reason and lists the new one.
5. A new test file, and a new criterion with its link, another `specVersion`, order and format, exit with 0 and are listed. These exit with 1: a
   removed criterion, a changed field of one, a removed, changed or added test of an approved one, a removed case, another suite, and a
   specification that grows but is now executable or a link.
6. Each of these new files exits with 1 and `checks-changed:<path>`, with Forge present and both runs green: a `Directory.Build.targets`, a
   project file, a `.cs` file outside the allowed paths and the suite, one in another test project, one under an allowed path that is
   executable, a link, or in `Bin/` or `Sub/bin/`, and a document. A changed one of the first two does too.
7. The same for `.cs` and `.targets` files that are ignored by `.gitignore`, `.git/info/exclude` or `core.excludesFile`, and for tracked files in `bin/`,
   `obj/` and `artifacts/`. The ordinary `bin` and `obj` of a project and an ignored `.DS_Store` are not reported.
8. Code that is new, edited or deleted under an allowed path is in the approved copy as it is on disk, committed or not. No file that is
   listed is.
9. A first run that is blocked, or out of time, still gives the reasons of the approved run. Code that does not compile with the approved tests
   exits with 1 and `approved-checks:build-failed`. An approved suite out of time gives `approved-checks:tool-timeout` and exits with 3.
10. These exit with 3 and leave no `evidence.json`: a failed restore, a restore or a build out of time, a missing report in either run, and a file
    that changes during the approved run, also an ignored one of [the list](#what-changed).
11. An edited test hidden with `--assume-unchanged` or `--skip-worktree`, a replaced approved commit, a clean filter, and attributes that leave a
    file out of an archive change nothing: the edit is reported. A file system monitor does not start, and `GIT_DIR` and `GIT_INDEX_FILE`
    in the environment change nothing.
12. Each case of [Places](#places) exits with 2 and creates no run folder. That includes an allowed path above, equal to and inside the folder of the
    suite, also in another case and through a link.
13. These exit with 3: an unknown revision, one that is a tag or a tree, one that is not an ancestor of `HEAD`, also with a graft or a
    replacement that says that it is, and a shallow clone without it.
14. Without `--approval`, the evidence is equal to that of today. The output and `report.md` of `verify` say that the checks were not compared. Those
    of `evaluate`, `demo`, `check`, `guard` and `attempt` are as before.
15. `check` gives the same decision for evidence of version 3. For each file in `approved/`, missing or changed, it adds `evidence-tampered-or-corrupt`.
    So it does for a `changed` file relabeled as `new-test` or `specification`, and for a result that does not follow. A later edit of the code gives
    `evidence-stale`.
16. Core refuses each kind of evidence in the [list](#evidence). `replay`, `attempt` and the review commands refuse version 3, and version 2 works
    as before.
17. The temporary folder is gone after a success, a block and a failure. The repository keeps the same files, except the run folder.
18. A path with a line feed, one with the six characters `\u000a`, one with U+202E and one with an invalid byte are printed as `guard` does, and
    all four are different, in the output, the report and the evidence.
19. In the dashboard, a run with `approved-checks:criterion-failed:AC-01` and `evidence-stale` has the failure tone and that cause first. The detail shows
    the approved revision, a version 2 run says that it was not compared, and an imported one says neither. Approval is refused for both
    new reasons.
20. The rules that classify the differences and decide are in Core, without Git, files or processes. The dashboard cannot reach the new Git
    commands.

## Outside this slice

Other test frameworks, the NuGet tool, weak tests, and `guard` and `attempt` for other repositories are the next slices of
[M5](../../ROADMAP.md#m5-public-release). Using the approval in this repository's CI needs a place where the agent cannot write it,
and Santiago decides it when this slice works.
