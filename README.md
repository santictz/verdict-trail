# VerdictTrail

[![CI](https://github.com/santictz/verdict-trail/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/santictz/verdict-trail/actions/workflows/ci.yml)

**Trace each acceptance criterion to a test result and the code that produced it.**

A test suite can pass while a requirement has no test behind it. VerdictTrail makes that gap visible
before a code review.

It is a .NET CLI that links acceptance criteria to tests. It runs the suite, reads the
TRX report and gives each criterion a verdict: `Passed`, `Failed` or `Unverified`.
Reviewers get a Markdown report and a JSON evidence file. Run `check` to see whether
the evidence still matches the working tree before you review a change. A local Blazor dashboard
lets you inspect each run, compare two of them and record your own decision.

![The Blazor dashboard compares two runs. AC-01 goes from unverified, with no linked test, to failed, with 201 expected and 409 observed.](docs/design/run-navigation/implementation/compare.png)

**Built with** C#, .NET 10, Blazor, SQLite, Dapper, xUnit, bUnit and GitHub Actions.

[Run the demo](#run-the-demo) · [Local review](#local-review) · [Architecture decisions](docs/decisions.md) · [How it was built](#how-it-was-built) · [Roadmap](ROADMAP.md)

## One booking, three verdicts

![AC-01 fails with a boundary defect, passes after the fix, then becomes unverified when its test link is removed.](docs/verdict-trail-demo.gif)

[Run the demo](#run-the-demo) · [View the animation separately](docs/verdict-trail-demo.gif)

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

**Evidence limits.** The example covers five criteria in a reservations API. VerdictTrail can
check whether a linked test ran and passed. A reviewer still decides whether the assertions
capture the requirement and whether to approve the change.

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
the only file the dashboard writes. There is no login, so they do not record who decided.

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

## How it was built

This is a personal project by Santiago Cortez, built with AI agents. He sets the product scope, makes the
architecture decisions, accepts the visual design and does the final review and merge of each pull request.
Claude Code and Codex do most of the implementation within the rules in [AGENTS.md](AGENTS.md): the spec
changes before the behavior, and a failing test is committed before its fix.

The Blazor dashboard works but its milestone is still open. The [roadmap](ROADMAP.md) shows what is left.

## Build and test

Run the main CI checks from the repository root with Bash and the SDK in `global.json`:

```bash
bash scripts/check.sh
```

The script restores and builds the solution, runs the tests and verifies the linked criteria.
After a successful build, verification runs even if tests fail. Either failure blocks the demo
and returns a nonzero status. For a quick test-only run, use `dotnet test`.

CI also starts the dashboard and runs `bash scripts/check-dashboard.sh`. Locally, start it first
with `dotnet run --project src/verdict-trail-web`.

## Commands

Paths are relative to the repository root.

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

| Exit code | Meaning |
|---|---|
| 0 | Ready for review |
| 1 | Blocked |
| 2 | Invalid input |
| 3 | Tool error: the suite could not start, timed out or left no report, or the code changed during the run |

`demo` exits with 0 when the three verdicts match and with 1 when any does not.
For `check`, replace `<run-id>` with the directory name printed by `verify`.

Each run writes `evidence.json` and `report.md` to its own folder under `artifacts/runs/`.
`verify` and `evaluate` accept `--summary-file <path>` to append the report to another file, such
as `$GITHUB_STEP_SUMMARY`. It is the only option that accepts a path outside the repository.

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
| `evidence-stale` | The code, the criteria or the links changed after the run |
| `evidence-tampered-or-corrupt` | The report changed after the run, or the evidence does not follow from it. Also checked when the evidence is stale or imported |

## How a run is tied to the code

The evidence records the commit and a hash of the whole tree, so it also covers changes that are
not committed. The hash is a SHA-256 over one line per file, sorted by path in ordinal order:

```text
<path> NUL <SHA-256 of the content, lowercase hex> LF
```

It includes tracked files and untracked files that are not ignored. It leaves out the root
`artifacts/` folder and every `bin/` and `obj/` folder, even if Git tracks them. A symbolic link
counts as its target path. Submodules are not supported. Neither is a Git worktree or clone inside the
tree: Git treats it as a separate repository, so `check` stops and names the folder. Keep it outside the
repository or list it in `.gitignore`, which leaves it out of the hash like any ignored file.

The commit is informative: committing the same content does not make the evidence stale.

## Limits of the evidence

VerdictTrail proves that the linked tests ran and passed. It does not prove that a test is a good
check of its criterion: that judgment stays with the reviewer. Evidence files are not signed, so
`check` detects stale, damaged or inconsistent evidence, not a careful forgery. Ignored files, the
operating system and installed tools can affect a run and are not part of the tree hash.
