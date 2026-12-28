---
name: request-review
description: Ask Neon or Astra for one round of review of an exact commit range of VerdictTrail and publish the whole answer. Use when a pull request needs a review, or another round after its findings were fixed.
argument-hint: "[pull request number]"
---

# Request a review

Pull request: $ARGUMENTS. The rules are in [REVIEW.md](../../../REVIEW.md#verdict). This is the order that avoids mistakes.

1. **Choose the reviewer** by [ownership](../../../AGENTS.md#ownership): Astra for critical changes, Neon for the rest. If Santiago named
   one, use that one.
2. **Check that a round is due.**
   - Only documentation after a `PASS` needs none. Say so in the pull request and stop.
   - After two rounds, stop. Write `Not reviewed: X..Y` and the open findings in the pull request, and ask Santiago. Propose another
     round only when [REVIEW.md](../../../REVIEW.md#verdict) says so. After five there is no other.
   - Every new "all", "any", "always" or "only" in a specification or in the handoff has its list of cases and its tests. If not, write
     less.
3. **Fix the range.** `HEAD` is the full SHA of the last commit on GitHub. If the change is not there yet, push it only if Santiago
   allowed that branch or pull request. If not, ask him and stop. The first round starts at the merge base with
   `main`, and the next one at the SHA of the last verdict. If the pull request grew, the second one starts at the merge base again.
4. **Prepare a new clone** at `HEAD`, not the working checkout. In its root, write from Git, without selecting or summarizing:
   `change.diff` (`git diff X Y`), `history.txt` (`git log --format='%h %ad %s' --stat X..Y`, without emails) and `files.txt`
   (`git ls-files`). For a second round add `round1.md`, the first answer.
5. **Ask.** The reviewer only reads. Give it no permission to write or run, and change none of its settings. The prompt has:
   - What the change is for, its contract, and what is out of scope. Do not suggest the result.
   - The table of step 8, if there is one.
   - The two files to read first: `REVIEW.md` and `AGENTS.md`.
   - For each finding: file and line, criterion, consequence and severity. Also what was checked and what could not be.
   - The two last lines, with the full SHA.

   Neon runs on Santiago's Mac:
   `agy --model gemini-4-neon-high --effort high --mode plan --sandbox --print-timeout 30m -p "<prompt>" > answer.md`. In that mode a
   command ends the session with an empty answer, so start with: "You have no terminal in this session. Never call a command or
   shell tool. Use only your tools to read, list and search files."
6. **Check the answer.** It is complete, ends in the form of REVIEW.md and names `HEAD`. If not, ask once more. Never complete it or
   write its verdict yourself.
7. **Publish the whole answer** as a comment, only in a pull request that Santiago allowed to open. Before the text say who
   reviewed, which range and which round. Remove local paths and say that you did. If the text moved between computers, compare
   its SHA-256.
8. **Work on the findings.** Reproduce each one before fixing it, and say which ones you do not accept and why. If the same error can be
   in other places, first write a table with all of them, from a search of the code and not from memory: the place, what its contract
   asks for and the test that covers it. Then fix. Update the Review section of the pull request.

Never write `RISK-ACCEPTED`: only Santiago does. Do not use the words "verdict", "veredicto" or "fail", or their plurals, in other
comments, because [`review-verdict`](../../../specs/agent-workflow/review-verdict.md) reads them as a broken one. A `PASS` is not an approval, and it does
not allow a merge.
