# SpecProof

Passing tests do not prove that every requirement was implemented. SpecProof links acceptance
criteria to automated tests, runs the suite, and produces evidence with a deterministic verdict
for each criterion: `Passed`, `Failed` or `Unverified`.

A run is `ReadyForReview` only when every criterion passed on freshly generated evidence.
Anything else is `Blocked`, with explicit reasons. The final approval always belongs to a person.

> Status: first milestone (M1), a vertical slice with two criteria on a sample reservations API.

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

| Scenario | AC-01 | AC-02 | Decision |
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
| 3 | Tool error: the suite could not start, timed out or left no report |

Each run writes `evidence.json` to its own folder under `artifacts/runs/`, with the commit, a hash
of uncommitted changes, the hashes of its inputs and the reasons for the decision.

## Limits of the evidence

SpecProof proves that the linked tests ran and passed. It does not prove that a test is a good
check of its criterion: that judgment stays with the reviewer. Evidence files are not signed, so
they protect against stale results, not against deliberate tampering.
