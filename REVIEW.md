# Reviewing VerdictTrail changes

Focus on behavior the automated checks could miss. For each finding, cite a
file and line, the affected criterion or contract, and a reproducible consequence.

- Would a weakened assertion, skipped case or changed mapping let a defect pass?
  Check the approved baseline and flag changes to the checks themselves.
- Could imported, incomplete or stale evidence appear ready for review? Trace
  the recorded decision separately from the current decision and human approval.
- Can a browser-supplied key escape the discovered evidence set, expose local
  paths or trigger execution? Include symbolic links and duplicate run IDs.
- Has this kind of error appeared before, in this pull request or in an earlier one? If so, does the change add a control
  that detects the whole kind, and was that control shown to fail with the original error?
- If the pull request has a table of the places of an error, is one missing? Search on your own. The table is not the scope.

Skip style feedback already covered by automated checks. Report any verification
gaps. The independent reviewer supplies findings only and does not edit or approve.

## Verdict

Check [ownership](AGENTS.md#ownership) before requesting reviews. For a single review, publish the whole
answer in one PR comment. For a critical change, follow this process instead.

1. Collect two independent reports for the same full SHA in separate sessions. Each reviewer returns
   findings and a verdict privately. Neither publishes an individual comment.
2. Santiago checks eligibility, completeness and that both reports match the current PR head. If either
   is missing, invalid or stale, keep the round pending and obtain the missing review before posting.
3. Santiago alone publishes one comment for the round. Identify both reviewers, the range and the round.
   Include both complete reports as quoted text, retaining their original verdicts. Record any redactions
   of local paths. After both reports, Santiago writes a single consolidated result. Two passes with no
   open blocker give `PASS`. A `FAIL` from either reviewer gives `FAIL`, including when they disagree.
   A correction on a new head requires current reviews.

The automated status reads the last owner verdict. It cannot verify the number, eligibility or independence
of reviewers. A green status alone cannot clear a critical change.

End the comment with these two unquoted lines and nothing after them, substituting the result and SHA:

```text
VERDICT: PASS
HEAD: <full SHA of the reviewed commit>
```

Use `FAIL` when at least one finding is a demonstrated defect that should stop the merge. `PASS` means that no such
defect was found in that commit. It is not an approval: Santiago decides the merge.

- A later commit makes the verdict out of date. The next round reviews only the difference from the last reviewed SHA. If the pull
  request reached files or contracts that no earlier round saw, it reviews all of it, from the merge base with `main`.
- After two rounds, stop. If code is still unreviewed, the pull request says `Not reviewed: X..Y` and lists the open
  findings. Santiago accepts that risk or asks for another round. Recommend another one only if a finding is high, or if it is medium
  and changes a result that a person or a program sees. For the rest, recommend to accept the risk.
- Five rounds are the maximum. After them, Santiago accepts the risk, or the pull request is closed or divided. Only he can make an
  exception.
- If only documentation changed after a `PASS`, the pull request says so. No new round is needed. Documentation is
  `README.md`, `ROADMAP.md` and the `.md` files in `docs/`.

The status [`review-verdict`](specs/agent-workflow/review-verdict.md) checks the recorded verdict against the last commit. To accept a
risk, Santiago writes a comment that ends in the same form, with `RISK-ACCEPTED`. No agent writes it for him.
