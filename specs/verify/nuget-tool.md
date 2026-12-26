# NuGet tool · Technical contract

**Status.** Proposed on 2026-12-26, waiting for Santiago. Third slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-015](../../docs/decisions.md#adr-015--ship-the-cli-as-one-net-tool).

Today the only way to use `verify` in another repository is the path to a clone of this one. With this slice VerdictTrail is a .NET tool:

```bash
dotnet new tool-manifest
dotnet tool install verdict-trail
dotnet verdict-trail verify --criteria specs/criteria.json --links specs/links.json
```

## Why

Tried on 2026-12-26 with the SDK 10.0.404 on Linux: the CLI at `2a54ff4` packed as a tool, installed from a folder in a new repository with
one NUnit suite on VSTest and nothing else.

| What was tried | Result |
| --- | --- |
| `verify`, `check` and `verify --approval`, with `bin/`, `obj/` and `artifacts/` in `.gitignore` | They work: ready for review, and `evidence-stale` after an edit |
| The first `verify` in a clean repository without a `.gitignore` | It stops with 3 and says that the code changed during the run. It did not: the run created `artifacts/`, `bin/` and `obj/` |
| The same command again | It works, because the working tree already had changes |
| A repository without commits | It stops with 3 and shows the words of Git about `HEAD` |
| `demo` | It stops with 2: `specs/reservations/criteria.json` does not exist |
| `--help` and `--version` | They print the usage as an error |
| The version in the evidence | `0.3.0.0` for the package `0.3.0-try.1` |
| The contents of the package | Local paths of the computer that built it, no readme, no license, and "Package Description" as its description |

## The package

1. **One package, `verdict-trail`**, with the command `verdict-trail`. It has the CLI, `Core` and `Workspace`, and no third-party library. The
   dashboard, the sample and the recordings are not in it.
2. **It needs the .NET 10 SDK**, as `verify` does.
3. **Its page** has a description, the license `Apache-2.0`, the address of this repository, the commit that it was built from and a readme of its own. That
   readme says what it is, how to install it, the two files with a complete example, the exit codes and what it does not protect against. Its links are absolute, because
   nuget.org does not follow relative ones.
4. **No path of the computer that built it** is in any file of the package.
5. **One version**, in the project of the CLI. This slice sets `0.3.0-preview.1`. Santiago decides when it stops being a preview.

A local tool is the way that the documents teach, because its manifest fixes the version for everyone in a repository. A global one works too.

## The commands

1. **`--version`** prints the version of the package and ends with 0, also outside a repository.
2. **`--help`**, `-h` and `help` print the usage to the standard output and end with 0, also outside a repository. Without a command, or with an unknown one, the
   usage is still an error with 2.
3. **`toolVersion`** in new evidence is the version of the package, such as `0.3.0-preview.1`, without the commit. It is a text that no rule
   reads, so the `schemaVersion` does not change and old evidence is still valid.
4. **`verify`, `check` and `evaluate`** work in any repository, with every rule of their contracts.
5. **`demo`** needs the sample of this repository. In another one it ends with 2 and says so, with the address where the demo is.
6. **`guard`, `attempt`, `stop-hook`, `review-packet`, `review-record` and `replay`** are in the package and do not change. Those that depend on files of this
   repository keep their messages until the [slice](../../ROADMAP.md#m5-public-release) that opens them. The usage and the readme of the package say
   which commands work in any repository.

## The first run

1. **What a run creates is not a change in the code.** To know whether the code changed during the run, `verify` compares the commit, the
   [hash](../../docs/decisions.md#adr-003--bind-review-evidence-to-working-tree-content) of the files, and whether a file that Git follows has changes. A new
   file that Git does not follow counts through the hash, which already leaves out the root `artifacts` folder and any `bin` or `obj` folder.
2. **`workingTreeDirty`** in the evidence keeps its meaning, any change at all, and is read before the run creates anything. So in a repository without a
   `.gitignore` it is false in the first run and true in the next ones. It does not block either of them.
3. **A repository without commits** stops with 3, and the message asks for a first commit.
4. `verify` does not write a `.gitignore` or any other file outside `artifacts/runs/`. The readme says which three lines to add.

The same comparison is used with `--approval`. The checkouts of `guard` and `attempt` have their own check of changes, which stays strict.

## Publishing

This slice does **not** publish anything. CI builds the package and tries it, and keeps no key. Publishing on nuget.org cannot be undone: a version can be
hidden, never deleted or replaced. It is a separate step that Santiago approves each time, with the exact version and commit.

On 2026-12-26 nobody had the names `verdict-trail` and `VerdictTrail` on nuget.org.

## Limits

- **An installed tool is not a frozen one.** An agent that can edit the manifest can change its version, or run something else with that name. As with any other
  instruction, run `check` yourself, with your own copy of the tool.
- **The dashboard still needs a clone** of this repository, and only shows the evidence of that clone.
- **The expected and the observed value** still need tests that write `observations.jsonl`.
- **A new source file in a folder named `bin` or `obj`** can be compiled and is not in the hash, [as today](../agent-workflow/frozen-checks.md). If it appears during the run and Git
  does not follow it, nothing says so. In a repository that ignores those folders, this was already the case.
- **Windows is not checked.**

## Acceptance checks

Tests cite the number, such as `NuGet tool 3`. Checks 1 to 4 use the real package, installed from a folder in a new temporary repository with its own
tool manifest. They never use nuget.org to get VerdictTrail.

1. The installed tool gives `verify` ready for review, `check` ready and `check` with `evidence-stale` after an edit, in a repository with an NUnit suite.
2. The same repository without a `.gitignore` and with a clean working tree works at the first run. So does `verify --approval`.
3. A broken requirement in that repository gives 1 with `criterion-failed`.
4. The package has only the files of [The package](#the-package), its readme and its license, the metadata of rule 3 and no local path. The links of its readme are absolute.
5. `--version` and `--help` end with 0 outside a repository. No command and an unknown one end with 2.
6. New evidence has the version that `--version` prints. The recordings and the saved evidence of this repository still pass `check`.
7. During a run, a new file in the root `artifacts/` or in a `bin/` or `obj/` that Git does not follow does not stop it. A new file anywhere else does, also in a folder named
   `artifacts` that is not in the root. So does a change in a file that Git follows in `bin/`. `workingTreeDirty` is false in the first run of check 2 and true in the second.
8. A source file that changes during the run still stops with 3.
9. A repository without commits stops with 3 and asks for one. `demo` in another repository ends with 2 and names this one.
10. `guard` and `attempt` still refuse a judge checkout with a new file in `bin/` that is not ignored.
11. The README and the landing give the command of the package only once it is published. Until then they say that there is none.

## Outside this slice

Publishing the package, the dashboard in it, and the rest of [M5](../../ROADMAP.md#m5-public-release): weak tests, `guard` and `attempt` for other repositories, and the user guide.
