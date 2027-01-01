# VerdictTrail

![VerdictTrail: know what your coding agent really finished. Five blue tracks climb, AC-01 to AC-05, one for each requirement. The nearest one, AC-01, stops at a black block.](docs/design/verdict-trail-readme.jpg)

[![CI](https://github.com/santictz/verdict-trail/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/santictz/verdict-trail/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/verdict-trail)](https://www.nuget.org/packages/verdict-trail)
[![License: Apache 2.0](https://img.shields.io/badge/license-Apache%202.0-blue)](LICENSE)

**Your coding agent says it is done. Check that against the requirements you agreed on.**

An agent can finish with a green suite and still leave a requirement untested. It can also skip a
test, or keep editing after the last run. VerdictTrail makes those gaps visible before you review
the change.

It is a .NET CLI that links acceptance criteria to tests. It runs the suite itself and gives each
criterion a verdict: `Passed`, `Failed` or `Unverified`. The agent gets an exit code and reason
codes to act on. You get a Markdown report, a JSON evidence file and a local Blazor dashboard where
you inspect runs, compare them and record your own decision.

**No AI decides the verdict.** The rules are deterministic and the tool needs no AI account. Any agent
that can run a shell command can use it, and the final approval is always yours.

![The dashboard compares two runs of the demo. AC-01 goes from failed, with 201 expected and 409 observed, to passed, with 201 in both. The run goes from blocked to ready for review.](docs/verdict-trail-compare.png)

**Built with** C#, .NET 10, Blazor, SQLite, Dapper, xUnit, bUnit and GitHub Actions.

**Status:** a preview, published on [nuget.org](https://www.nuget.org/packages/verdict-trail). Its options can still change. The [roadmap](ROADMAP.md#after-m5) has the ideas for later.

[Install it](#install-it) · [User guide](docs/user-guide.md) · [Use it with an agent](#use-it-with-a-coding-agent) · [Run the demo](#run-the-demo) · [Local review](#local-review) · [How it was built](#how-it-was-built-with-agents) · [Architecture decisions](docs/decisions.md) · [Roadmap](ROADMAP.md)

## What it catches

| The agent... | What VerdictTrail reports | Decision |
| --- | --- | --- |
| Breaks a requirement | `criterion-failed:AC-01`, with 201 expected and 409 observed | Blocked |
| Skips the test, or leaves the requirement without one | `criterion-unverified:AC-01` | Blocked |
| Edits the code after the last run | `evidence-stale`, when you run `check` | Blocked |
| Hands over a test report from somewhere else | `evidence-not-bound-to-code` | Blocked |
| Rewrites the tests to accept the defect | `approved-checks:criterion-failed:AC-01`, when you run `verify` [with an approval](#compare-with-the-checks-that-you-approved) | Blocked |
| The same, without an approval | **Nothing, if every test that covers it changes** | Can be ready for review |

The last row is why a person still reviews the diff, the tests and the links.
[`guard`](#keep-the-agreed-checks-out-of-the-agents-reach) finds changes to the agreed checks, and [`attempt`](#verify-exactly-what-the-agent-handed-over)
verifies that same commit. A [recorded session](#replay-a-recorded-session) shows the whole workflow.

## Install it

You need Git and the .NET 10 SDK or a later one. In the root of your repository:

```bash
dotnet new tool-manifest
dotnet tool install verdict-trail --prerelease
```

Skip the first line if you already have a `dotnet-tools.json`. The [user guide](docs/user-guide.md#install-it) continues from here: the lines for
`.gitignore`, how to link your criteria to your tests, and the first run.

The commands in the rest of this page run in a clone of this repository, with its sample, except where they say so.

## Use it with a coding agent

There is no plugin to install. The agent runs the same commands as you and CI:

```mermaid
flowchart LR
    A[You agree on criteria and links] --> B[Agent changes the code]
    B --> C[verify]
    C -->|Blocked, with reasons| B
    C -->|Ready for review| D[check, then your review]
    D --> E[You approve or reject]
```

To try it in this repository, add instructions like these to your agent's prompt, or to the `AGENTS.md` or
`CLAUDE.md` of your copy:

```markdown
Before you say that a change is done, run:

dotnet run --project src/verdict-trail-cli -- verify --criteria specs/reservations/criteria.json --links specs/reservations/links.json

- Exit code 0: report the path of evidence.json. The change is ready for a person to review, not approved.
- Exit code 1: read the reasons, fix the code and run it again. Stop after two attempts and report what is left.
- Exit code 2 or 3: report the error. Do not work around it.
- Do not edit the criteria, the links or the linked tests to get a pass. If one looks wrong, stop and ask.
- If you edit anything after the last run, run it again.
```

These are instructions, and nothing enforces them. When the agent finishes, run [`check`](#commands) on its
evidence yourself and look for changes to the criteria, links and tests in the diff.

When a run is blocked, the agent sees which criterion failed and why:

```text
  AC-01  FAILED      Adjacent booking is accepted
         Reservations.Api.Tests.ReservationAcceptanceTests.AdjacentBookingIsAccepted: failed
         expected 201, observed 409
  ...
  Decision:  BLOCKED
    - criterion-failed:AC-01
    - test-process-exit-code:2
```

`evidence.json` holds the same verdicts and [reason codes](#reasons) in a versioned format, together with
the commit and a [hash of the working tree](#how-a-run-is-tied-to-the-code).

The criteria and links in this repository cover only its sample API. `verify`, `check`, `evaluate`, `weak-tests` and the dashboard work in any Git
repository with a commit, and your suite can use another framework. For `guard` and `attempt` in another repository,
use a [version 2 approval](specs/agent-workflow/portable-judge.md). The Stop hook, review commands and replay still use version 1.

### Test frameworks

`verify` finds out how to run your suite. There is nothing to configure, and a link is `Namespace.Class.Method` in all of them.

| Framework | On Microsoft.Testing.Platform | On VSTest |
| --- | --- | --- |
| xUnit | v3 | v2, and v3 with the package `xunit.v3.mtp-off` |
| NUnit | With the package `Microsoft.Testing.Extensions.TrxReport` | Yes, with [a limit](specs/verify/test-frameworks.md#limits) on cases with a chosen name |
| MSTest | Yes | Yes |
| TUnit | Yes | Not available |

- **`global.json` chooses the platform**, as in any `dotnet test`: VSTest, unless `test.runner` is `Microsoft.Testing.Platform`.
- **The suite is one project with one target framework.** With more, one report would replace the other, so `verify` stops.
- **Each case has the text that its framework prints**, such as `N.First.Cases("a b",1)` in NUnit. Copy it from the output of a run.
- **It needs the .NET 10 SDK or a later one.** This repository pins its own version in `global.json`.
- **Git has to ignore what a run writes.** Before it runs, `verify` asks for `/artifacts/` in `.gitignore`. Without `bin/` and `obj/`, the build counts as a
  change in the code and the run stops.

The [contract](specs/verify/test-frameworks.md) has the versions that were tried, the names and the limits.

### Find weak tests before approval

In a trusted repository with passing tests, install Stryker.NET as a local tool in the root. Run the command against the tests linked to your criteria.

```bash
dotnet tool install dotnet-stryker --version 5.2.0
dotnet run --project src/verdict-trail-cli -- weak-tests --criteria specs/reservations/criteria.json --links specs/reservations/links.json
```

For an installed VerdictTrail tool, use `dotnet verdict-trail weak-tests` with the same options. Add `--project <path>` when the suite references several projects.
The command builds a copy, introduces small faults and writes `artifacts/weak-tests/<id>/report.md`. Read the missed faults even on exit 0.
Exit 1 flags a criterion that notices nothing it runs (`WEAK`) or only faults that its peers also notice while missing one they catch (`REVIEW`).
Exit 2 means invalid input and 3 means no reliable measurement. These reports never affect `verify`.
Static state can distort results on Testing.Platform. See [the limits and examples](specs/verify/weak-tests.md#limits).

### Compare with the checks that you approved

An agent can get a pass by changing the test instead of the code. Give `verify` the revision that you approved, in the folder
where the work is:

```bash
dotnet run --project src/verdict-trail-cli -- verify --criteria specs/reservations/criteria.json --links specs/reservations/links.json --approval <file>
```

The [approval file](#keep-the-agreed-checks-out-of-the-agents-reach) is the one that `guard` uses. Keep it out of the repository, where the agent
cannot change it. `verify` then lists each file that is not code and is not as you approved it, and runs the suite twice: with the current
tests and with the approved ones, both on the new code. This is what it says when the code and its test change together to accept the defect:

```text
  AC-01  PASSED      Adjacent booking is accepted
  ...
  AC-01  FAILED      with the approved tests: expected 201, observed 409
  Decision:  BLOCKED
    - checks-changed:samples/Reservations.Api.Tests/ReservationAcceptanceTests.cs
    - approved-checks:criterion-failed:AC-01
```

A new test and a new criterion do not need another approval. Any other new file does. Both runs use clean copies without ignored files, so
they take longer. The [contract](specs/agent-workflow/approved-checks.md) has the rules and the limits.

### Keep the agreed checks out of the agent's reach

`guard` compares the agent's commit with a revision that you approved, and lists every change outside the folders that you
opened for it. Run it from a clean clone at the approved revision, separate from the agent.

**With the installed tool in another repository**, commit the criteria, links, test project, shared Bash checks and
ignore rules (`bin/`, `obj/`, `/artifacts/`) before asking the agent for a change. Write a
[version 2 approval](specs/agent-workflow/portable-judge.md#what-a-person-approves) outside both clones.
Use the application commit for `approvedRevision` and the commit in the trusted package's .nuspec repository
element for `toolRevision`. Give the agent neither the judge nor its attempts folder. Use a disposable environment
because a build can run arbitrary code. After the agent sends a full bundle, run from the judge:

```bash
dotnet verdict-trail guard --approval ../approval.json --bundle ../candidate.bundle --revision "$candidate"
dotnet verdict-trail attempt --approval ../approval.json --bundle ../candidate.bundle --revision "$candidate" \
  --criteria acceptance/criteria.json --links acceptance/links.json --attempts ../attempts
```

Set `candidate` to the full candidate SHA and create the empty attempts directory outside any repository first.
`attempt` includes the scope check. It builds the linked project and its dependencies. The approved script runs
in the candidate checkout after the linked tests pass. Include any other builds and checks in that script.
Keep the same attempts directory for corrections. Review the result manually.

**In VerdictTrail itself**, build the approved revision before the agent starts:

```bash
dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll guard --approval <file> --bundle <file> --revision <full SHA>
```

You write the approval file and keep it where the agent cannot change it:

```json
{
  "schemaVersion": 1,
  "approvedRevision": "<full SHA>",
  "allowedPaths": ["samples/Reservations.Api/"]
}
```

The agent hands over its work with `git bundle create <file> HEAD`, so its repository and its Git configuration are never
opened. Exit code 0 means that the changes stay in scope, not that the criteria pass. The
[contract](specs/agent-workflow/frozen-checks.md) has the rules and the limits.

### Verify exactly what the agent handed over

`attempt` does the work of `guard` and then verifies that same commit: it creates a new checkout, builds it, runs the
criteria with the verifier that you approved, and runs the shared checks. With this repository's version 1
approval it runs `scripts/check.sh`. Use it from the same clone:

```bash
dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll attempt --criteria specs/reservations/criteria.json --links specs/reservations/links.json --approval <file> --bundle <file> --revision <full SHA> --attempts <folder>
```

| Exit code | Meaning | Who continues |
|---|---|---|
| 0 | Ready for review | A reviewer, then you |
| 1 | It does not compile, or a criterion blocks it | The agent |
| 2 | An option, a file or a place is invalid | You |
| 3 | The attempt stopped, or the shared checks failed | You |
| 4 | It changes something outside the approved scope, or no corrections are left | You |

An approval gives one attempt and two corrections. Attempts that stop, or that need you, do not count.

Each attempt keeps its checkout and an `attempt.json` in the folder that you choose, outside any repository. Delete the old
ones when you no longer need them.

The API's code runs in the same process as the tests, so code written to deceive them can still forge a result. Read the
whole diff. The [contract](specs/agent-workflow/attempts.md) has the steps, the record and the limits.

### Verify when Claude Code stops

`stop-hook` lets a Claude Code Stop hook run that attempt each time the agent finishes. If the work is blocked, the agent
gets the reasons and corrects it, twice at most. It is off unless you configure it. It runs the agent's code with your
permissions before anyone reads it, so use it only in a container or a virtual machine that you can throw away. The
[contract](specs/agent-workflow/corrections.md#setting-it-up) has the settings and the limits.

### Hand a ready attempt to an independent reviewer

`review-packet` writes one file with everything that a reviewer needs: the rules, the criteria, the complete change and the
evidence. An ordinary diff can hide code that runs. In this file every special character is visible, and the text of the
agent is always quoted:

```bash
dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll review-packet --approval <file> --attempts <folder> --attempt <attempt id>
```

Give that file to a person or to a model without tools, save the answer as it is, and record it:

```bash
dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll review-record --approval <file> --attempts <folder> --attempt <attempt id> --reviewer <name> --answer <file>
```

It exits with 0 for a `PASS`, 1 for a `FAIL` that the agent may correct, and 4 when no corrections are left. Neither command
starts a reviewer, uses the network or approves anything, and the tool cannot check who reviewed. The
[contract](specs/agent-workflow/reviews.md) has the rules and the limits.

### Replay a recorded session

An agent fixed a real defect in the API of the example, another model reviewed the change, and three faults were caused on
purpose to show how each one is blocked. This command checks the files of that session again and shows it:

```bash
dotnet run --project src/verdict-trail-cli -- replay --recording recordings/adjacent-booking
```

It needs no agent, AI subscription, Git or network, and it runs nothing of what was recorded. Every line starts with `RECORDED`,
and a fault that was caused on purpose says so. In this session the agent was right the first time, so there is no
correction in it, and nothing prevented it from reading earlier versions without the defect. It shows how the workflow
judges a change, not how good an agent is. The [contract](specs/agent-workflow/recorded-session.md) has the rules and the
limits.

## One booking, three verdicts

![Three runs of the demo in the dashboard. With the boundary defect, AC-01 fails and the run is blocked. With the correct code, all five criteria pass and the run is ready for review. Without the link to its test, AC-01 is unverified and the run is blocked again.](docs/verdict-trail-demo.gif)

These are the three results of the [demo](#run-the-demo) in the dashboard. Each track is one criterion: blue from end to end when it
passed, stopped by a block when it failed, and only a dashed outline when it is unverified.

A reservation ends at 11:00. Can the next customer book the same equipment starting at 11:00?
[AC-01](specs/reservations/criteria.json) says yes.

| Scenario | Test suite | AC-01 | Decision |
| --- | --- | --- | --- |
| The API rejects the adjacent booking | Fails | Failed | Blocked |
| The API accepts the booking and the test is linked | Passes | Passed | Ready for review |
| Remove the link to AC-01 and reuse the same passing report | Passes | Unverified | Blocked |

The last two rows use **identical test results**. Only the [test mapping](specs/reservations/links.json)
changes. In the third scenario the reviewer sees exactly where the evidence is missing:

```text
  AC-01  UNVERIFIED  Adjacent booking is accepted
         no linked test
```

## Run the demo

You'll need Git and .NET SDK 10.0.404 or a later 10.0.4xx patch (see [global.json](global.json)).

```bash
git clone https://github.com/santictz/verdict-trail.git
cd verdict-trail
dotnet run --project src/verdict-trail-cli -- demo
```

Look for `3/3 scenarios match their contract.` The two blocked decisions are intentional.
The demo runs the sample suite twice, then evaluates the second report again using
[the incomplete mapping](fixtures/demo/links-missing-ac01.json). Compare `evidence.json`
and `evidence-missing-link.json` in the second run directory.

The example covers five criteria in a reservations API. See the [limits of the evidence](#limits-of-the-evidence)
before you rely on a verdict.

## Local review

After running the demo, start the dashboard from the checkout.

```bash
dotnet run --project src/verdict-trail-web
```

Open [the run list](http://127.0.0.1:5188/). Filter it by verdict, reason or text, choose **Open run**
and select **View criterion** for AC-01. Two evidence files can share a run ID and show
different decisions. Use the mapping path to tell them apart.

To see what changed between two runs, open one and choose **Compare**, then pick the other.
Criteria that changed show their linked tests and any expected and observed values, before and after.
The rest stay listed as unchanged. From the corrected demo run, pick the one marked
**Same report, another mapping**: AC-01 goes from `Passed` to `Unverified` with the same test results.

Under **Human decision** you can approve or reject the run, always with a reason. Only a run that is ready for
review can be approved, and the dashboard checks the evidence again before saving. If the code changes later,
the approval stays in the history and says why it no longer applies. Decisions go to `artifacts/decisions.db`,
the only file the dashboard writes in the repository. There is no login, so they do not record who decided.

To explore the example without .NET, open `landing/index.html` locally in a
browser. It uses illustrative data and never reads the working tree.

## How verification works

```mermaid
flowchart TD
    A[Criteria and test links] --> B[CLI runs the suite]
    B --> C[TRX report and exit code]
    C --> D[Core evaluates each criterion]
    A --> D
    D --> E[Review decision and reasons]
    E --> F[CLI writes JSON and Markdown]
```

- [CLI](src/verdict-trail-cli/Verifier.cs) records the working tree, runs the suite and checks
  whether the files changed during execution.
- [Core](src/verdict-trail-core/CriterionEvaluator.cs) matches results to criteria.
  The [decision policy](src/verdict-trail-core/DecisionPolicy.cs) collects all blocking reasons.
- [GitHub Actions](.github/workflows/ci.yml) runs verification even if the test step fails
  after a successful build. Open the run summary for the verdicts or download
  `verdict-trail-runs` for the underlying evidence.

[Architecture decision records](docs/decisions.md) explain the Core/CLI boundary, explicit
test mappings and evidence freshness.

## How it was built with agents

VerdictTrail is itself built with AI agents, by Santiago Cortez as a personal project. The rules are in
[AGENTS.md](AGENTS.md):

| Who | Does |
| --- | --- |
| Santiago | Sets the scope, decides the architecture, accepts the visual design and has the final say on each pull request |
| Planner and implementer | Agree on specifications with Santiago and deliver code, visual design, tests, CI and documentation |
| Independent plan critic | Challenges large architectural plans before implementation |
| Independent reviewers | Review each PR, with a second independent review for critical changes |

Until December 22, 2026, Codex was responsible for the visual design, component markup and visual checks.

- The spec changes before the behavior, and a failing test is committed before its fix.
- Each agent works on its own branch and records in a [handoff](docs/m3-handoff.md) what it ran, what it skipped
  and who goes next.
- The [review guide](REVIEW.md) asks first whether a weakened test or a changed link would let a defect pass. Each
  review ends with a verdict on one exact commit.

The Blazor dashboard milestone closed on December 23, 2026, the [agent workflow](ROADMAP.md#m4-agent-workflow) on December 25
and the [public release](ROADMAP.md#m5-public-release) on December 28.

## Build and test

For feedback while editing Core, restore once from the repository root, then run just its test project.
Repeat the second command after each edit. It builds the changed code before running the tests.

```bash
dotnet restore
dotnet test --project tests/verdict-trail-core-tests --no-restore
```

Restore again if dependencies change. This leaves out the CLI, Workspace integration, dashboard and
reservations suite. A passing Core run does not establish that the change is ready for review.

Run the main CI checks from the repository root with Bash and the SDK in `global.json`:

```bash
bash scripts/check.sh
```

The script restores and builds the solution, runs the tests and verifies the linked criteria.
After a successful build, verification runs even if tests fail. Either failure blocks the demo
and returns a nonzero status. Use `dotnet test` for the whole solution without the verification and demo steps.

The full suite also builds the CLI and the dashboard as one [.NET tool](specs/verify/nuget-tool.md), installs it from a folder in a new repository and uses it there,
so port 5188 has to be free.

CI also starts the dashboard and runs `bash scripts/check-dashboard.sh`. Locally, start it first
with `dotnet run --project src/verdict-trail-web`.

## Commands

Paths are relative to the repository root.

`--help` lists every command and `--version` prints the version that new evidence records. Both also work outside a repository.

Run the linked suite against the current code and produce new evidence:

```bash
dotnet run --project src/verdict-trail-cli -- verify --criteria specs/reservations/criteria.json --links specs/reservations/links.json
```

Check whether saved evidence still describes the files on disk:

```bash
dotnet run --project src/verdict-trail-cli -- check --evidence artifacts/runs/<run-id>/evidence.json
```

Evaluate a report produced elsewhere. Nothing ties it to the current code, so the result is always
`Blocked`. Without `--exit-code`, the missing exit code is reported as one more reason:

```bash
dotnet run --project src/verdict-trail-cli -- evaluate --criteria specs/reservations/criteria.json --links specs/reservations/links.json --trx fixtures/trx/correct.trx
```

The `dashboard` command is only in the package. In a clone, start the dashboard as in [Local review](#local-review).

| Exit code | Meaning |
|---|---|
| 0 | Ready for review |
| 1 | Blocked |
| 2 | Invalid input |
| 3 | Tool error: the suite could not start, timed out or left no report, the code changed during the run, or Git does not ignore what the run writes |

`demo` exits with 0 when the three verdicts match and with 1 when any does not.
`guard` exits with 1 when a change needs a person, and with 3 also when the bundle or the judge checkout cannot be trusted.
`attempt` has [its own table](#verify-exactly-what-the-agent-handed-over).
`stop-hook` always exits with 0 and prints a JSON object that says whether the agent continues ([contract](specs/agent-workflow/corrections.md)).
`review-packet` and `review-record` share a table in their [contract](specs/agent-workflow/reviews.md).
`replay --recording <folder>` exits with 0 when the files of a recording agree with each other, which decides nothing about them,
and with 3 when they do not.
For `check`, replace `<run-id>` with the directory name printed by `verify`.

Each run writes `evidence.json` and `report.md` to its own folder under `artifacts/runs/`.
`verify` and `evaluate` accept `--summary-file <path>` to append the report to another file, such
as `$GITHUB_STEP_SUMMARY`. Only this option accepts a path outside the repository, and these need one:
`--approval`, `--bundle`, `--attempts` and `--answer`.

## Linking criteria to tests

`specs/reservations/links.json` names the tests behind each criterion exactly as the TRX report
does. A theory lists every case it must run:

```json
{
  "criterionId": "AC-04",
  "tests": [
    {
      "name": "Reservations.Api.Tests.ReservationAcceptanceTests.InvalidIntervalIsRejected",
      "cases": [
        "Reservations.Api.Tests.ReservationAcceptanceTests.InvalidIntervalIsRejected [end equals start]",
        "Reservations.Api.Tests.ReservationAcceptanceTests.InvalidIntervalIsRejected [end before start]"
      ]
    }
  ]
}
```

A listed case that did not run leaves the criterion `Unverified`. A case that ran but is
absent from the mapping also blocks review with `criterion-ambiguous:<id>`.

## Reasons

| Code | Meaning |
|---|---|
| `criterion-failed:<id>` | A linked test failed |
| `criterion-unverified:<id>` | No linked test, or a linked test was skipped or did not run |
| `criterion-ambiguous:<id>` | A linked theory ran a case that is not listed |
| `no-tests-discovered` | The report has no tests |
| `test-process-exit-code:<n>` | The test process failed, whatever the report says |
| `test-exit-code-unknown` | Nobody provided the exit code of the test process |
| `tool-timeout` | The suite ran for more than five minutes |
| `evidence-not-bound-to-code` | The report was imported |
| `evidence-stale` | The code, the criteria or the links changed after the run, or an earlier version with [another hash](#how-a-run-is-tied-to-the-code) made it |
| `build-failed` | The candidate of an `attempt` does not compile |
| `shared-checks-failed` | The criteria of an `attempt` passed, but `scripts/check.sh` failed |
| `attempt-stopped:<step>` | An `attempt` could not complete that step |
| `checks-changed:<path>` | `guard`, `attempt` or `verify --approval` found a change outside the scope that a person approved |
| `approved-checks:<reason>` | The approved tests, run on the current code, gave that reason. `build-failed` means that the code does not compile with them |
| `evidence-tampered-or-corrupt` | The report changed after the run, or the evidence does not follow from it. Also checked when the evidence is stale or imported |

## How a run is tied to the code

The evidence records the commit and a hash of the whole tree, so it also covers changes that are
not committed. The hash is a SHA-256 over a first line with its version and one line per file, sorted by path in
ordinal order. A symbolic link has a mark and the hash of its target path, so it is never equal to a file:

```text
verdict-trail-tree NUL 2 LF
<path> NUL <SHA-256 of the content, lowercase hex> LF
<path of a link> NUL link <SHA-256 of the target path, lowercase hex> LF
```

Until 2026-12-28 the hash had neither the first line nor the mark, also in `0.3.0-preview.1`. `0.3.0-preview.2` was the first version with both.
Evidence without them is now stale: run `verify` again, and approve the new run. Its `toolVersion` does not say which hash it has.

It includes every file that Git does not ignore, tracked or not, wherever it is. What Git ignores is the only thing
left out, so ignore what a build and VerdictTrail write: `/artifacts/`, `bin/` and `obj/`. Submodules are
not supported. Neither is a name, or the target of a link, that is not valid UTF-8: the command stops and names it. Neither is a Git worktree or clone inside the tree: Git treats it as a separate repository, so `check` stops and names the folder. Keep it outside the
repository or list it in `.gitignore`, which leaves it out of the hash like any ignored file.

The commit is informative: committing the same content does not make the evidence stale.

## Limits of the evidence

VerdictTrail proves that the linked tests ran and passed. It does not prove that a test is a good
check of its criterion: that judgment stays with the reviewer. If an agent weakens every test that
covers a defect, a run without `--approval` can be ready for review with the defect in place. Evidence files are not signed, so
`check` detects stale, damaged or inconsistent evidence, not a careful forgery. Ignored files, the
operating system and installed tools can affect a run and are not part of the tree hash.

## License

Copyright 2026 Santiago Cortez. Licensed under the [Apache License 2.0](LICENSE).

The landing and the dashboard include the fonts Instrument Sans and Geist Mono, under the [SIL Open Font License 1.1](landing/verdict-trail-fonts-license.txt).
The pictures of the landing and the banner of this README are renders of [our own scene](docs/design/tracks/scene.py), made with Blender.
