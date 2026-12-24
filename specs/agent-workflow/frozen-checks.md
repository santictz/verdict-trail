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

Run from the judge checkout:

```bash
dotnet run --project src/verdict-trail-cli -- guard --approval <any path> --candidate <any path> --revision <full SHA>
```

`--approval` and `--candidate` accept paths outside the repository, like `--summary-file`.

| Exit code | Meaning |
| --- | --- |
| 0 | Every change is within the scope. The candidate can be verified |
| 1 | At least one change needs a person. One reason for each path: `checks-changed:<path>` |
| 2 | The approval file or an option is invalid |
| 3 | The comparison could not be made |

Only 0 lets the workflow continue. Exit code 0 says nothing about the criteria: that is the job of `verify`.

## Rules

- **Scope.** The agent may add, edit or delete regular `.cs` and `.sql` files under an allowed path. Everything else needs
  a person, including new files.
- **Inside an allowed path**, these also need a person:
  - Any other file type. A `.csproj`, `.props` or `.targets` file can run commands during the build.
  - Anything below a `bin` or `obj` folder, because the tree hash leaves those folders out.
  - Symbolic links, submodules and changes of file mode.
- **Renames** count as a deletion and an addition, so both paths are checked.
- **Paths** are compared byte by byte, with case. An allowed path ends in `/`, is relative and has no `..`.
- **All changes are reported**, sorted by path in ordinal order, not only the first. Control characters in a path are
  escaped before printing.
- **Net content decides.** A protected file that was changed and then restored is not a change.
- **Only commits are judged.** Uncommitted work is not part of the candidate. The output names the exact commit.
- **The judge must match.** Its `HEAD` is the approved revision and its working tree is clean. Otherwise the command
  stops with 3.
- **Separate places.** If the judge checkout, the agent's checkout or the approval file is inside one of the other
  two, the command stops with 2. Links are resolved first.

A person who accepts a paused change approves a new revision: they update the approval file and create a new judge
checkout. There is no option to ignore a reason.

## Reading the candidate

The agent controls its own `.git/config` and hooks, so no Git command uses its checkout as the working repository. The
judge fetches the commit by SHA, without tags, references or automatic maintenance, and compares both trees in its own
object store:

```text
git fetch --no-tags --no-write-fetch-head --no-auto-maintenance <candidate> <sha>
git diff-tree -r --no-renames --raw -z <approved> <sha>
```

Tried on 2026-12-24 with Git 2.43.0. The agent's checkout had a `core.fsmonitor` program, an
`uploadpack.packObjectsHook` and repository hooks. A commit there ran the first and the last. The fetch ran none of the
three. The comparison listed a rename as two paths, and showed a mode change, a link and a tracked file under `bin/`.

Only the CLI runs these commands. The dashboard keeps the three queries of ADR-004.

## Limits

- **The tool cannot protect its own folder.** If the agent can write to the judge checkout or to the approval file, these
  checks prove nothing. The environment has to prevent it. The recorded session must say how it did.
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

1. A candidate that edits, adds and deletes `.cs` and `.sql` files under the allowed path exits with 0.
2. A change to each of these exits with 1 and names the path: criteria, links, an acceptance test, `src/`, `scripts/`,
   `.github/workflows/`, `.gitignore`, `Directory.Build.props` and `global.json`.
3. A new file outside the scope, a deletion and both sides of a rename are reported. A rename from a protected path into
   the allowed one is reported too.
4. Under the allowed path, a project file, a file below `bin/` or `obj/`, a symbolic link, a submodule and a mode change
   are reported.
5. `samples/Reservations.Api.Tests/` and `samples/reservations.api/` are not inside `samples/Reservations.Api/`.
6. Several changes are all reported, in order. A path with a line break stays on one line.
7. A protected file changed in one commit and restored in the next exits with 0.
8. A missing, malformed or incomplete approval file, an unknown property, another `schemaVersion`, a short SHA, no
   allowed paths or an unsafe one exits with 2.
9. An unknown candidate commit, a judge at another revision, a judge with changes and a Git failure exit with 3.
10. Nested places exit with 2, also through a symbolic link.
11. With a `core.fsmonitor` program, an `uploadpack.packObjectsHook` and hooks in the agent's checkout, none of them runs.
    The judge gets no new references, and the agent's checkout does not change.
12. The two cases in [Why](#why) exit with 1. For the second one, the file is committed.
13. The rule that classifies changes is in Core and has no Git, process or sample dependency.

## Outside this slice

Running the candidate and saving each attempt, the Stop hook with its limit of two corrections, the independent
reviewer, the recording and its playback. Each one gets its own specification.
