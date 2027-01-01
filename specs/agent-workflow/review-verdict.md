# Review verdict · Technical contract

**Status.** Accepted by Santiago, 2026-12-24. Decision:
[ADR-010](../../docs/decisions.md#adr-010--publish-the-review-verdict-as-a-commit-status).

[REVIEW.md](../../REVIEW.md#verdict) says that a verdict covers one commit. Nothing checked it, and pull requests were
merged with a last version that no one had reviewed. This control publishes the commit status `review-verdict` on the
last commit of each pull request. As a required check of `main`, only `success` lets the merge continue.

## What counts as a verdict

- **A comment of the pull request, written by the owner of the repository.** The repository is public, so anyone can
  comment. For critical changes Santiago publishes both reports in one comment with a consolidated result
  under [the review procedure](../../REVIEW.md#verdict). The check reads the final lines without counting reports.
- **Its last two lines are the verdict**, as in REVIEW.md. `VEREDICTO` is also accepted, and so is the footer that Claude
  Code adds to its comments. Earlier lines can quote other verdicts.
- **The last verdict decides.** Comments that do not mention a verdict do not count.
- **A comment that mentions one and does not end in that form is unreadable**, and it is not skipped. Otherwise a badly
  written `FAIL` would leave an earlier `PASS` in force. The words are `verdict`, `veredicto` and `fail`, in any case, so
  an ordinary comment can also block. Edit it to continue.

## Result

The first row that applies when the workflow runs decides:

| Case | Status |
| --- | --- |
| More than one open pull request ends in this commit | `failure` |
| The commit already has 100 statuses or more | `failure` |
| The pull request has 100 comments or more, or 100 pull requests are open | `failure` |
| There is no verdict | `pending` |
| The last verdict is unreadable, or is `FAIL` | `failure` |
| `PASS` or `RISK-ACCEPTED` on the last commit | `success` |
| `RISK-ACCEPTED` on another commit | `pending` |
| `PASS` on a commit that is not in the pull request | `pending` |
| `PASS` on an earlier commit, and only documentation changed since | `success` |
| `PASS` on an earlier commit, and anything else changed since | `pending` |

**Documentation** is `README.md`, `ROADMAP.md` and the `.md` files in `docs/`. The other files change how the agents work
or what they must meet: `AGENTS.md`, `CLAUDE.md`, `REVIEW.md`, `DESIGN.md` and `specs/`. A rename counts with both of its
names. A list of 300 files, the most that GitHub returns, may be incomplete and counts as anything else.

**The first three rows** exist because GitHub keeps the statuses of a commit, not of a pull request, accepts 1,000 of each
name, and gives the lists in pages of 100. A list that changes between two pages can hide the last verdict, and a margin of
900 statuses leaves room to withdraw a `success`. After the other pull request closes or moves to another commit, a new
comment in this one checks it again.

**These limits count only during a run.** The comment of someone else does not start one, and a new pull request checks
only its own commit. So a `success` stays when one of them reaches the limit, and the next run blocks it. In a pull
request with 100 comments or more not even `RISK-ACCEPTED` counts. To continue, delete comments and publish the verdict
again, or close the pull request and open another one.

## Accepting the risk

Santiago writes a comment that ends with these two lines. No agent writes it for him:

```text
VERDICT: RISK-ACCEPTED
HEAD: <full SHA of the last commit>
```

It covers only that commit, not even a later change to the documentation. A later verdict replaces it, and deleting the
comment withdraws it.

## Where it runs

- The workflow uses `pull_request_target` and `issue_comment`, so GitHub takes it and the script from `main`. A pull
  request cannot change the check that judges it, and its code is never downloaded or run.
- It can read the repository and write commit statuses. It cannot comment, approve or merge.
- **It publishes `pending` first**, before the checkout, and tries five times in about two minutes. If a later step fails,
  the commit stays blocked.
- **After a `success` it reads everything again**, and withdraws it, also with five tries, if something changed or cannot
  be read. It does the same if publishing it fails, because GitHub may have saved it.
- **The comments of other people do not replace a run that waits**, because they have their own group.

## Settings on GitHub

Two settings are not in the code. Only the owner can change them:

- **An Actions policy that allows the events.** GitHub [blocks `pull_request_target` by default][policy] in public
  repositories. The policy is in Settings, Actions, Policies. It has to be active, target only
  `.github/workflows/review-verdict.yml` and allow `pull_request_target` and `issue_comment`. For all the workflows it would
  also block the CI, which uses other events.
- **`review-verdict` as a required check of `main`**, with GitHub Actions as its source. Without it, the status informs
  but does not block.

Without the policy, the runs that a push or a new pull request starts end in `startup_failure` and publish nothing. A new
commit then has no status, so it stays blocked if the check is required. If the file of the workflow changes its name, the
policy has to change too.

The policy is safe only while the workflow does not download or run the code of the pull request.

[policy]: https://docs.github.com/en/actions/reference/security/securely-using-pull_request_target#default-policy-for-pull_request_target

## Limits

- **It prevents an oversight, not a forgery.** An agent with the owner's account can write a `PASS`.
- It reads the verdict, not the review. It does not know who reviewed or how well.
- `main` can move after a `PASS`. The status is about the commit of the pull request, not about the result of the merge.
- **A `success` stays until something replaces it.** After a `PASS`, a new `FAIL` on the same commit is not seen if GitHub
  does not start the workflow, if it refuses the five tries, or if the run is cancelled. In the last two cases the run does
  not end in green: run it again. Santiago accepted this limit on 2026-12-24. A commit that never had a status is not
  affected, because it stays blocked.
- **A commit keeps its statuses.** A force push that returns to an earlier commit also returns to its last status, until
  the run that it starts replaces it.
- **About 900 statuses written on one commit between the check and the `success`** would leave no room to withdraw it.
  Santiago accepted this limit on 2026-12-24.
- A pull request with more than 250 commits can stay blocked, because GitHub does not list the rest.

[Script](../../scripts/review-verdict.mjs) ·
[Tests of the rules](../../scripts/review-verdict.test.mjs) ·
[Tests of the workflow](../../scripts/review-verdict.flow.test.mjs) ·
[Workflow](../../.github/workflows/review-verdict.yml)
