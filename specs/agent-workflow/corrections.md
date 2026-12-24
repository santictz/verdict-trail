# Corrections · Technical contract

**Status.** Proposed, 2026-12-24. Nothing implements it yet. Third check of the [M4 verification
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
| Claude Code is interrupted while the hook runs | The hook receives a termination signal and its child process ends too. If Claude Code is killed, both keep running |
| A message for the person, in print mode | It is only in the transcript, not in the output |

The documentation also says that hooks run [outside the sandbox](https://code.claude.com/docs/en/sandboxing), with the
person's access. So a hook must not run Git in the agent's repository, whose configuration can name programs.

## The limit

An approval gives one first attempt and two corrections. `attempt` counts the records in `--attempts` that have the same
`approvalSha256` and the outcome `blocked`.

| Blocked records before this attempt | What `attempt` does |
| --- | --- |
| 0 or 1 | If this one is blocked too, it exits with 1. The agent may correct it |
| 2 | If this one is blocked too, its record says `blocked` as usual, but it exits with 4. A person continues |
| 3 or more | It creates nothing, says that no corrections are left and exits with 4 |

- **Only `blocked` counts.** The other outcomes give the agent nothing to correct. An attempt of the same commit counts
  again.
- **The count comes after steps 1 and 2** of an attempt and before anything is created.
- **A record that cannot be read stops with 3**, because the count would be a guess. A folder without `attempt.json` was
  interrupted before its record and does not count. Only folders whose name has the form of an attempt id are read.
- **The output says how many corrections are left** after a blocked attempt.
- **The limit is not an option.** A person who wants to continue approves again, with another approval file, or chooses
  another attempts folder.
- **The review shares it.** A correction that a reviewer asks for is another attempt with the same approval.

The rule is in Core, over the records. The record does not change, and `schemaVersion` stays at 1. In the
[exit codes](attempts.md#command) of `attempt`, 4 now also means blocked with no corrections left.

## The command

```bash
dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll stop-hook --criteria <path> --links <path> --approval <any path> --bundle <any path> --attempts <any folder>
```

It runs from the judge checkout, like `attempt`, with the same options except `--revision`. The agent hands in its work
in three steps: it commits, runs `git bundle create <file> HEAD` in its checkout, and finishes. The bundle can be in the
agent's checkout, in an ignored folder. In order, `stop-hook`:

1. Reads the input of the hook from the standard input. It only uses `hook_event_name`, which must be `Stop`. It ignores
   the rest, because other versions can add fields.
2. Looks for the bundle. Without one, nothing was handed in: the agent may be asking a question.
3. Reads the candidate from the bundle, with `git bundle list-heads` and the environment of `guard`. The bundle must be a
   regular file, not a link, and have exactly one head.
4. Looks in the records of the same approval for that candidate. If one says `blocked`, `ready-for-review` or
   `needs-person`, the agent handed in nothing new, and it is not verified again.
5. Runs an attempt, exactly as `attempt` does, limit included.

| Result | What the agent does | What the hook says |
| --- | --- | --- |
| Blocked, with corrections left | Continues | To the agent: the attempt, the candidate, the reasons, the path of the log, how many corrections are left and how to hand in the next one |
| Blocked, with none left | Stops | To the person: that the limit was reached, the reasons and the record |
| Ready, needs a person or stopped | Stops | To the person: the outcome and the record |
| No bundle, or nothing new | Stops | To the person: that nothing was verified, and the earlier outcome if there is one |
| Anything that is not valid or fails | Stops | To the person: the message that `attempt` would give |

- **It always exits with 0 and prints one JSON object**: `decision` and `reason` to continue, or only `systemMessage`. It
  never exits with 2, which would send the agent back to work on something that it cannot fix.
- **Only the first row makes the agent continue.** It uses one blocked record each time, so it happens at most twice for
  each approval. It does not depend on `stop_hook_active` nor on the limit of Claude Code.
- **Text from a log, a commit or the input is never in the message.** The reasons are the codes of the record.
- **It never opens the agent's repository**, nor runs Git in it.

## Setting it up

Nothing in this repository turns the hook on, and CI does not use it. A person writes a settings file outside both
checkouts and starts the implementation session with `claude --settings <file>`, so other sessions are not affected:

```json
{
  "disableAllHooks": false,
  "hooks": {
    "Stop": [
      {
        "hooks": [
          {
            "type": "command",
            "command": "cd <judge> && exec dotnet src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll stop-hook --criteria specs/reservations/criteria.json --links specs/reservations/links.json --approval <file> --bundle <file> --attempts <folder>",
            "timeout": 2400
          }
        ]
      }
    ]
  }
}
```

The 40 minutes cover the limits of all the steps of an attempt, which add up to 30, and the Git commands. The default of
Claude Code is 10. Without the hook, a person or an orchestrator runs `attempt` with the same files and the same limit.

## The record is read again

Until now nothing reads the records of other attempts. Core now also refuses the three cases that the review of `attempt`
left open: a criteria or links path that is absolute, leaves the repository or is under an allowed path, `tool-timeout`
as a reason of a blocked attempt, and a step result that does not exist, also when writing.

## Limits

- **The hook runs the agent's code without asking.** The build and the tests of the candidate run outside the sandbox of
  Claude Code, with the person's access, before anyone reads the diff. `attempt` already runs that code, but only when a
  person decides it. Use the hook only in a container or a virtual machine that can be thrown away, with nothing private
  inside.
- **The count is as safe as its folder.** An agent that can write to the attempts folder can delete records and get more
  corrections. The same goes for the judge, the approval and the settings file. Keep the four where the agent's tools
  cannot write. The recorded session must say how it did.
- **One attempt at a time.** Two at once can both see that a correction is left.
- **An interrupted attempt stays `incomplete` and does not count.** If Claude Code is killed, the attempt can go on by
  itself and complete its record. If it was blocked, it counts.
- **A hook that fails does nothing.** If the judge or .NET is missing, the agent stops without a record. Without a record,
  nothing was verified.
- **In print mode the person does not see the message.** The record is what counts.
- **It follows the hooks of Claude Code as they are today.** The limit, the attempts and the records do not depend on them.
- **Windows is not checked**, as before.

## Acceptance checks

Tests cite the number, such as `Corrections 3`. They use the repositories and the stand-in for the SDK of the tests of
`attempt`. The hook with the real Claude Code and a local server in place of the model is run by hand and reported in the
pull request.

1. Three different candidates that are blocked exit with 1, 1 and 4. The three records say `blocked`. A fourth one exits
   with 4, creates nothing and starts no process of the SDK other than its version.
2. Records that say `ready-for-review`, `needs-person`, `stopped` or `incomplete`, and those of another approval, do not
   use corrections. The same commit blocked twice uses two.
3. A malformed record in the attempts folder exits with 3 and creates nothing. A folder without a record, and one with
   another name, change nothing.
4. After each blocked attempt, the output says how many corrections are left: 2, 1 and 0.
5. A blocked candidate gives `decision: block`. The reason has the candidate, the codes, the path of the log and the
   corrections left. A new candidate that is correct then gives only `systemMessage`.
6. The third blocked candidate gives only `systemMessage`. So does every later call, and no attempt is created.
7. The same candidate again gives only `systemMessage`, and no attempt is created, after each of `blocked`,
   `ready-for-review` and `needs-person`. After `stopped` and `incomplete` there is a new attempt.
8. Without a bundle nothing is created. These also give only `systemMessage`: a bundle that is a link, a folder, a pipe,
   not a bundle, without heads or with two, one that lacks a file, an invalid option, a judge with changes, and an input
   that is empty, not JSON or of another event.
9. Every case of 5 to 8 exits with 0 and prints exactly one JSON object, also with quotes, line feeds and text that looks like
   JSON in the output of a build. That text never appears in it.
10. The agent's repository has a file system monitor and hooks in its configuration. None of them runs.
11. A hook that is terminated during the build leaves the record `incomplete`, and the next one is not affected.
12. `guard`, `verify` and `check` behave as before. `attempt` changes only in what this document says.
13. Core refuses the three kinds of record of [above](#the-record-is-read-again).
14. The rule of the limit is in Core, without files or processes. No name of the provider appears outside the code of
    `stop-hook`.

## Outside this slice

The independent reviewer, the recorded session with its playback, showing attempts in the dashboard, hooks for other
agents, and an orchestrator. Each one gets its own specification.
