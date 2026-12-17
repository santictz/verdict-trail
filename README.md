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
