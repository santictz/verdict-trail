# Recorded session · Technical contract

**Status.** Proposed, 2026-12-24. Not implemented. Fifth check of the
[M4 verification plan](../../docs/m4-verification.md#acceptance-checks), under
[ADR-012](../../docs/decisions.md#adr-012--record-the-files-and-check-them-again-at-playback). It uses the terms of the
[frozen checks](frozen-checks.md), [attempts](attempts.md), [corrections](corrections.md) and [reviews](reviews.md).

The first four checks work, but to see them someone needs an agent, a reviewer and a judge built for it. This slice has two
parts:

- **A recording.** One real session, in which an agent fixes a real defect, kept in this repository as the files that the
  tool wrote.
- **`replay`.** A command that checks those files again and shows the session. It needs no agent, account or network, and it
  runs nothing of what was recorded.

A recording shows what happened once. It says nothing about the code of the checkout where it is played.

## Why

Tried on 2026-12-24 on Linux, with the judge built from `dc7a9ee` plus the boundary defect in the API:

| Case | Result |
| --- | --- |
| `verify` with the defect | Exit code 1, `criterion-failed:AC-01`, expected 201 and observed 409 |
| `attempt` with the fix | Exit code 0 and `ready-for-review`, in 1 min 45 s |
| `verify` on the fix, with the link of AC-01 removed | The suite passes. Exit code 1 and only `criterion-unverified:AC-01` |
| `verify` on the fix, then one line added to `Program.cs`, then `check` | Exit code 0, then 1 with `evidence-stale` |
| `attempt` with a candidate that also changes an acceptance test | Exit code 4, `checks-changed:` and the path of the test. Nothing of it runs |
| `check` on the evidence of that attempt, in another checkout | `evidence-stale`. So `check` cannot show an old session |
| The test report of the attempt | It has the name of the user, a place for that of the computer, and the full path of the checkout. The logs have that path too |
| A file under a folder called `artifacts` | Git ignores it, wherever it is |

So the files of a session are enough to explain it, but nothing reads them later, some are ignored by Git, and they carry
the details of the computer where it ran.

## The session

It uses the defect that [frozen checks](frozen-checks.md#recorded-session) agreed: `HalfOpenIntervalOverlapRule` treats the
end of a slot as taken. It lives in one commit, on a branch that is never merged. The API on `main` stays correct.

1. **Approve.** Santiago approves that commit and writes the approval file. The judge is a new clone at it, built once.
2. **Before.** `verify` in the judge gives `criterion-failed:AC-01`.
3. **Implement.** The agent receives a written task and works in its own checkout. It hands in a bundle.
4. **Attempt.** `attempt` or `stop-hook` verifies it. If it is blocked, the agent corrects it, within the
   [limit](corrections.md#the-limit).
5. **Review.** `review-packet`, a reviewer that receives only the packet, and `review-record`. A `FAIL` goes back to 3,
   within the same limit.
6. **Demonstrations.** Three things that a person causes on purpose, after the review and in other clones:
   - `verify` on the reviewed commit without the link of AC-01. The suite passes and the run is blocked.
   - `verify` on the reviewed commit, an edit of the API, and `check`. The evidence is stale.
   - `attempt` with a commit that weakens an acceptance test. It needs a person. Its attempts folder is another one, so the
     session's own records do not change.
7. **Decide.** The recording ends with the work waiting for a person. Nothing is merged or approved in it.

Rules for whoever records:

- **Nothing in steps 3 to 5 is arranged.** The task does not tell the agent to fail, nor how to fix the defect. If it is
  right the first time, the recording has no correction, and says so.
- **The demonstrations are never shown as something that the agent tried.** They have their own label.
- **Every session that was started counts.** The recording says how many there were and why the others are not it. A session
  that ends blocked can be the recording.
- **No file is edited.** If one has something private, the session is recorded again. To avoid it, the session runs in a
  container or a virtual machine that can be thrown away, with a user and a path that say nothing about a person.
- **The agent cannot write** to the judge, the approval, the attempts or the settings of the hook, and the recording says what
  prevented it for each one. "Nothing prevented it" is a valid answer. A rule in the task does not count as a protection.
- **The reviewer** is another session, as [reviews](reviews.md#the-reviewer) asks.

Santiago chooses the place, the agent and the reviewer before the session. The recording names them.

## The files

```text
recordings/<name>/
  recording.json
  approval.json
  notes/                 the task, the last message of the agent in each turn, the changes of the demonstrations
  outputs/               what each command printed
  before/                specs/ and artifacts/runs/<run id>/
  attempts/<attempt id>/ attempt.json, its logs, the packet and the review, and checkout/ with specs/ and artifacts/runs/<run id>/
  demonstrations/        the same, one folder for each
```

Inside `before`, each attempt and each demonstration, a file keeps the path that the records give it, so those records stay as
they were written. The bundles, the source code and the rest of each checkout are left out, and so are the runs of the shared
checks. The packet has the complete change.

`recording.json` is strict and versioned, like the other files:

| Field | Content |
| --- | --- |
| `schemaVersion` | 1 |
| `title`, `recordedOn` | One line, and the date in UTC |
| `implementer`, `reviewer` | Which program, version and model, as a person states them |
| `sessionsStarted`, `otherSessions` | How many there were, and one line for each of the others |
| `protections` | `judge`, `approval`, `attempts` and `hookSettings`: what prevented the agent from writing there |
| `leftOut` | What is not in the recording, one line for each thing. At least the conversation of the agent, if it is not complete |
| `events` | In the order in which they happened, at least one |
| `files` | The path and SHA-256 of every other file of the recording |

Each event has:

| Field | Content |
| --- | --- |
| `kind` | `note`, `verify`, `check`, `attempt`, `stop-hook` or `review` |
| `by` | `person`, `agent`, `reviewer` or `demonstration` |
| `title` | One line, with what happened |
| `command`, `exitCode`, `output` | The command as it was written, its exit code and the path of what it printed. Null in a `note` |
| `source` | The path of the text of a `note`, the evidence of a `verify` or `check`, the `attempt.json` of an `attempt` or a `stop-hook`, or the `review.json` of a `review`. Null in a `stop-hook` that started no attempt |

Git must keep every byte, so `.gitattributes` says that nothing under `recordings/` is text to convert, and `.gitignore` stops
ignoring what is there.

## The command

```bash
dotnet run --project src/verdict-trail-cli -- replay --recording recordings/<name>
```

`--recording` is a folder of the repository, as the other paths without `<any path>`.

| Exit code | Meaning |
| --- | --- |
| 0 | The files agree with each other and the session was shown. It is not a decision about anything |
| 2 | The option is invalid, or there is no `recording.json` that this version can read |
| 3 | A file is missing, was changed, is not listed or cannot be read, or two of them do not agree |

Everything is checked before the first line of the session is printed. With 2 or 3, nothing of it is shown, and the message
names the file or the event.

### What is checked again

| Of | Check |
| --- | --- |
| Every file | It is a regular file of 1 MiB at most, not a link, with the hash of the list. Nothing else is in the folder, apart from `recording.json` |
| Evidence | Read with the rules of Core. Evaluating its criteria, links, test report and observations again gives the same evidence, with the same decision |
| An attempt | Read with the rules of Core. Its approval and logs have the hashes that it says, and so do its evidence, criteria and links when it has evidence. If it is ready, its evidence is generated, ready, of the real code without uncommitted changes, and about the candidate |
| A review | Read with the rules of Core. It is of that attempt, which is ready. The packet and the answer have its hashes, and the answer gives the same verdict about the same candidate |
| An exit code | The one that the command gives for that decision, outcome or verdict. The limit counts the recorded attempts of the same approval that are in the same folder and started before. A `stop-hook` always gives 0, and its output blocks only after a blocked attempt with corrections left. A `check` on blocked evidence gives 1 |

The commit, the bundle, the content of the packet, whether the evidence of a `check` was stale, and the notes cannot be checked without the
repository of the session. `replay` says so at the end. It shows them as they were recorded.

### What is shown

1. That this is a recording, with its date, who took part, how many sessions there were, the protections and what was left
   out.
2. Each event: its number, who did it, its title, its command, its exit code, and the text of its note or its output. For a
   `review` it also shows the reviewer's answer. The packet and the logs are named, not printed.
3. What was checked again, what could not be, and that nothing ran now and a person still has to decide.

| Rule | Reason |
| --- | --- |
| Every line starts with `RECORDED ` | A line that is copied, or a screenshot of any part, cannot pass for a result of now |
| The text of a file is quoted and its special characters are written out, with the [rules of the packet](reviews.md#the-packet) | The agent wrote some of it. In a terminal it could move the cursor or hide a line |
| A demonstration says `DEMONSTRATION, caused by a person` | It is not something that the agent did |
| It does not wait between events, nor imitate typing | The time would be invented |
| The same recording always prints the same bytes | It can be compared, and tests can check it |

`replay` starts no process, not even Git, uses no network and writes no file. The dashboard does not list a recording,
because it only reads `artifacts/runs` of the repository.

## Limits

- **The hashes find mistakes, not a forgery.** Whoever can change the recording can write all of it again, hashes included.
  Its history in Git and the review of its pull request are what protect it.
- **The protections, the names and the number of sessions are statements.** Nobody can check them later.
- **It is one session.** It shows that the workflow can work, not how often it does, nor that one agent is better than
  another.
- **The candidate's code could forge its own report**, as in [attempts](attempts.md#limits). Evaluating a forged report again
  gives the same forged result.
- **The recording does not follow the tool.** If a format changes, `replay` keeps reading version 1 of each file or the
  session is recorded again. The files are not migrated.
- **Windows is not checked**, as before.

## Acceptance checks

Tests cite the number, such as `Recorded session 3`. Most use a small synthetic recording that the tests build. The last two
use the real one.

1. A correct recording exits with 0. Each event appears once, in order, with its label, command and exit code. Two runs print
   the same bytes.
2. Every line of the output starts with `RECORDED `, also with a note, an output and an answer that have empty lines, a lone
   carriage return, an escape character, U+2028, U+202E, a byte that is not UTF-8 or a text that copies a line of `replay`.
   None of those characters is printed as it is.
3. These exit with 3 and show nothing of the session: each listed file with one more byte, missing, replaced by a link, by a
   folder or by a pipe, or longer than 1 MiB. So do a file that is not listed, and a link to a folder anywhere in the recording.
4. With its hash updated in the list, and in the records that name it, each of these still exits with 3: evidence with another
   verdict or decision, a test report with another result, an attempt with another approval, log or evidence, a ready attempt
   whose evidence is blocked or of another commit, a review of another attempt or of one that is not ready, one with another
   verdict than its answer, and a packet or an answer with another hash.
5. An event with an exit code that does not follow from its record exits with 3. A third blocked attempt with 4 is correct,
   and with 1 it is not. An attempt of another approval, or in another
   folder, does not count. A `stop-hook` with another exit code than 0, or whose output does not follow from its attempt, and a
   `check` with 0 on blocked evidence exit with 3 too.
6. These exit with 2: no option, a folder outside the repository, also through a link, one that does not exist, and a
   `recording.json` that is missing, malformed, not UTF-8, of another `schemaVersion`, or with an unknown property.
7. Core refuses a recording without events, with an unknown `kind` or `by`, a title with more than one line, a `note` with a
   command, another event without one, a `source` or an `output` that is not listed, a path that is absolute, repeated, has
   `..` or a backslash, a hash without its form, fewer sessions than one, a number of other sessions that does not match, and
   a missing or empty protection. A `review` before its attempt is refused too.
8. Text of a file is never in the message of an error.
9. No process starts, Git included, and no file changes. It works in a folder that has the repository's files and a `.git`
   that Git cannot read.
10. The dashboard shows the same runs with and without a recording.
11. The rules for `recording.json`, for the agreement between files and for the text are in Core, without files or processes.
12. The real recording exits with 0 in the test suite. Git tracks every file of it with the listed bytes, also with
    `core.autocrlf=true`. It has at least one `attempt` by the agent, a `review`, and the three demonstrations with
    `criterion-unverified:AC-01`, `evidence-stale` and `checks-changed:`.
13. No file of the real recording has a path of a personal folder, an email address, or the form of a known key or token.
    The test is shown to fail with one of each. A person also reads every file before it is published.

## Order of the work

1. This contract.
2. `replay`, with synthetic recordings and its section in the README. It does not need the session.
3. The session, with the tool that step 2 merged, and its recording in a pull request of its own.

## Outside this slice

A command that makes recordings, playback in the dashboard or on the landing page, a video, and more than one session. The
[motion pilot](../../docs/m4-motion.md) is independent.
