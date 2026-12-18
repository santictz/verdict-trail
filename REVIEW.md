# Reviewing VerdictTrail changes

Focus on behavior the automated checks could miss. For each finding, cite a
file and line, the affected criterion or contract, and a reproducible consequence.

- Would a weakened assertion, skipped case or changed mapping let a defect pass?
  Check the approved baseline and flag changes to the checks themselves.
- Could imported, incomplete or stale evidence appear ready for review? Trace
  the recorded decision separately from the current decision and human approval.
- Can a browser-supplied key escape the discovered evidence set, expose local
  paths or trigger execution? Include symbolic links and duplicate run IDs.

Skip style feedback already covered by automated checks. Report any verification
gaps. The independent reviewer supplies findings only and does not edit or approve.
