# Checking VerdictTrail Core

This pilot links six rules to existing facts in the Core test project. It covers criterion evaluation and the decision to allow review. It leaves the reservations demo, workspace checks and required CI suite unchanged.

## Run from the repository root

Use a trusted CLI built separately from an approved revision. Set JUDGE to the absolute path of its verdict-trail.dll outside the candidate tree. Keep its dependencies with it. Record both Git revisions and use a clean, isolated checkout for the candidate. Building tests executes candidate code.

```bash
dotnet "${JUDGE:?Set JUDGE first}" verify --criteria specs/core/criteria.json --links specs/core/links.json
# Use the path printed by that run.
dotnet "$JUDGE" check --evidence "artifacts/runs/<run-id>/evidence.json"
```

Expect six passed criteria and ReadyForReview on a healthy run. Inspect the six named results in results.trx before reading report.md. Check the process exit status and compare the reasons against the [links](links.json). Running the CLI from the change itself is useful for development but cannot independently validate the verifier.

## Negative controls

Use separate disposable copies of the same revision, keeping the trusted CLI unchanged.

- Remove the VT-01 entry from the links array, leaving the criterion in place. Expect passing tests but a blocked decision with `criterion-unverified:VT-01`.
- In CriterionEvaluator.ToStatus change the failed outcome branch to return Passed. Expect the conflicting-results fact to fail and the decision to include `criterion-failed:VT-03`. Other tests can fail too.

Discard these copies after inspection. Never weaken a criterion to recover a passing result.

For each of the next five relevant changes, record the candidate SHA, setup time separately from maintenance minutes, changed test names or cases, unexpected blocks and what the reviewer learned. If renames repeatedly break links, evaluate test discovery before adding more criteria.
