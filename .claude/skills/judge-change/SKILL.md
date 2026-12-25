---
name: judge-change
description: Judge one change that an implementation agent handed in as a Git bundle, with guard, attempt, review-packet and review-record. Use from the judge checkout when there is a candidate and an approval file. Not for a change that this session wrote.
argument-hint: "[approval file] [bundle] [full SHA]"
---

# Judge a change

Arguments: $ARGUMENTS. This is a checklist over four commands. Their contracts have the rules:
[frozen checks](../../../specs/agent-workflow/frozen-checks.md), [attempts](../../../specs/agent-workflow/attempts.md),
[corrections](../../../specs/agent-workflow/corrections.md) and [reviews](../../../specs/agent-workflow/reviews.md).

**Before the first command**

- The approval file exists and a person wrote it. If there is none, stop and ask for it. Never write or change it.
- This is a clone at its `approvedRevision`, without changes, and it was built before the agent started.
- The approval, the bundle and the attempts folder are outside this clone. Every bundle has a new path.
- This session did not write the change, and the implementer is not a subagent of it. Do not start the implementer.
- The implementer cannot read hints of the solution in a place that both sessions share, such as the memory of a project. Write there
  only that the task exists.
- `attempt` runs the code of the candidate. Do it in a container or a virtual machine that you can throw away.

**Commands**, from the root of this clone, with `vt` for `dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll`:

1. `vt attempt --criteria specs/reservations/criteria.json --links specs/reservations/links.json --approval <file> --bundle <file> --revision <full SHA> --attempts <folder>`.
   It does the work of `guard` too, so do not run that one. These are the codes of `attempt`; the ones of `guard` mean other things.

   | Exit code | Next |
   | --- | --- |
   | 0 | Step 2 |
   | 1 | Give the implementer the reasons, as the command printed them. Wait for another bundle and repeat |
   | 2, 3 or 4 | Stop. Tell the person the reason and what is needed |
2. `vt review-packet --approval <file> --attempts <folder> --attempt <attempt id>`. Do not edit the packet.
3. Give the packet to a [reviewer](../../../specs/agent-workflow/reviews.md#the-reviewer): another session without this conversation, without tools,
   and another model if possible. Save its answer exactly as it came, outside this clone and outside the folder of the attempt.
   If the packet or the answer moves to another computer, compare its SHA-256. Note which tools the reviewer had, also if it did not
   use them: a mode that only reads still has tools.
4. `vt review-record --approval <file> --attempts <folder> --attempt <attempt id> --reviewer <name> --answer <file>`.
   With 0, go to the end. With 1, the implementer gets the findings and step 1 starts again. With 2, 3 or 4, stop and tell the person.

**The end** is a report for the person, never an approval or a merge: the attempts and their exit codes, the reasons, the
verdict of the reviewer, where the records are, which permissions the reviewer had, and what was not checked. Remind them to
read the whole diff, because code written to deceive the tests can still forge a result.

Do not repeat a command to get another result, do not repair a bundle, and do not change the criteria, the links or the tests.
