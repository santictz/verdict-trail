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

Skip style feedback already covered by automated checks. Report any verification
gaps. The independent reviewer supplies findings only and does not edit or approve.

## Verdict

Publish the whole review as a comment on the pull request. End it with these two lines and nothing after them:

```text
VERDICT: PASS
HEAD: <full SHA of the reviewed commit>
```

Use `FAIL` when at least one finding is a demonstrated defect that should stop the merge. `PASS` means that no such
defect was found in that commit. It is not an approval: Santiago decides the merge.

- A later commit makes the verdict out of date. The next round reviews only the difference from the last reviewed SHA. If the pull
  request reached files or contracts that the first round did not see, the second round reviews all of it against `main`.
- After two rounds, stop. If code is still unreviewed, the pull request says `Not reviewed: X..Y` and lists the open
  findings. Santiago accepts that risk or asks for another round.
- Claude Code proposes another round only for a high finding, or for a medium one that changes the result of a command. It corrects the
  others with their tests, and Santiago decides on the risk. Five rounds are the maximum for a pull request.
- If only documentation changed after a `PASS`, the pull request says so. No new round is needed. Documentation is
  `README.md`, `ROADMAP.md` and the `.md` files in `docs/`.

The status [`review-verdict`](specs/agent-workflow/review-verdict.md) checks these rules on the last commit. To accept a
risk, Santiago writes a comment that ends in the same form, with `RISK-ACCEPTED`. No agent writes it for him.
