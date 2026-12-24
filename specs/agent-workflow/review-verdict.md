# Review verdict · Technical contract

**Status.** Proposed, 2026-12-24. Santiago accepts it by merging the pull request that adds it. Decision:
[ADR-010](../../docs/decisions.md#adr-010--publish-the-review-verdict-as-a-commit-status).

[REVIEW.md](../../REVIEW.md#verdict) says that a verdict covers one commit. Nothing checked it, and pull requests were
merged with a last version that no one had reviewed. This control publishes the commit status `review-verdict` on the
last commit of each pull request. As a required check of `main`, only `success` lets the merge continue.

## What counts as a verdict

- **A comment of the pull request, written by the owner of the repository.** The repository is public, so anyone can
  comment. The agents publish the reviews with the owner's account.
- **The last two lines are the verdict**, as in REVIEW.md. `VEREDICTO` is also accepted, and so is the footer that Claude
  Code adds to its comments.
- **The last verdict decides.** Other comments do not count.
- **A comment with a line that starts as a verdict, in any other form, is unreadable**, and it is not skipped.
  Otherwise a badly written `FAIL` would leave an earlier `PASS` in force.

## Result

The first row that applies decides:

| Case | Status |
| --- | --- |
| Santiago accepted the risk for the last commit | `success` |
| There is no verdict | `pending` |
| The last verdict is unreadable, or is `FAIL` | `failure` |
| `PASS` on the last commit | `success` |
| `PASS` on a commit that is not in the pull request | `pending` |
| `PASS` on an earlier commit, and only documentation changed since | `success` |
| `PASS` on an earlier commit, and anything else changed since | `pending` |

**Documentation** is `README.md`, `ROADMAP.md` and the `.md` files in `docs/`. The other files change how the agents work
or what they must meet: `AGENTS.md`, `CLAUDE.md`, `REVIEW.md`, `DESIGN.md` and `specs/`. A rename counts with both of its
names. A list of 300 files, the most that GitHub returns, may be incomplete and counts as anything else.

## Accepting the risk

Santiago adds the label `review-risk-accepted`. It covers the commit that was the last one at that moment, which is kept as
a second commit status with the name of the label. It counts only if Santiago added it and the label is still there. After
another commit, or if the status does not change, remove the label and add it again.

## Where it runs

- The workflow uses `pull_request_target` and `issue_comment`, so GitHub takes it and the script from `main`. A pull
  request cannot change the check that judges it, and its code is never downloaded or run.
- It can read the repository and write commit statuses. It cannot comment, approve or merge.
- It publishes `pending` before it reads anything. If a request fails, an earlier `success` does not stay.

## Limits

- **It prevents an oversight, not a forgery.** An agent with the owner's account can write a `PASS` or add the label.
- It reads the verdict, not the review. It does not know who reviewed or how well.
- `main` can move after a `PASS`. The status is about the commit of the pull request, not about the result of the merge.
- If GitHub does not start the workflow, a new commit has no status and stays blocked, but a new `FAIL` on the same commit
  is not seen.

[Script](../../scripts/review-verdict.mjs) ·
[Tests](../../scripts/review-verdict.test.mjs) ·
[Workflow](../../.github/workflows/review-verdict.yml)
