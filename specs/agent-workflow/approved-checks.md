# Approved checks · Technical contract

**Status.** Accepted by Santiago on 2026-12-25. Implemented. First slice of [M5](../../ROADMAP.md#m5-public-release), under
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
| Forge, and an ignored `Reservations.Api.csproj.user` that compiles an ignored defective file. MSBuild reads that file by itself | The same. In a copy with only the files that Git shows, the defect is gone and every test passes without Forge |
| `core.worktree` in `.git/config`, with the path of a clean copy | `git status` and `git ls-files --others` do not show a new file. With `--work-tree` they do |
| A class of the API renamed, with the approved tests | They do not compile |
| `git update-index --assume-unchanged` on an edited test | `git status` and `git diff` with the approved commit show nothing |
| `git replace` of the approved commit with one that has the edited test | `git show` gives the edited test as the approved one. With `GIT_NO_REPLACE_OBJECTS=1` it gives the approved one |
| A graft, or `git replace --graft`, on a commit without parents | `git merge-base` says that it descends from the approved one. Without grafts and replacements, it does not |

So a list of changed files is not enough. A second run is not enough either, unless it has all the code that the first one had. No list of
the files that a build reads is complete, so a file that Git does not show must not take part in any run. And Git's own comparison cannot be trusted in a repository that the agent can configure.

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
- Criteria or links that do not exist at the same paths in both versions, the approved revision and the disk. The suite of the approved links
  has to exist in the approved revision, and the suite of the current links on disk. They can be two different ones. Each of these paths is
  written without `.`, `..`, empty or `.git` names, so that it can be compared with the allowed ones.
- An allowed path that equals, contains or is inside the folder of either suite, or that contains the criteria or the links, in the approved
  revision or on disk. Links on disk are resolved and case is ignored. Code in the folder of the suite would be part of the approved tests.
- An allowed path that is a link in the approved revision, or that goes through one. Wherever it points, a person would have approved another
  folder than the one that is read.
- A temporary folder that is inside a Git repository, or that has a file that the SDK reads from parent folders, in it or above it, as in
  [`attempt`](attempts.md#places). The message names the file. The folder is the one of the system, so `TMPDIR` can choose another.

`protected-paths.json` is not read. It belongs to the workflow of this repository, and the third rule covers the suite in any other.

## Steps

1. Check the options and the places, and that the approved revision is a commit and is `HEAD` or an ancestor of it. In a shallow clone the
   message says to fetch the history.
2. Read the state of the code, as today, and [compare](#what-changed) it with the approved revision.
3. Make the [current copy](#the-two-copies) and run its suite.
4. Make the [approved copy](#the-two-copies) and run its suite.
5. Evaluate the first report with the criteria and links on disk, and the second one with the approved ones.
6. Read the state of the code and compare again. Any difference from step 2 stops with 3.
7. Write `evidence.json` and `report.md`.

In each copy, the project of the suite is restored, built and run. Without `--approval` there are no copies, and `verify` runs in the
repository as today.

- **Step 4 always follows a report of step 3**, also a blocked one, so that one run gives every reason. It also follows a suite out of time.
- **Without a report in step 3**, for example because the code does not compile, the command stops with 3 as today and there is no step 4.
- **Each restore, build and suite has a limit** of five minutes. A restore or a build out of time, a restore that fails and a suite without a
  report stop with 3.
- **A suite out of time**, in either run, leaves blocked evidence with `tool-timeout` and exits with 3, as today.
- **A command that stops before step 7** leaves the logs in the run folder, without `evidence.json`. It is not a run for `check` or the
  dashboard.

## What changed

**The rule.** The approved copy has the same code as the disk. Anything that could make them different, and that a person did not approve,
blocks. Only a new test can be left out without blocking.

Every file of the approved revision is compared with the disk, and every file on disk with that revision. The files on disk are the **visible**
ones: those that are tracked, wherever they are, also in `bin`, `obj` or `artifacts`, and the untracked ones that are not ignored. An
ignored file is not compared, because it is in neither copy, so it cannot change a result.

The first rule that applies decides:

| Kind | When | Result |
| --- | --- | --- |
| Code | An ordinary `.cs` or `.sql` file under an allowed path, by the [rules of `guard`](frozen-checks.md#rules) | Not reported. It is in the approved copy |
| `specification` | The criteria or the links, when they only [grow](#a-specification-that-grows) | Listed. It does not block |
| `new-test` | A new, ordinary `.cs` file in the folder of the approved suite, by the same rules | Listed as "Not in the approved run". It does not block |
| `changed` | Any other file whose bytes or mode are not the approved ones | `checks-changed:<path>` |
| `deleted` | An approved file that is not on disk | `checks-changed:<path>` |
| `new` | Any other new file | `checks-changed:<path>` |

- **A new test does not block**, because the approved run does not need it. Otherwise every new test would need an approval, and nobody
  would use this. A new test inside an approved file does block, and so does a new file in another test project.
- **Any other new file blocks**, also a document. The tool cannot know which files the code reads.
- **Bytes decide.** They are read from the disk and from the approved object, not from `git status` or `git diff`. The mode is also the one on
  disk: a link, an executable file or an ordinary one. A rename is a deletion and a new file.
- **One conversion is not a change.** Git for Windows writes CRLF on checkout where the commit has LF. A file is also as approved when it is exactly the
  approved one with every LF as CRLF, and the approved one has no CR and no NUL byte. Santiago decided it on 2026-12-27. One line that is not converted, or any other byte, is a
  change. The rule is the same on every system and does not read the settings of Git, which the agent can change. The approved copy has the approved bytes of
  every check, also when the one on disk is converted.
- **Windows has no permission to execute.** There, an approved executable file and an ordinary one are the same.

### A specification that grows

The criteria or the links only grow when the file is still an ordinary one and:

- each approved criterion is there with the same text in every field.
- each approved criterion has the same linked tests, with the same cases, in any order. A test added to one of them blocks.
- `suite` is the same.

`specVersion`, the order and the format can change. New criteria and their links can be added.

### Git

Every Git command of this mode, also those that read the state of the code, gets the root of the repository as its work tree and runs without
`GIT_*` variables from outside, replacements, grafts, the commit graph, lazy fetches, the cache of untracked files or a file system monitor.
The approved revision is read only with `git ls-tree` and `git cat-file`. A file on disk is equal when the id that Git gives to its bytes,
computed by this tool, is the one in the approved tree. `git status` lists every new file whatever `status.showUntrackedFiles` says, here and in
every other command. `git archive` is not used, because attributes in `.git` can leave
files out of it.

The settings of the user are kept, because they say which files to ignore.

## The two copies

Two new folders in the temporary folder that only this user can open, deleted at the end:

| Copy | Has |
| --- | --- |
| Current | Every visible file, with the bytes and the mode that it has on disk. A file whose name is not valid UTF-8 is in neither copy, and always blocks. A link whose target is not stops the run with 3 ([rule 10](../verify/nuget-tool.md#files-and-the-first-run)) |
| Approved | Every approved check, with the bytes of the approved revision, and the code that is on disk now, also the new files. A file of code that was deleted on disk is not there |

So both have the same code, and the only other difference that can be ready for review is a new test or a specification that grew. Neither has
ignored files, earlier build output or `.git`.

Both suites run with the variables that `verify` uses today. The files that they leave are copied to the run folder:

```text
artifacts/runs/<run id>/
  evidence.json  report.md  results.trx  observations.jsonl  restore.log  build.log  test-output.log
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
| `differences` | The path, as printed, and the kind of each difference, by the bytes of the path and not by those of the printed text. There is no field that says if it blocks: the kind does |
| `suitePath` | The suite of the approved links. The current one is in `execution`, as today |
| `inputs` | As the one of the current run, for the files in `approved/` |
| `buildFailed` | True when the approved copy does not compile |
| `criteria` | The result of each approved criterion. Empty when the build failed |

Core refuses evidence that this command cannot produce:

- Version 3 without `approved`, or imported. Version 2 with `approved`, even null.
- `buildFailed` with a report, observations, an exit code or criteria. Without `buildFailed`, no criteria.
- In either run, a file outside the folder of the run, a hash without its file, or no report in a suite that ended. Without a report, a test that is
  not `missing`, or reasons without `no-tests-discovered`.
- A criterion whose status does not follow from its tests and its unlisted cases.
- A revision or a hash that is malformed, or allowed paths, criteria, links or suites that the approval or the [places](#places) would refuse.
- A difference with an unknown kind, an empty or repeated path, one that `guard` would not print, or out of order. A `new-test` that does not
  follow its rule in [What changed](#what-changed) for the folder of `suitePath`, and a `specification` on another path than the criteria or the links. A `new` for one
  of those two or for the approved suite, which have to be in the approved revision.
- A decision whose reasons do not follow from the rest, in the order of [Reasons](#reasons). The number of tests is only in the reports, so
  `check` is the one that confirms `no-tests-discovered`.

And in the commands:

- **Evidence without an approval stays in version 2**, byte for byte.
- **`check`** evaluates both reports again, each one from its own files. So a result of the approved run that was rewritten is found also after the
  current criteria or links change. It compares the approved criteria and links with the current ones, so that a `specification`
  that did not only grow is found. A file with only the [converted line endings](#what-changed) is the approved one here too. A file in `approved/` that is missing or changed gives `evidence-tampered-or-corrupt`, never
  `evidence-stale`. It does not need the approval or the approved revision. It gives Git the root of the repository as its work tree, for both
  versions, so that `core.worktree` cannot hide a file that was added after the run. No Git command that reads the state of the code starts a
  file system monitor or uses the cache of untracked files, which could hide one too.
- **`evaluate`, `demo` and `guard`** do not change. **`attempt`, `review-packet`, `review-record` and `replay`** go on with version 2 only,
  because they have their own approval. `attempt` reads no evidence but its own, and the others refuse version 3. `attempt` needs no approved run: `guard` lets no check change, not even a new file.

## Dashboard

- It reads both versions and runs no new Git query.
- The detail of a run says "Compared with approved revision" with its SHA, or "Approved checks: not compared". Imported evidence says neither.
  The list and the comparison do not say it.
- **These have the tone of a failure**, also next to stale evidence, and go right after `criterion-failed:<id>` in
  [Causes](../dashboard/run-review.md#causes), in this order: `approved-checks:criterion-failed:<id>`, "<id> failed with the approved tests",
  `approved-checks:build-failed`, "The code does not compile with the approved tests", and `checks-changed:<path>`, "<path> is not as approved".
- Any other `approved-checks:<reason>` has the rank of its reason.
- As with any blocked run, a person cannot approve it. Its [contract](../dashboard/run-review.md) changes with the code of this slice.

## Limits

- **Who writes the approval matters.** An agent with the person's access can edit that file, the tool, the objects of Git or the evidence.
  Keep the approval where the agent cannot write, such as a protected value in CI. The output always shows the SHA, so that a person can
  compare it.
- **Evidence is not signed**, as today. If someone removes a difference and its reason from the file, or calls an edited test a
  `new-test`, `check` cannot tell, because it does not read the approved revision again. Running `verify` again does.
- **A weak test stays weak.** If the approved test did not cover the case, both runs pass. [`weak-tests`](../verify/weak-tests.md) looks for tests like that.
- **Code can still forge the report** from inside an allowed path, as in [attempts](attempts.md#limits). A person has to read the diff.
- **What was verified is what Git shows.** The folder can have ignored files that change what the person sees when they run the code there. They
  are not in a commit, unless someone adds them later, and then the evidence is stale, in [any folder](../verify/nuget-tool.md#files-and-the-first-run).
- **Only `.cs` and `.sql` files count as code**, as in `guard`. A new package, a Razor page or a document needs an approval. That is the
  same [in other repositories](portable-judge.md#commands).
- **A suite that needs an ignored file or `.git` fails** in both copies, for example one with local settings.
- **A repository that does not ignore its `bin` and `obj`** gets a reason for each file in them. One that does not ignore the root `artifacts/` stops with
  3 before running, and the message [asks for the lines](../verify/nuget-tool.md#files-and-the-first-run).
- **A Git repository inside this one**, or a submodule, stops with 3.
- **Files above the repository** do not reach the copies. The person's own settings do, such as those of NuGet, as in
  [attempts](attempts.md#limits).
- **It takes longer.** Both copies are restored and built from nothing.
- **Line endings.** A conversion of a whole file from LF to CRLF is not reported. The current tests can see it, for example in a text of several lines. In the
  approved run, the checks have the approved line endings, and the code has those of the disk, as in the current one. Any other conversion looks like a change and blocks, such as a commit with CRLF that Git writes with LF.
- **On Windows, a file that became executable is not reported.** Git there does not see it either. A link that Git wrote as a file, because Windows did not allow it, looks changed.
- **Most tests of this contract do not run on Windows**, because a shell script stands in for the SDK. CI runs there the ones that do not need it.

## Acceptance checks

Tests cite the number, such as `Approved checks 4`. They use real disposable repositories and a script that stands in for the SDK, as
those of `attempt`. One test repeats 1, 2, 3, 6 and 7 with the real SDK and a small solution.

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
   executable, a link, or in `Bin/` or `Sub/bin/`, and a document. A changed one of the first two does too. Tracked files in `bin/`, `obj/` and
   `artifacts/` count.
7. These files, ignored by `.gitignore`, `.git/info/exclude` or `core.excludesFile`, are in neither copy and change neither result: a `.cs` file, a
   `.targets` file, a `.csproj.user` file and one in `obj/`. With the code of [Why](#why), the current run has the approved rule and not the defective
   one.
8. Code that is new, edited or deleted under an allowed path is in both copies as it is on disk, committed or not. A new test is only in the
   current one.
9. A first run that is blocked, or out of time, still gives the reasons of the approved run. Code that does not compile with the approved tests
   exits with 1 and `approved-checks:build-failed`. An approved suite out of time gives `approved-checks:tool-timeout` and exits with 3.
10. These exit with 3 and leave no `evidence.json`: a failed restore, code that does not compile with its own tests, a restore or a build out of time, a missing report in either run, and a visible file that
    changes during either run. So does a file that is not the same for the hash and for the copies ([NuGet tool 24](../verify/nuget-tool.md)).
11. An edited test hidden with `--assume-unchanged` or `--skip-worktree`, a replaced approved commit, a clean filter, and attributes that leave a
    file out of an archive change nothing: the edit is reported. So do `core.worktree` with a clean copy, for a new file, and `GIT_DIR` and
    `GIT_INDEX_FILE` in the environment. With `status.showUntrackedFiles=no`, the evidence says that there are uncommitted changes. A file system
    monitor does not start.
12. Each case of [Places](#places) exits with 2 and creates no run folder. That includes an allowed path above, equal to and inside the folder of the
    suite, also in another case and through a link, and a `Directory.Build.targets` in the temporary folder itself.
13. These exit with 3: an unknown revision, one that is a tag or a tree, one that is not an ancestor of `HEAD`, also with a graft or a
    replacement that says that it is, and a shallow clone without it.
14. Without `--approval`, the evidence is equal to that of today. The output and `report.md` of `verify` say that the checks were not compared. Those
    of `evaluate`, `demo`, `check`, `guard` and `attempt` are as before.
15. `check` gives the same decision for evidence of version 3. For each file in `approved/`, missing or changed, it adds `evidence-tampered-or-corrupt`.
    So it does for a `specification` that did not only grow, and for a result that does not follow, also when the current criteria
    changed later. A later edit of the code gives
    `evidence-stale`.
16. Core refuses each kind of evidence in the [list](#evidence), and accepts a `new-test` in the approved suite when the current one is another. `replay` and the review commands refuse version 3, and version 2 works
    as before.
17. Both copies are gone after a success, a block and a failure. The repository keeps the same files, except the run folder.
18. A path with a line feed, one with the six characters `\u000a`, one with U+202E and one with an invalid byte are printed as `guard` does, and
    all four are different, in the output, the report and the evidence.
19. In the dashboard, a run with `approved-checks:criterion-failed:AC-01` and `evidence-stale` has the failure tone and that cause first. So do the other
    two of the [list](#dashboard). The detail shows
    the approved revision, a version 2 run says that it was not compared, and an imported one says neither. Approval is refused for both
    new reasons.
20. The rules that classify the differences and decide are in Core, without Git, files or processes. The dashboard cannot reach the new Git
    commands.
21. A clean clone whose files all have CRLF, where the commit has LF, exits with 0 without differences, and `check` accepts its evidence. The approved copy has LF. These exit with 1 and
    `checks-changed:<path>`: a file with one line that is not converted, one with a CR more, one whose approved version already had a CR, one with a NUL byte, and a
    converted test that also has an edit.

## Outside this slice

[Other test frameworks](../verify/test-frameworks.md), the [NuGet tool](../verify/nuget-tool.md), [weak tests](../verify/weak-tests.md), and
[`guard` and `attempt` for other repositories](portable-judge.md) have their own contracts. Using the approval in this repository's CI needs a
place where the agent cannot write it, and Santiago decides it.
