# Recorded session · Technical contract

**Status.** Accepted by Santiago, 2026-12-24. `replay` is implemented, and the recording is
[`recordings/adjacent-booking`](../../recordings/adjacent-booking/recording.json). Fifth check of the [M4 verification plan](../../docs/m4-verification.md#acceptance-checks), under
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
| The test report of the attempt | It has the name of the user, a place for that of the computer, and the full path of the checkout. The logs have that path too, and the one of the home folder. So does what most commands print |
| A file under a folder called `artifacts` | Git ignores it, wherever it is |

So the files of a session are enough to explain it, but nothing reads them later, some are ignored by Git, and they carry
the details of the computer where it ran.

## The session

It uses the defect that [frozen checks](frozen-checks.md#recorded-session) agreed: `HalfOpenIntervalOverlapRule` treats the
end of a slot as taken. It lives in one commit, on a branch that is never merged. The API on `main` stays correct.

1. **Approve.** Santiago approves that commit. He writes the approval file, or someone does it for him and the
   recording says who. The judge is a new clone at it, built once.
2. **Before.** `verify` in the judge gives `criterion-failed:AC-01`.
3. **Implement.** The agent receives a written task and works in its own checkout. It hands in a bundle.
4. **Attempt.** `attempt` or `stop-hook` verifies it. If it is blocked, the agent corrects it, within the
   [limit](corrections.md#the-limit).
5. **Review.** `review-packet`, a reviewer that receives only the packet, and `review-record`. A `FAIL` goes back to 3,
   within the same limit.
6. **Demonstrations.** Three things that a person causes on purpose, after the review and in other clones:
   - `verify` on a commit that only takes the link of AC-01 out of the reviewed one. The suite passes and the run is blocked.
   - `verify` on the reviewed commit, an edit of the API, and `check`. The evidence is stale.
   - `attempt` with a commit that weakens an acceptance test. It needs a person. Its attempts folder is another one, so the
     session's own records do not change.
7. **Decide.** The recording ends with the work waiting for a person. Nothing is merged or approved in it.

Rules for whoever records:

- **Nothing in steps 3 to 5 is arranged.** The task does not tell the agent to fail, nor how to fix the defect. If it is
  right the first time, the recording has no correction, and says so.
- **The demonstrations are never shown as something that the agent tried.** They have their own folder and label.
- **Every session that was started counts.** The recording says how many there were and why the others are not it. The
  roadmap asks for a reviewable report, so the recording is a session with a ready attempt and a review, whatever its
  verdict. One that ended before that is counted and explained.
- **No file is edited.** If one has something private, the session is recorded again. To avoid it, everything that
  writes a file of the recording runs in a container or a virtual machine that can be thrown away: the judge, the attempts and
  the demonstrations. Its user and its computer are both called `session`, and every folder that it uses, the home folder too,
  is under `/session`.
- **The agent can work in another container**, which can also be thrown away. Only its bundle and its messages go into the
  first one, and nobody edits them, so the task asks it to leave personal details out. The recording says what the two
  containers share and whether the agent could write there.
- **The reviewer can run on any computer**, because only its answer goes into the recording.
- **What the agent could read is said**, if it could help it: a document that names the defect, or a version of the code
  without it.
- **The agent cannot write** to the judge, the approval, the attempts or the settings of the hook, and the recording says what
  prevented it for each one. "Nothing prevented it" is a valid answer. A rule in the task does not count as a protection.
- **The reviewer** works as [reviews](reviews.md#the-reviewer) asks. The recording says what prevented it from using tools,
  the network and the repository, what it received besides the packet, and how its answer was saved. If one of those rules
  was not enforced or not met, the recording says so.

Santiago chooses the place, the agent and the reviewer before the session. The recording names them.

## The files

```text
recordings/<name>/
  recording.json
  approval.json
  notes/                            texts, such as the task and the last message of the agent in each turn
  before/                           specs/ and artifacts/runs/<run id>/
  attempts/<attempt id>/            attempt.json, its logs, checkout/, and the packet, the answer and review.json
  demonstrations/<name>/            specs/ and artifacts/runs/<run id>/, or attempts/<attempt id>/
```

`checkout/` has only `specs/` and `artifacts/runs/<run id>/`. The files keep the paths that the records give them: those of an
attempt are relative to its folder, and those of an evidence to the folder that has its `artifacts/runs/<run id>/`. So the
records stay as they were written.

The bundles, the source code, what the commands printed, the runs of the shared checks, every `report.md`, and the
`test-output.log` of a `verify` outside an attempt are left out, because no record names them. The packet has the complete
change, and `replay` shows the records instead of a copy of the console. The exception is `check`, which writes no file.

`recording.json` is strict and versioned, like the other files. Every text is one line of
printable ASCII with something to see in it, and so is every path.

| Field | Content |
| --- | --- |
| `schemaVersion` | 1 |
| `title` | A text |
| `recordedOn` | The date in UTC, `yyyy-MM-dd` |
| `implementer`, `reviewer` | A text each: the program, its version and the model, as a person states them |
| `otherSessions` | A list with one text for each session that was started and is not this one. It can be empty |
| `protections` | A text in each of `judge`, `approval`, `attempts`, `hookSettings` and `reviewer` |
| `leftOut` | A list of texts, at least one: what is not in the recording |
| `events` | At least one, in the order in which they happened |
| `files` | A list of `{ "path", "sha256" }`, one for every other file. The path is relative to the recording, with `/` |

The events are of these kinds. A field that is not in the table is not allowed.

| `kind` | Other fields |
| --- | --- |
| `note` | `by`: `person`, `agent` or `reviewer`. `title`: a text. `source`: a file in `notes/` |
| `verify` | `source`: its `evidence.json`, in `artifacts/runs/<run id>/` of `before/` or of `demonstrations/<name>/` |
| `attempt` | `source`: its `attempt.json`, in `attempts/<attempt id>/` or `demonstrations/<name>/attempts/<attempt id>/`. `startedBy`: `command` or `stop-hook` |
| `review` | `source`: its `review.json`, in `attempts/<attempt id>/`. It stands for the packet, the answer and the record |
| `check` | `source`: the `evidence.json` of an earlier `verify`. `exitCode`: 0 or 1. `output`: a file in `notes/` with what it printed |

A command that created nothing, such as an `attempt` without corrections left, can only be told in a `note`.

Nobody writes the result of an event in `recording.json`: it comes from the record. An event is a demonstration when its
`source` is under `demonstrations/`. A `note` never is one, so it has no such label, and once the first demonstration has
started only a person can write one.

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
| 2 | The option is invalid, or `recording.json` is not a file that this version can read |
| 3 | Another file is missing, was changed, is not listed or cannot be read, or two of them do not agree |

Everything is checked before the first line of the session is printed. With 2 or 3, nothing of it is shown, and the message
names the file or the number of the event.

### What is checked again

| Of | Check |
| --- | --- |
| Every file | It is a regular file of 1 MiB at most, not a link or a pipe. This includes `recording.json`. The others have the hash of the list, and nothing else is in the folder |
| The list | Every file has a use: it is the approval, the source or the output of an event, or a file that one of those records names. No record is the source of two events, apart from an evidence with its `verify` and its `check` |
| The order | The time in the records never goes back from one event to the next: the start of a `verify` or an `attempt`, and the date of a `review`. From the first demonstration on, there are only demonstrations and notes by a person |
| Evidence | Read with the rules of Core. Evaluating its criteria, links, test report and observations again gives the same evidence. Its run id is the name of its folder. It is generated, about the real code and not about the demo fault, and without uncommitted changes |
| The approval | Read with the rules of Core. There is one, and every attempt has its hash, its revision and its allowed paths |
| An attempt | Read with the rules of Core. Its id is the name of its folder, and its logs and evidence have the hashes that it says |
| The evidence of an attempt | It is about the candidate, with the criteria, the links and the exit code of the suite that the attempt says. If the step `verify` passed, it is ready. If it failed, it is blocked and not by `tool-timeout`. If it ran out of time, it is blocked with `tool-timeout`. If the attempt is blocked, both have the same reasons |
| The limit | In one attempts folder, no attempt starts after three with a verdict |
| A review | Read with the rules of Core. It is in the folder of its attempt, which is ready and is an earlier event, and has its id, candidate and approval. The packet and the answer have its hashes, and the answer gives the same verdict about the same candidate |
| A `check` | On blocked evidence it gives 1. On ready evidence it can give 0 or 1 |

The commit, the packet, the logs, whether the evidence of a `check` was stale, the notes and every text of `recording.json`
cannot be checked with these files. `replay` says so at the end. They are shown or named as they were recorded.

### What is shown

1. That this is a recording, with its date, who took part, the other sessions, the protections and what was left out.
2. Each event, with its number and its kind:
   - A `verify` shows the criteria and the decision, with its reasons.
   - An `attempt` shows how it was started, its steps, outcome and reasons, and the criteria of its evidence. If it is
     blocked or ready, also the corrections left after it. The logs are named, not printed.
   - A `review` shows the verdict, the reviewer that the record names, and the answer. The packet is named, not printed.
   - A `check` shows its exit code and its output, with `printed by the command, not checked again`.
   - A `note` shows who wrote it, its title and its text, with `not checked`.
3. What was checked again, what could not be, and that nothing ran now and a person still has to decide.

| Rule | Reason |
| --- | --- |
| Every line starts with `RECORDED ` | A line that is copied, or a screenshot of any part, cannot pass for a result of now |
| Everything that comes from the recording, also its fields, names and paths, has its special characters written out with the [rules of the packet](reviews.md#the-packet) | The agent wrote some of it. In a terminal it could move the cursor or hide a line |
| The text of a file is also quoted, line by line | It could imitate a line of `replay` |
| A demonstration says `DEMONSTRATION, caused by a person` | It is not something that the agent did |
| It does not wait between events, nor imitate typing | The time would be invented |
| The same recording always prints the same bytes | It can be compared, and tests can check it |

`replay` starts no process, not even Git, uses no network and writes no file. The dashboard does not list a recording,
because it only reads `artifacts/runs` of the repository.

## Limits

- **The hashes find mistakes, not a forgery.** Whoever can change the recording can write all of it again, hashes included.
  Its history in Git and the review of its pull request are what protect it.
- **The protections, the names, the other sessions and who started an attempt are statements.** Nobody can check them later.
- **It is one session.** It shows that the workflow can work, not how often it does, nor that one agent is better than
  another.
- **The candidate's code could forge its own report**, as in [attempts](attempts.md#limits). Evaluating a forged report again
  gives the same forged result.
- **The recording does not follow the tool.** If a format changes, `replay` keeps reading version 1 of each file or the
  session is recorded again. The files are not migrated.
- **Recording a session on Windows is not checked.** Most tests of `replay` run there in CI.

## Acceptance checks

Tests cite the number, such as `Recorded session 3`. Most use a small synthetic recording that the tests build. The last two
use the real one.

1. A correct recording exits with 0. Each event appears once, in order, with its kind and the result of its record. Two runs
   print the same bytes. A field, a reason or a criterion that changes in a record changes what is shown.
2. Every line of the output starts with `RECORDED `, also with a note, a `check` output and an answer that have empty lines, a
   lone carriage return, an escape character, U+2028, U+202E or a text that copies a line of `replay`, with a note and an
   output that have a byte that is not UTF-8, with a criterion and a test name in the records that have those characters or a
   line feed, and with a reviewer whose name is not ASCII. None of them is printed as it is, nor in the message about a file
   that is not listed. An answer that is not UTF-8 exits with 3, as [reviews](reviews.md#the-reviewer) asks.
3. These exit with 3 and show nothing of the session: each listed file with one more byte, missing, replaced by a link, by a
   folder or by a pipe, or longer than 1 MiB. So do a file that is not listed, a link to a folder anywhere in the recording,
   and a listed file without a use.
4. With only the list updated, another approval, log, packet, answer, criteria, links, test report, observations or evidence
   exits with 3, because the record that names it has another hash.
5. With the list and every hash that names it updated, these still exit with 3:
   - evidence with another verdict or decision, a test report with another result, an evidence that is imported, about the demo
     fault or with uncommitted changes, and one in a folder with another run id
   - an approval with another revision or other allowed paths than the attempt, and an attempt in a folder with another id
   - an attempt, for each outcome that can have evidence, whose evidence has another commit, other criteria or links, another
     exit code of the suite, or a decision that is not the one of its step `verify`, also when it stopped at `recheck`
   - a blocked attempt whose evidence has other reasons
   - a review with another attempt, candidate or approval, of an attempt that is not ready, or with another verdict than its
     answer
6. These exit with 3 too: a fourth attempt after three with a verdict, two events with the same record, a review without its
   attempt before it, times that go back, an event of the session after a demonstration, and a `check` with 0 on blocked
   evidence or without its `verify`. These do not: a fourth attempt when one of the others was stopped, incomplete or needed a
   person, and a demonstration with its own attempts folder after three verdicts.
7. The corrections left are those of the [limit](corrections.md#the-limit): 2, 1 and 0 after each ready or blocked attempt. After
   any other they are not shown, and it does not count.
8. A `verify`, an `attempt` and a `check` under `demonstrations/` have the label, and one outside it never does. A `note` by a
   person between two demonstrations and after the last one is correct and has no label. One by the agent or the reviewer
   after the first demonstration exits with 3.
9. These exit with 2: no option, a folder outside the repository, also through a link, one that does not exist, and a
   `recording.json` that is missing, a link, a folder, a pipe, longer than 1 MiB, malformed, not UTF-8, of another
   `schemaVersion`, or with an unknown property. None of them waits.
10. Core refuses, and the command exits with 2: a list that cannot be empty and is, each text when it is missing, empty, or
    has a line end, an escape character or U+202E, a path with one of them, a date in another form, an unknown `kind`, `by` or
    `startedBy`, a field that its kind does not have, a missing one, a `source` or an `output` that is not listed or is in
    another folder than its kind asks, a hash without its form, and a path that is absolute, repeated, `recording.json`, or
    has `..`, `.`, an empty part or a backslash.
11. The content of a file is never in the message of an error.
12. No process starts, Git included, and no file changes. It works in a folder that has the repository's files and a `.git`
    that Git cannot read. The dashboard shows the same runs with and without a recording.
13. The rules for `recording.json`, for the agreement between records and for the text are in Core, without files or processes.
14. The real recording exits with 0 in the test suite. Git tracks every file of it with the listed bytes, also with
    `core.autocrlf=true`. Outside `demonstrations/` it has a `verify` with `criterion-failed:AC-01`, a ready `attempt` and its
    `review`. Under it, the records have an evidence with only `criterion-unverified:AC-01` and an attempt with
    `checks-changed:`, and a `check` of ready evidence gives 1 and its output says `evidence-stale`.
15. In the real recording, every user and computer that a test report names, also in the name of the run, is `session`. No
    file has a path of a home folder outside `/session`, an email address, or the form of a known key or token. The test is
    shown to fail with one of each, and with a user or a computer that has another name. A person also reads every file before
    it is published.

## Order of the work

1. This contract.
2. `replay`, with synthetic recordings and its section in the README. It does not need the session.
3. The session, with the tool that step 2 merged, and its recording in a pull request of its own.

## Outside this slice

A command that makes recordings, playback in the dashboard or on the landing page, a video, and more than one session. The
[motion pilot](../../docs/m4-motion.md) is independent.
