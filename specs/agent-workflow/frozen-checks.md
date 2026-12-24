# Frozen checks · Technical contract

**Status.** Draft for Santiago's approval. Not implemented. First check of the
[M4 verification plan](../../docs/m4-verification.md#acceptance-checks), under
[ADR-007](../../docs/decisions.md#adr-007--judge-the-agent-from-the-approved-revision).

An implementation agent must not be able to change what judges its work. Before anything is verified, its commit is
compared with a revision that a person approved. Any change outside the agreed scope pauses the workflow until a person
reviews it.

## Why

Reproduced on 2026-12-24 in disposable clones of `4f38338`:

| Change in the agent's checkout | Result today |
| --- | --- |
| The boundary defect in the API, and one line of `DecisionPolicy.cs` | AC-01 is `FAILED`, the decision is `READY FOR REVIEW` and `verify` exits with 0 |
| A new `.cs` file in `samples/Reservations.Api.Tests/Faults/bin/` | It is compiled and changes the verdict. The tree hash and `git status` stay the same |

## Terms

| Term | Meaning |
| --- | --- |
| Approved revision | The commit that a person approved, with the failing test that reproduces the defect. It holds the criteria, links, tests, scripts, CI and the verifier |
| Judge checkout | A clone at the approved revision, outside the agent's checkout. The verifier is built and run there |
| Candidate | One commit from the agent's checkout, named by its full SHA |
| Bundle | A [Git bundle](https://git-scm.com/docs/git-bundle): one file with the candidate and its history. It is made on the agent's side, with `git bundle create <file> HEAD` |
| Approval file | A JSON file outside both checkouts. A person writes it. No command creates or changes it |

```json
{
  "schemaVersion": 1,
  "approvedRevision": "<full SHA>",
  "allowedPaths": ["samples/Reservations.Api/"]
}
```

The allowed paths live here, not in `src/`, because `src/` never refers to the sample.

## Command

Build the judge checkout once, before the agent starts. Then run from it:

```bash
dotnet run --no-build --project src/verdict-trail-cli -- guard --approval <any path> --bundle <any path> --revision <full SHA>
```

`--approval` and `--bundle` accept paths outside the repository, like `--summary-file`.

| Exit code | Meaning |
| --- | --- |
| 0 | Every change is within the scope. The candidate can be verified |
| 1 | At least one change needs a person. One reason for each path: `checks-changed:<path>` |
| 2 | The approval file or an option is invalid, or a file or the judge checkout is not where it should be |
| 3 | The comparison could not be made: the judge does not match, the bundle cannot be read or is incomplete, the revision is not a commit in it, or Git failed |

Only 0 lets the workflow continue. Exit code 0 says nothing about the criteria: that is the job of `verify`.

## Rules

- **Scope.** The agent may add, edit or delete `.cs` and `.sql` files under an allowed path. Everything else needs
  a person, including new files.
- **Inside an allowed path**, these also need a person:
  - Any other file type. A `.csproj`, `.props` or `.targets` file can run commands during the build.
  - Anything below a `bin` or `obj` folder, at any depth and in any case. The tree hash leaves those folders out, and
    macOS does not tell `Bin` from `bin`.
  - Any entry whose mode is not `100644` on each side where it exists. That covers links, submodules and executable files,
    whether they are added, edited or deleted.
  - A path with a backslash or a control character.
- **Renames** count as a deletion and an addition, so both paths are checked.
- **Paths** are compared byte by byte, with case, except for `bin` and `obj`.
- **An allowed path** is one or more folder names, each followed by `/`. A name has only ASCII letters, digits, `.`, `_`
  and `-`. The names `.`, `..`, `.git`, `bin` and `obj` are refused in any case, and so is a first folder `artifacts`.
- **Every change outside the scope is reported**, sorted by path in ordinal order, and no change inside it is. In a printed
  path, a backslash becomes `\\` and a control character becomes `\u` and four lowercase hexadecimal digits, so two paths never look
  the same.
- **Net content decides.** A protected file that was changed and then restored is not a change.
- **Only commits are judged.** `--revision` is 40 lowercase hexadecimal digits and names a commit, not a tag or a tree.
  Uncommitted work is not part of the candidate, for better or worse. The output names the exact commit.
- **The judge must match.** Its `HEAD` is the approved revision and its working tree is clean, also of staged and untracked
  files. Otherwise the command stops with 3.
- **Separate places.** The approval file and the bundle are regular files outside the judge checkout. Links are resolved
  first. In the judge checkout `.git` must be a real folder, not a link or a linked worktree, which would share its
  configuration and hooks with another checkout. Any of these stops with 2.

A person who accepts a paused change approves a new revision: they update the approval file and create a new judge
checkout. There is no option to ignore a reason.

## Reading the candidate

The agent controls the configuration and hooks of its own repository, so `guard` never opens it. It only reads the
bundle, which has objects and no configuration.

The comparison happens in a new, empty, bare repository in the system's temporary folder, deleted at the end. Nothing is
written to the judge checkout. In order:

1. Fetch the approved revision from the judge checkout.
2. Copy the bundle to the temporary folder and use only the copy.
3. `git bundle unbundle <copy>`. Not `git fetch`, which follows a file that points to a repository.
4. `git cat-file -t <sha>` must say `commit`.
5. `git fsck --strict --no-dangling <sha>` must exit with 0.
6. `git diff-tree -r --no-renames --raw -z <approved> <sha>`

Tried on 2026-12-24 with Git 2.43.0 (Ubuntu `1:2.43.0-1ubuntu7.5`):

| Case | Result |
| --- | --- |
| Fetch from the agent's repository, owned by another user | Refused by Git, unless that repository is declared safe |
| The same fetch, with a partial clone set up in the agent's configuration and `GIT_NO_LAZY_FETCH=0` in the environment | It ran a program chosen by the agent. Without that variable, it did not |
| Reading a bundle that another user made | Works, with nothing declared safe |
| A text file that points to the agent's repository, instead of a bundle | `git fetch` followed it. `git bundle unbundle` refused it |
| A bundle with a folder named `..` | `git fetch` accepted it, even with `fetch.fsckObjects=true`. `git fsck` refused it |
| A bundle that lacks a file, or is cut short | Refused by `git fsck` and by `git bundle unbundle` |
| A commit that is not the tip of the bundle | Works |
| A rename, a mode change, a link and a tracked file under `bin/` | All listed. The rename appears as two paths |

Only the CLI runs these commands. The dashboard keeps the three queries of ADR-004.

## Limits

- **The tool cannot protect its own folder.** If the agent can write to the judge checkout or to the approval file, these
  checks prove nothing. The environment has to prevent it. The recorded session must say how it did.
- **`guard` does not know where the agent works.** It cannot tell whether its checkout is really separate from the judge's.
- **Git still parses a file from the agent.** Keep Git up to date where the judge runs.
- **The file is not a signature.** It records what was approved, not who approved it.
- **Allowed code still runs in the test process.** API code could try to detect the tests or change their results. The
  independent review and the person look for that in the diff.
- `guard` does not verify anything. The next check of the plan builds each candidate in a clean checkout and runs the
  approved verifier on it. Until then, a 0 from `guard` is not enough to trust a `verify` that ran in the agent's checkout.

## Recorded session

The current demo puts its fault in the test project, where the agent may not write. The session uses a separate branch
instead, never merged, with the same boundary defect in `HalfOpenIntervalOverlapRule`. The existing AC-01 test fails there
with 201 expected and 409 observed. A person approves that commit. The API on `main` stays correct and does not
know about the demo fault.

## Acceptance checks

Tests cite the number, such as `Frozen checks 4`. They use real disposable repositories.

1. A candidate that edits, adds, deletes and renames `.cs` and `.sql` files inside the allowed path exits with 0. The
   output has the full SHA of the candidate and no reasons.
2. A change to each of these exits with 1 and gives exactly `checks-changed:<path>`: criteria, links, an acceptance test,
   `src/`, `scripts/`, `.github/workflows/`, `.gitignore`, `Directory.Build.props` and `global.json`. An allowed edit in
   the same commit is not reported.
3. A new file outside the scope and a deletion are reported. So is a rename between two protected paths, with both of them,
   and a rename in either direction between a protected path and the allowed one, with the protected one.
4. Under the allowed path, these are reported: a project file, a file in `bin/`, `obj/`, `Sub/bin/` and `Bin/`, a new
   executable `.cs` file, a mode change, and a symbolic link and a submodule, each added and deleted. So are regular
   `.cs` files with a backslash, a line feed and an escape character in the name.
5. `samples/Reservations.Api.Tests/` and `samples/reservations.api/` are not inside `samples/Reservations.Api/`.
6. Several changes are all reported in ordinal order, tried with names that differ in case. Paths with a line feed, a
   carriage return, an escape character or a backslash each stay on one line and look different. So do a real line feed
   and the same name with the six characters `\u000a`.
7. A protected file changed in one commit and restored in the next exits with 0. The first of those commits, which is not
   the tip, exits with 1.
8. These exit with 2: a missing, malformed or incomplete approval file, an unknown property, another `schemaVersion`, no
   allowed paths, a null one and each kind of refused path. Also a revision that is short, uppercase, a name such as `HEAD`
   or starts with `-`, in the file or in the option.
9. These exit with 3: an unknown commit, a tag, a tree, a crafted tree with `..`, a bundle that lacks a file, one cut
   short, a text file that points to a repository, a judge at another revision, a Git
   failure, and a judge with an unstaged, a staged or an untracked change.
10. These exit with 2: an approval file or a bundle that is missing, a folder or inside the judge checkout, also through a
    symbolic link, and a judge whose `.git` is a file or a symbolic link to a folder.
11. The judge checkout keeps the same files, including `.git`. The temporary folder is gone, also after a failure. A bundle
    from a repository that no longer exists still works.
12. The two cases in [Why](#why) exit with 1. For the second one, the file is committed.
13. Uncommitted work changes nothing: a protected edit still gives 0, and undoing a committed one without a commit still
    gives 1.
14. The rule that classifies changes is in Core and has no Git, process or sample dependency. The code that runs these Git
    commands is not public outside the CLI, so the dashboard cannot reach it.

## Outside this slice

Running the candidate and saving each attempt, the Stop hook with its limit of two corrections, the independent
reviewer, the recording and its playback. Each one gets its own specification.
