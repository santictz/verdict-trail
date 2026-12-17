# SpecProof

Passing tests do not prove that every requirement was implemented. SpecProof links acceptance
criteria to automated tests, runs the suite, and produces evidence with a deterministic verdict
for each criterion: `Passed`, `Failed` or `Unverified`.

A run is `ReadyForReview` only when every criterion passed on freshly generated evidence.
Anything else is `Blocked`, with explicit reasons. The final approval always belongs to a person.

> Status: second milestone (M2). Five criteria on a sample reservations API, checked locally and
> by a GitHub Actions workflow.

## Requirements

- .NET SDK 10.0.404 or a later 10.0.4xx patch (pinned in `global.json`)
- Git

## Build and test

```bash
dotnet restore
dotnet build --no-restore
dotnet test
```

## Demo

```bash
dotnet run --project src/SpecProof.Cli -- demo
```

It runs the sample suite twice and prints three verdicts:

| Scenario | AC-01 | AC-02 to AC-05 | Decision |
|---|---|---|---|
| The API rejects an adjacent booking by mistake | Failed | Passed | Blocked |
| The API is correct | Passed | Passed | Ready for review |
| Every test passes, but no test is linked to AC-01 | Unverified | Passed | Blocked |

The third one is the point of the project: a green suite that still leaves a requirement unproven.
The command exits with 0 only when the three verdicts match exactly.

## Commands

Paths are relative to the repository root.

Run the linked suite against the current code and produce new evidence:

```bash
dotnet run --project src/SpecProof.Cli -- verify --criteria specs/reservations/criteria.json --links specs/reservations/links.json
```

Check whether saved evidence still describes the files on disk:

```bash
dotnet run --project src/SpecProof.Cli -- check --evidence artifacts/runs/<run-id>/evidence.json
```

Evaluate a report produced elsewhere. Nothing ties it to the current code, so the result is always
`Blocked`. Without `--exit-code`, the missing exit code is reported as one more reason:

```bash
dotnet run --project src/SpecProof.Cli -- evaluate --criteria specs/reservations/criteria.json --links specs/reservations/links.json --trx fixtures/trx/correct.trx
```

| Exit code | Meaning |
|---|---|
| 0 | Ready for review |
| 1 | Blocked |
| 2 | Invalid input |
| 3 | Tool error: the suite could not start, timed out or left no report, or the code changed during the run |

`demo` exits with 0 when the three verdicts match and with 1 when any does not.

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

A listed case that did not run leaves the criterion `Unverified`. So does a case that ran but is
not listed, because nobody decided that it belongs to the criterion.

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
| `evidence-tampered-or-corrupt` | The report changed after the run, or the evidence does not follow from it |

## How a run is tied to the code

The evidence records the commit and a hash of the whole tree, so it also covers changes that are
not committed. The hash is a SHA-256 over one line per file, sorted by path in ordinal order:

```text
<path> NUL <SHA-256 of the content, lowercase hex> LF
```

It includes tracked files and untracked files that are not ignored. It leaves out the root
`artifacts/` folder and every `bin/` and `obj/` folder, even if Git tracks them. A symbolic link
counts as its target path. Submodules are not supported.

The commit is informative: committing the same content does not make the evidence stale.

## Limits of the evidence

SpecProof proves that the linked tests ran and passed. It does not prove that a test is a good
check of its criterion: that judgment stays with the reviewer. Evidence files are not signed, so
`check` detects stale, damaged or inconsistent evidence, not a careful forgery. Ignored files, the
operating system and installed tools can affect a run and are not part of the tree hash.
