---
name: request-review
description: Ask the authorized independent reviewers for one round of review of an exact commit range of VerdictTrail and publish the whole answer. Use when a pull request needs a review, or another round after its findings were fixed.
argument-hint: "[pull request number]"
---

# Request a review

Pull request: $ARGUMENTS. The rules are in [REVIEW.md](../../../REVIEW.md#verdict). This is the order that avoids mistakes.

1. **Check authorization** against [ownership](../../../AGENTS.md#ownership). Get Santiago's approval before delegation,
   external transmission or paid service use. Reserve both eligible reviewers for critical changes. Stop if a required
   reviewer or permission is missing. Use separate clean sessions with the same head and original inputs.
2. **Check that a round is due.**
   - Only documentation after a `PASS` needs none. Say so in the pull request and stop.
   - After two rounds, stop. Write `Not reviewed: X..Y` and the open findings in the pull request, and ask Santiago with the
     recommendation that [REVIEW.md](../../../REVIEW.md#verdict) says.
3. **Fix the range.** `HEAD` is the full SHA of the last commit on GitHub. If the change is not there yet, push it only if Santiago
   allowed that branch or pull request. If not, ask him and stop. The first round starts at the merge base with
   `main`, and the next one at the SHA of the last verdict, or at the merge base again when REVIEW.md says so.
4. **Prepare a new clone** at `HEAD`, not the working checkout. In its root, write from Git, without selecting or summarizing:
   `change.diff` (`git diff X Y`), `history.txt` (`git log --format='%h %ad %s' --stat X..Y`, without emails) and `files.txt`
   (`git ls-files`). For another round provide only that reviewer's own earlier findings.
5. **Ask.** The reviewer only reads. Give it no permission to write or run, and change none of its settings. The prompt has:
   - What the change is for, its contract, and what is out of scope. Do not suggest the result.
   - The two files to read first: `REVIEW.md` and `AGENTS.md`.
   - For each finding: file and line, criterion, consequence and severity. Also what was checked and what could not be.
   - The table of the places of an error, if the pull request has one, as information and not as the scope.
   - The two last lines, with the full SHA.

   Use the authorized client's read-only mode. If isolation or permissions cannot be verified, stop.
6. **Check the answer.** It is complete, ends in the form of REVIEW.md and names `HEAD`. If not, ask once more. Never complete it or
   write its verdict yourself.
7. **Check the round** against [REVIEW.md](../../../REVIEW.md#verdict). For critical changes give Santiago both
   complete answers for the same SHA. Do not publish a partial pass or overwrite a blocking answer with a pass.
   Stop on disagreement and report the open findings to Santiago. For a single review, publish the whole answer as a comment, only in a pull request that Santiago allowed to open. Before the text say who
   reviewed, which range and which round. Remove local paths and say that you did. If the text moved between computers, compare
   its SHA-256.
8. **Work on the findings**, with the [method](../../../AGENTS.md#method) of corrections. Reproduce each one before fixing it, and say
   which ones you do not accept and why. Update the Review section of the pull request.

Never write `RISK-ACCEPTED`: only Santiago does. Do not use the words "verdict", "veredicto" or "fail", or their plurals, in other
comments, because [`review-verdict`](../../../specs/agent-workflow/review-verdict.md) reads them as a broken one. A `PASS` is not an approval, and it does
not allow a merge.
