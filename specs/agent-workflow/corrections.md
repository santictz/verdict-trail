# Corrections · Technical contract

**Status.** Accepted by Santiago, 2026-12-24. Implemented by `attempt` and `stop-hook`. Third check of the [M4 verification
plan](../../docs/m4-verification.md#acceptance-checks), under
[ADR-009](../../docs/decisions.md#adr-009--count-corrections-in-the-records-not-in-the-agent). It continues
[attempts](attempts.md) and uses its terms and those of the [frozen checks](frozen-checks.md).

An agent that says "done" has not verified anything. This slice adds two things:

- **A limit in `attempt`**: two corrections for each approval, whoever starts the attempts.
- **An optional command, `stop-hook`**, that lets Claude Code start an attempt when the agent finishes, and gives the
  agent the reasons if it can still correct them.

Stopping is always safe, because it approves nothing. Only a record that says `ready-for-review` goes on to the review.

## Why

Tried on 2026-12-24 with Claude Code 2.1.358 on Linux, in print mode, and a local server that stands in for the model:

| Case | Result |
| --- | --- |
| A Stop hook that always blocks | It ran nine times and then Claude Code ended the turn. The [documentation](https://code.claude.com/docs/en/hooks#stop) says that this count starts again each time the agent calls a tool, so it does not limit corrections |
| A hook that exits with 2 | The agent continues. `attempt` uses 2 for an invalid option, so it cannot be the hook itself |
| A hook that exits with 3, does not exist or runs out of time | The agent stops, as if there were no hook |
| `disableAllHooks` in the project's `.claude/settings.local.json` | The hook does not run. The agent can write that file |
| The same, with `"disableAllHooks": false` in a file given with `--settings` | The hook runs |
| A hook and variables in that same project file | The project's hook runs too, and `PATH` and `DOTNET_STARTUP_HOOKS` reach the person's hook. The same happens when the file is written during the session |
| The same, with `--setting-sources user` | Neither happens. The project's `CLAUDE.md` is not loaded either |
| Claude Code is interrupted while the hook runs | The hook receives a termination signal and its child process ends too. If Claude Code is killed, both keep running |
| A message for the person, in print mode | It is only in the transcript, not in the output |

The documentation also says that hooks run [outside the sandbox](https://code.claude.com/docs/en/sandboxing), with the
person's access. So a hook must not run Git in the agent's repository, whose configuration can name programs.

## The limit

An approval gives one first attempt and two corrections, also when a reviewer is the one who asks for them. So it gives
three attempts with a verdict. `attempt` counts the records in `--attempts` that have the same `approvalSha256` and the
outcome `blocked` or `ready-for-review`.

| Verdicts before this attempt | This attempt is blocked | This attempt is ready |
| --- | --- | --- |
| 0 or 1 | Exits with 1. The agent may correct it | Exits with 0 |
| 2 | Its record says `blocked` as usual, but it exits with 4. A person continues | Exits with 0. If the review fails, a person continues |
| 3 or more | It does not start: it creates nothing, says that no corrections are left and exits with 4 | The same |

- **The other outcomes do not count**, because they say nothing about the work. The same commit counts again.
- **The count comes after steps 1 and 2** of an attempt and before anything is created.
- **A record that cannot be read stops with 3**, because the count would be a guess. So does one whose id is not
  the name of its folder. A folder without `attempt.json` was interrupted before its record and does not count. Only
  folders whose name has the form of an attempt id are read.
- **The output says how many corrections are left** after each verdict.
- **The limit is not an option.** A person who wants to continue chooses another attempts folder, or approves something
  else. The same approval written again has the same hash, so it does not start a new count.

The rule is in Core, over the records. The record does not change, and `schemaVersion` stays at 1. In the
[exit codes](attempts.md#command) of `attempt`, 4 now also means that no corrections are left.

## The command

```bash
dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll stop-hook --criteria <path> --links <path> --approval <any path> --bundle <any path> --attempts <any folder>
```

It runs from the judge checkout, like `attempt`, with the same options except `--revision`. The agent hands in its work
in three steps: it commits, runs `git bundle create <file> HEAD` in its checkout, and finishes. The bundle can be in the
agent's checkout, in an ignored folder. In order, `stop-hook`:

1. Reads the input of the hook from the standard input. It only uses `hook_event_name`, which must be `Stop`. It ignores
   the rest, because other versions can add fields.
2. Does the checks of steps 1 and 2 of an attempt that do not need a candidate: the options, the files, the judge, the
   places and the verifier. So a broken setup is reported even when nothing was handed in.
3. Looks for the bundle. Without one, nothing was handed in: the agent may be asking a question.
4. Copies the bundle once to a new temporary folder and uses only that copy from here on, also for the attempt. It must be
   a regular file. A link is followed, because what it leads to is only read as a bundle. A copy that takes more than a
   minute stops, for example when someone puts a pipe in its place.
5. Reads the candidate from the copy with `git bundle list-heads`, which must give exactly one head. It runs in that
   temporary folder, outside any repository, with the environment of `guard`.
6. Reads the records of the same approval. If one cannot be read, it stops. If this candidate already has a record that says
   `blocked`, `ready-for-review` or `needs-person`, the agent handed in nothing new, and it is not verified again. With
   several, the one with the latest `startedAtUtc` is reported.
7. Runs an attempt, exactly as `attempt` does, limit included.

| Result | What the agent does | What the hook says |
| --- | --- | --- |
| Blocked, with corrections left | Continues | To the agent: the attempt, the candidate, the reasons, the path of the log, how many corrections are left and how to hand in the next one |
| Blocked, with none left | Stops | To the person: that the limit was reached, the reasons and the record |
| Not started, because none were left | Stops | To the person: that the limit was reached earlier, and the attempts folder |
| Ready, needs a person or stopped | Stops | To the person: the outcome and the record |
| No bundle | Stops | To the person: that nothing was handed in or verified |
| Nothing new | Stops | To the person: that nothing was verified now, and the earlier outcome and record from step 6 |
| Anything that is not valid or fails | Stops | To the person: a message of this tool, as `attempt` would give |

- **It always exits with 0 and prints one JSON object**: `decision`, with the value `block`, and `reason` to continue, or
  only `systemMessage`. It never exits with 2, which would send the agent back to work on something that it cannot fix.
- **Only the first row makes the agent continue.** It uses one verdict each time, so it happens at most twice for
  each approval. It does not depend on `stop_hook_active` nor on the limit of Claude Code.
- **Text from a log, a commit or the input is never in the message.** The reasons are the codes of the record. An
  error names the option or the step. Like those of `attempt`, it can repeat a value of the person's own files, such as the
  approval.
- **It never opens the agent's repository**, nor runs Git in it.

## Setting it up

Nothing in this repository turns the hook on, and CI does not use it. A person writes a settings file outside both
checkouts and starts the implementation session with it, so other sessions are not affected:

```bash
claude --setting-sources user --settings <file>
```

`--setting-sources user` leaves out the settings in the agent's checkout, which could add hooks and variables of their
own. It also leaves out the project's `CLAUDE.md`, so the task has to tell the agent to read it, and how to hand in its
work. The file is:

```json
{
  "disableAllHooks": false,
  "hooks": {
    "Stop": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "cd <judge> && dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll stop-hook --criteria specs/reservations/criteria.json --links specs/reservations/links.json --approval <file> --bundle <file> --attempts <folder> || exit 1",
            "timeout": 2400
          }
        ]
      }
    ]
  }
}
```

With `|| exit 1`, a command that cannot start lets the agent stop. Without it, a judge from before `stop-hook` existed
would exit with 2, which makes the agent continue.

The 40 minutes cover the limits of all the steps of an attempt, which add up to 30, and the Git commands. The default of
Claude Code is 10. Each approval uses a new path for the bundle. An old bundle in the same path would be verified under
the new approval and could use one of its corrections.

Without the hook, a person or an orchestrator runs `attempt` with the same files and the same limit.

## The record is read again

Until now nothing reads the records of other attempts. Core now also refuses the three cases that the review of `attempt`
left open: a criteria or links path that is absolute, leaves the repository, is a folder or is under an allowed path,
`tool-timeout` as a reason of a blocked attempt, and a step result that does not exist. All three also when writing.

## Limits

- **The hook runs the agent's code without asking.** The build and the tests of the candidate run outside the sandbox of
  Claude Code, with the person's access, before anyone reads the diff. `attempt` already runs that code, but only when a
  person decides it. Use the hook only in a container or a virtual machine that can be thrown away, with nothing private
  inside.
- **The count protects against mistakes, not against code written to deceive.** The judge, the approval, the settings and
  the attempts must be where the agent's tools cannot write. The first three can also be read only for the hook, but the
  attempts folder cannot: the candidate's code runs with the hook's access and could delete or write records there. The
  reviewer and the person read the diff, as in [attempts](attempts.md#limits). The recorded session must say how each
  folder was protected.
- **The person's own settings and environment still count**, as in `attempt`.
- **One attempt at a time.** Two at once can both see that a correction is left.
- **An interrupted attempt stays `incomplete` and does not count.** If Claude Code is killed, the attempt can go on by
  itself and complete its record. If it reaches a verdict, it counts. A copy of the bundle can stay in the temporary
  folder.
- **A hook that fails does nothing.** If the judge or .NET is missing, the agent stops without a record. Without a record,
  nothing was verified.
- **In print mode the person does not see the message.** The record is what counts.
- **It follows the hooks of Claude Code as they are today.** The limit, the attempts and the records do not depend on them.
- **The stop hook is not checked on Windows.**

## Acceptance checks

Tests cite the number, such as `Corrections 3`. They use the repositories and the stand-in for the SDK of the tests of
`attempt`. The hook with the real Claude Code and a local server in place of the model is run by hand and reported in the
pull request.

1. Three different candidates that are blocked exit with 1, 1 and 4. The three records say `blocked`. A fourth one exits
   with 4, creates nothing and starts no process of the SDK. After two blocked ones, a third that is ready exits with 0.
2. A ready attempt counts. After ready and blocked, a third that is blocked exits with 4. After any three verdicts, also
   when the last one is ready, a fourth does not start. The same commit blocked twice counts twice.
3. Records that say `needs-person`, `stopped` or `incomplete`, and those of another approval, do not count. The same
   approval copied to another file does count.
4. A malformed record in the attempts folder makes `attempt` exit with 3 and create nothing, also when a valid record comes
   before or after it. `stop-hook` stops and says so. A folder without a record, and one with another name, change
   nothing.
5. After each verdict, the output says how many corrections are left: 2, 1 and 0.
6. A blocked candidate gives `decision: block`. The reason has the attempt, the candidate, the codes, the path of the log,
   the corrections left and the steps to hand in. The same happens with `stop_hook_active` true and with fields that this
   version does not know. A new candidate that is correct then gives only `systemMessage`.
7. The third blocked candidate gives only `systemMessage`. So does a fourth, different one, and no attempt is created.
8. The same candidate again gives only `systemMessage`, and no attempt is created, after each of `blocked`,
   `ready-for-review` and `needs-person`. With two of them, the message has the most recent. After `stopped`, after
   `incomplete` and under another approval there is a new attempt.
9. Without a bundle nothing is created, and a judge with changes is still reported. These create nothing and give only
   `systemMessage`: a bundle that is a folder, a pipe, not a bundle, without heads or with two, an invalid option, a
   verifier of another revision, a judge with changes, and an input that is empty, not JSON or of another event.
10. The same without `git`, and with a `dotnet` that is missing or fails at `--version`. Without `bash`, or with a bundle
    that lacks a file, there is a `stopped` record and only `systemMessage`.
11. The bundle is replaced by a pipe and by another bundle after the copy. The attempt uses the copy.
12. Every case of 6 to 11 exits with 0 and prints exactly one JSON object. Text with quotes, line feeds and something that
    looks like JSON never appears in it, when it comes from a build, a commit message, the name of a head, the hook's input
    or a malformed record.
13. The bundle is inside the agent's checkout, whose configuration has a file system monitor, hooks and an alias, and then
    one that Git cannot read. Nothing of it runs, and the outcome is the same.
14. A hook that is terminated during the build leaves the record `incomplete`, and the next one is not affected.
15. `guard`, `verify` and `check` behave as before. `attempt` changes only in what this document says.
16. Core refuses the three kinds of record of [above](#the-record-is-read-again), in `Parse` and in `ToJson`.
17. The rule of the limit is in Core, without files or processes. No name of the provider appears outside the code of
    `stop-hook`.

## Outside this slice

The independent [review](reviews.md) and the [recorded session](recorded-session.md) have their own contracts. Showing attempts
in the dashboard, hooks for other agents and an orchestrator are ideas for [after M5](../../ROADMAP.md#after-m5).
