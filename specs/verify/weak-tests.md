# Weak tests · Technical contract

**Status.** Proposed. Fourth slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-017](../../docs/decisions.md#adr-017--measure-weak-tests-with-strykernet-and-do-not-block-with-them).

`verify` says if the linked tests pass, and `--approval` says if they are the approved ones. Neither says if they would notice a defect. This slice adds a
command that puts small faults in the code, runs the linked tests on each one, and says which faults no criterion notices. A person uses it
before approving the tests.

## Why

Tried on 2026-12-26 with Stryker.NET 5.2.0 and the SDK 10.0.404 on Linux. A **fault** is a small change in the code, such as `<` turned into `<=`.

| What was tried | Result |
| --- | --- |
| The sample of this repository, only with its linked tests | 64 faults in 20 to 30 seconds. In `HalfOpenIntervalOverlapRule`, no linked test notices `existing.Start <= requested.End`: no criterion has a booking that ends when another one starts. The unit tests notice it, but no criterion links them |
| The test of AC-01 changed to book five minutes later. It still passes | `requested.Start <= existing.End` is not noticed either. It is the defect of our demo |
| The test of AC-03 without its checks, except that there is an answer | No new fault is unnoticed, because the other tests notice them. AC-03 still notices 7, all of them faults that stop the program from starting, which the six test cases notice. Before the change it noticed 29 |
| The same code four times | The same result except for one fault: `deferred: true` in the transaction, which only the concurrent test can notice, and not always |
| Texts turned into empty ones | 12 of the 16 faults of the sample that nothing notices. They are messages and keys of errors |
| A test that already fails | Stryker warns, ends with 0 and calls every fault that only that test runs `Survived`. With `break-on-initial-test-failure` it ends with 1 |
| A suite that references two projects | It ends with 1. With `--project` it measures the chosen one |
| A `stryker-config.json` that excludes every file | It ends with 0 and measures nothing. Another file in `--config-file` replaces it |
| `// Stryker disable all` in the code | Those faults are not tried. The report says `Ignored via code comment.` |
| The seven suites of [test frameworks](test-frameworks.md#acceptance-checks) | All work, and the names in the report are the class and the method. NUnit on VSTest adds the arguments. A filter by exact name, or by the name followed by `(`, does not take a test with a longer name |

So a score for the suite is not useful here, and counting what a criterion notices is not enough: a test that checks nothing also notices a program that does not start.

## Command

```bash
dotnet verdict-trail weak-tests --criteria <path> --links <path> [--project <path>]
```

`--project` is the project with the code to measure. It is only needed when the suite references more than one.

| Exit code | Meaning |
| --- | --- |
| 0 | Measured, and no criterion is [weak](#what-it-says). There can be unnoticed faults |
| 1 | Measured, and at least one criterion is weak |
| 2 | An option, the criteria or the links are invalid, or `--project` is not a project that the suite references |
| 3 | It could not measure: a tool is missing or failed, a linked test does not pass, or a result cannot be trusted |

**It decides nothing about a change.** `verify`, `check`, `attempt`, their evidence, their reasons and the dashboard stay the same.

## Stryker.NET

The faults come from [Stryker.NET](https://stryker-mutator.io/docs/stryker-net/introduction/), which is not in our package. The repository installs it as a local tool:

```bash
dotnet tool install dotnet-stryker
```

1. **The version** is the one in the tool manifest of the repository, `dotnet-tools.json` in the root or in `.config`. It has to be 5.2.0 or later and
   lower than 6. Without it, or with another one, the command stops with 3 before running and says what to install.
2. **Our settings only.** The command writes its own settings file and gives it to Stryker, so a `stryker-config.json` of the repository is not read. It sets the
   platform of the suite, by the [rule of `verify`](test-frameworks.md#running-a-suite), the JSON report, the linked tests as the filter, `disable-bail`,
   `break-on-initial-test-failure` and `ignore-mutations` with `string`.
3. **Texts are not measured**, because almost all of those faults are messages. The report says so.

## Steps

1. Check the options, the criteria, the links and the version of Stryker, and the [first run](nuget-tool.md#files-and-the-first-run) rules.
2. Read the state of the code and make a copy of every file that Git shows, as the current copy of [`--approval`](../agent-workflow/approved-checks.md#the-two-copies),
   with the same rules for the temporary folder. Stryker builds and changes files, and it only does it there.
3. Restore, build and run the suite in the copy, as `verify --approval` does. If a criterion is not `PASSED`, stop with 3 and name it: first the tests have to pass.
4. Restore the tools and run Stryker in the folder of the suite. It has a limit of 30 minutes, and then it is stopped with its processes.
5. Read its report, check it and write ours.
6. Read the state of the code again. Any difference from step 2 stops with 3.

**A report that cannot be trusted** stops with 3 and is not shown as a result:

- Its `schemaVersion` is not 2, or a field that is used is missing or has another type.
- Its tests are not exactly the linked methods, by the [names](test-frameworks.md#names) without their arguments. An extra test could hide a fault, and a missing one could invent it.
- A fault has a status that is not one of the table below, or names a test that is not in the report.
- No fault ran in any linked test.

## What it says

Each fault has one place:

| Status of Stryker | Here |
| --- | --- |
| `Killed`, `Timeout` | **Noticed**, by the criteria whose tests are in `killedBy`. A `Timeout` without tests is noticed by a criterion that is not known |
| `Survived` | **Unnoticed**. It ran in a linked test and none of them failed |
| `NoCoverage` | **Not run** by any linked test |
| `Ignored` by a comment in the code | **Excluded by the code** |
| `CompileError`, and `Ignored` for any other reason | Not counted |

- **Unnoticed faults** are listed one by one: the file, the line, the change and the criteria whose tests run it. A person reads each one and decides if a test is missing. Some
  do not matter, such as a longer time limit, and some change nothing.
- **Not run** is only a number for each file. Code that no criterion runs is normal when the criteria describe a part of the program.
- **Excluded by the code** is listed one by one, because an agent can write that comment.

**A criterion is weak** in one of these two cases. Its tests are all its linked ones, and one is enough to notice a fault:

1. Its tests run faults and notice none.
2. Another criterion notices a fault that its tests run and do not notice, and every fault that it does notice is also noticed by all the other criteria.

The second one is the case of AC-03 in [Why](#why). It is a reason to read the test and not a proof: a criterion that only asks if the program answers is weak by this rule, and can be right.

**A criterion is not measured** when its tests run no fault, for example a test about the architecture. It is said, and it is not weak.

```text
  Weak tests  35 faults in samples/Reservations.Api

  AC-01  ok
  AC-02  ok
  AC-03  WEAK    its tests notice only what every criterion notices
  AC-04  ok
  AC-05  ok

  Unnoticed: 4
    samples/Reservations.Api/HalfOpenIntervalOverlapRule.cs:7
      existing.Start < requested.End  ->  existing.Start <= requested.End
      runs in AC-01, AC-02, AC-05
    ...
  Not run by any criterion: 0
  Report: artifacts/weak-tests/<id>/report.md
```

It is the third case of [Why](#why).

## Files

```text
artifacts/weak-tests/<id>/
  report.md  weak-tests.json  stryker-report.json  restore.log  build.log  test-output.log  stryker.log
```

- `<id>` is made as the one of a run. The folder is not in `artifacts/runs`, so `check` and the dashboard do not read it.
- `weak-tests.json` has a `schemaVersion` of 1, the versions of our tool and of Stryker, the time, the commit and the hash of the code as in the evidence, the hashes of
  the criteria, of the links and of Stryker's report, the project, and the place of each fault with its criteria.
- It is a record for a person, not evidence: no command reads it again. The command that stops before step 5 leaves only the logs.

## When to use it

1. The person and the agent agree on the criteria and the tests, with code that passes them.
2. The person runs `weak-tests`, reads what nobody notices and asks for the tests that are missing.
3. The person approves that commit, and [`--approval`](../agent-workflow/approved-checks.md) keeps those tests as they are.

It can be run again when the code grows. It is not a step for each change, because it takes from seconds to many minutes.

## Boundaries

The rules of [What it says](#what-it-says), and the reader of the report, are in Core, without files or processes. Core does not know how Stryker runs. Only the CLI starts it.

## Limits

- **It is not repeatable to the last fault.** A test that depends on time or on several threads can notice a fault in one run and not in the next one. This is why it does not take part in the decision.
- **No unnoticed fault is not a proof.** Stryker only tries the changes that it knows. A requirement that nobody wrote, and code that is missing, have no fault.
- **Only C#.** A query in a `.sql` file or inside a text is not measured.
- **One project for each run.** With `--project` a person chooses it.
- **It trusts what it runs**, as `verify` does. The tests, the build and the tool manifest are of the repository, and any of them can forge the result. The person runs it
  before approving, and reads them.
- **The runner of Stryker for Microsoft.Testing.Platform is in preview**, by its own warning.
- **Stryker needs the network** the first time, to be installed and restored.
- **Windows and a Mac were not tried.**

## Acceptance checks

Tests cite the number, such as `Weak tests 3`. Checks 1 to 4 and 12 use the real Stryker and need the network. The others use reports saved from it, without personal data, or a script that stands in for the SDK.

1. The sample of this repository gives 0, no weak criterion, and the fault `existing.Start <= requested.End` as unnoticed, with its line and AC-01, AC-02 and AC-05.
2. With the test of AC-01 of [Why](#why), `requested.Start <= existing.End` is unnoticed too.
3. With the test of AC-03 of [Why](#why), it gives 1 and only AC-03 is weak.
4. A `stryker-config.json` that excludes every file changes nothing. A fault under `// Stryker disable all` is listed as excluded by the code.
5. A criterion with several tests notices what any of them notices. Two criteria that notice the same faults are not weak. One alone is weak only if it notices none. A criterion without faults is not measured.
6. Each status goes to its place in the table. A `Timeout` without tests is not unnoticed and makes no criterion weak.
7. Each of these reports stops with 3 and shows no result: another `schemaVersion`, a missing field, an unknown status, an unknown test, a linked test that is missing, one that is not linked, and no fault that ran.
8. A linked test that fails or is skipped stops with 3 before Stryker runs, and names its criterion.
9. Without a manifest, without Stryker in it, and with 5.1.0 and 6.0.0, it stops with 3 before running and says what to install. A suite with two projects and no `--project` stops with 3 and names both. A `--project` that the suite does not reference gives 2.
10. The repository does not change, except for `artifacts/weak-tests`. The copy is deleted, also after an error, and a Stryker out of time leaves no process behind. A change of the code during the run stops with 3.
11. `verify`, `check` and the dashboard give the same with and without that folder. The evidence of `verify` does not change.
12. In each of the seven suites, two tests with the same name in different classes, one nested class and a test with cases are given to their criteria. A test that is not linked and whose name only starts like a linked one does not run.
13. The rules and the reader are in Core, which references only the base library.

## Outside this slice

A limit of unnoticed faults that blocks, a list of accepted ones, the dashboard, an engine of our own, and `guard` and `attempt` for other repositories. The README, the landing and its
[page](../landing/page.md), which say that no command knows if a test was too weak, change with the code of this slice.
