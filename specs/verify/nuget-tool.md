# NuGet tool · Technical contract

**Status.** Proposed on 2026-12-26, waiting for Santiago. Third slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-015](../../docs/decisions.md#adr-015--ship-the-cli-and-the-dashboard-as-one-net-tool).

Today the only way to use `verify` in another repository is the path to a clone of this one. With this slice VerdictTrail is a .NET tool:

```bash
dotnet new tool-manifest
dotnet tool install verdict-trail --prerelease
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
| The dashboard, published inside the package and started in the new repository | It lists the run of that repository and opens it, with the form for the decision. Saving one was not tried |
| The size with the dashboard | 18 MB. Almost all of it is SQLite for 22 systems |
| The contents of the package | Local paths of the computer that built it, no readme, no license, and "Package Description" as its description |

## The package

1. **One package, `verdict-trail`**, with the command `verdict-trail`. It has the CLI, `Core`, `Workspace` and, in a folder of its own, the
   [dashboard](#the-dashboard) as it is published. Only that folder has third-party libraries: Dapper, SQLite and what they need. The sample and the recordings are not in the package.
2. **It needs the .NET 10 SDK or a later one**, as `verify` does. The tool and the dashboard start with a later major version of .NET when 10 is not installed. The dashboard also needs the ASP.NET Core runtime, which comes with the SDK of Microsoft. Some systems install it apart.
3. **Its page** has a description, the license expression `Apache-2.0 AND MIT AND OFL-1.1`, the address of this repository, the commit that it was built from and a readme of its own. That
   readme says what it is, how to install it, the two files with a complete example, the exit codes and what it does not protect against. Its links are absolute, because
   nuget.org does not follow relative ones.
4. **SQLite is included only for** Windows, macOS and Linux, with glibc and with musl, on x64 and arm64.
5. **The licenses** are files in the package: the one of this repository, and those of the third-party libraries and of the fonts. The code of VerdictTrail is `Apache-2.0`. The others in the expression are of what the dashboard brings, and the
   expression changes if they do.
6. **No path of the computer that built it** is in any file of the package.
7. **One version**, in the project of the CLI. This slice sets `0.3.0-preview.1`, so the command to install it needs `--prerelease`. Santiago decides when it stops being a preview.

A local tool is the way that the documents teach, because its manifest fixes the version for everyone in a repository. A global one works too.

## The commands

1. **`--version`** prints the version of the package and ends with 0, also outside a repository.
2. **`--help`**, `-h` and `help` print the usage to the standard output and end with 0, also outside a repository. Without a command, or with an unknown one, the
   usage is an error with 2, also outside a repository, where today it is 3. After `--version`, `--help`, `-h` or `help`, anything else is an error with 2, and so is `--help` after a command.
3. **`toolVersion`** in new evidence is the version of the package, such as `0.3.0-preview.1`, without the commit. It is a text that no rule
   reads, so the `schemaVersion` does not change and old evidence is still valid.
4. **`verify`, `check` and `evaluate`** work in any repository, with every rule of their contracts.
5. **`dashboard`** opens the review of the repository where it is called, as the [next section](#the-dashboard) says.
6. **`demo`** needs the sample of this repository. In another one it ends with 2 and says so, with the address where the demo is.
7. **`guard`, `attempt`, `stop-hook`, `review-packet`, `review-record` and `replay`** are in the package and do not change. Those that depend on files of this
   repository keep their messages until the [slice](../../ROADMAP.md#m5-public-release) that opens them. The usage and the readme of the package say
   which commands work in any repository.

## The dashboard

`verdict-trail dashboard` starts the dashboard for the repository that contains the current folder, and says its address, `http://127.0.0.1:5188/`. It is what `dotnet run --project
src/verdict-trail-web` starts today, which still works, with the same [review](../dashboard/run-review.md) and [decisions](../dashboard/decisions.md), except for the texts of rule 6.

1. **Another process.** The CLI starts the published dashboard and waits for it. The CLI does not load ASP.NET Core or SQLite, and the dashboard does not reference the CLI, so
   [ADR-004](../../docs/decisions.md#adr-004--share-repository-access-without-sharing-process-control) stands: it cannot run a suite.
2. **The same limits.** It only listens on this computer, refuses other hosts and origins, and writes only `artifacts/decisions.db` in that repository.
3. **The repository does not configure it.** Its `appsettings.json`, those for an environment such as `appsettings.Production.json`, and its `wwwroot` are not read. Before this slice the dashboard took its settings and its files from
   the folder where it was started.
4. **It takes no options.** Any option is an error with 2. A folder that is not in a Git repository gives 3, as in the other commands.
5. **It ends** with Ctrl+C, with 0, and leaves no process behind. If the port is taken or the ASP.NET Core runtime is missing, it ends with 3 and says which.
6. **Two texts change**, here and in a clone: those of an empty list and of a [comparison](../dashboard/comparison.md) without another run. Today they say to run the demo of this repository. They say
   to run `verdict-trail verify --criteria <path> --links <path>`.

## The first run

1. **What a run creates is not a change in the code.** To know whether the code changed during the run, `verify` compares three things, before and after: the
   commit, the [hash](../../docs/decisions.md#adr-003--bind-review-evidence-to-working-tree-content) of the files, and the list and the content of the files that Git
   follows inside the folders that the hash leaves out, which are the root `artifacts` and any `bin` or `obj`. So a new file there does not stop the run, and a
   followed one that changes, appears or disappears does, also when the working tree already had changes. This is only for a run: `check` and the dashboard
   keep their three queries.
2. **`workingTreeDirty`** in the evidence keeps its meaning, any change at all, and is read before the run creates anything. So in a repository without a
   `.gitignore` it is false in the first run and true in the next ones. It does not block either of them.
3. **A repository without commits** stops with 3, and the message asks for a first commit.
4. `verify` does not write a `.gitignore` or any other file outside `artifacts/runs/`. The readme says which three lines to add: `artifacts/`, `bin/` and `obj/`.
5. **With `--approval`, `artifacts/` has to be ignored.** There, any file that Git shows and nobody approved [blocks](../agent-workflow/approved-checks.md#what-changed), and that rule does not
   change. Today it runs both suites and then stops with 3. Now it stops with 3 before running, and the message names the three lines and says to commit them before approving a revision.

The checkouts of `guard` and `attempt` also keep their own check of changes, which stays strict.

## Publishing

This slice does **not** publish anything. CI builds the package and tries it, and keeps no key. Publishing on nuget.org cannot be undone: a version can be
hidden, never deleted or replaced. It is a separate step that Santiago approves each time, with the exact version and commit.

On 2026-12-26 nobody had the names `verdict-trail` and `VerdictTrail` on nuget.org.

## Limits

- **An installed tool is not a frozen one.** An agent that can edit the manifest can change its version, or run something else with that name. As with any other
  instruction, run `check` yourself, with your own copy of the tool.
- **One dashboard at a time**, because the port is fixed. Another repository has to wait until it ends.
- **Decisions stay on this computer.** `artifacts/decisions.db` is not shared, and nobody signs a decision, as today.
- **The expected and the observed value** still need tests that write `observations.jsonl`.
- **A repository that commits what it builds** in `bin` or `obj` stops with 3 when the build changes those files, now also if the tree already had changes.
- **A new source file in a folder named `bin` or `obj`** can be compiled and is not in the hash, [as today](../agent-workflow/frozen-checks.md). If it appears during the run and Git
  does not follow it, nothing says so. In a repository that ignores those folders, this was already the case.
- **Windows is not checked.**

## Acceptance checks

Tests cite the number, such as `NuGet tool 3`. Checks 1 to 4 and 12 to 14 use the real package, installed from a folder in a new temporary repository with its own
tool manifest. They never use nuget.org to get VerdictTrail.

1. The installed tool gives `verify` ready for review, `check` ready and `check` with `evidence-stale` after an edit, in a repository with an NUnit suite.
2. The same repository without a `.gitignore` and with a clean working tree works at the first run and at the second. There, `verify --approval` stops with 3 before running, names the three
   lines and creates no folder. With those lines in the approved revision, it is ready.
3. A broken requirement in that repository gives 1 with `criterion-failed`.
4. The package has only the files of [The package](#the-package), its readme and its license, the metadata of rule 3, SQLite only for the systems of rule 4, the licenses of rule 5 and no local path. The links of its readme are absolute.
5. `--version` and `--help` end with 0 outside a repository. No command, an unknown one and an extra argument end with 2, inside and outside.
6. New evidence of `verify`, with and without `--approval`, has the version that `--version` prints. Evidence with a `toolVersion` of `0.2.0.0` still passes `check`, and the recordings still pass `replay`.
7. During a run, a new file in the root `artifacts/` or in a `bin/` or `obj/` that Git does not follow does not stop it. A new file anywhere else does, also in a folder named
   `artifacts` that is not in the root. So does a file that Git follows in `bin/` and is changed, deleted or added to the index during the run, with a clean tree and with one that already had changes in that same file. `workingTreeDirty` is false in the first run of check 2 and true in the second.
8. A source file that changes during the run still stops with 3.
9. A repository without commits stops with 3 and asks for one. `demo` in another repository ends with 2 and names this one.
10. `guard` and `attempt` still refuse a judge checkout with a new file in `bin/` that is not ignored.
11. The README and the landing give the command of the package only once it is published. Until then they say that there is none.
12. The installed `dashboard`, started from a folder inside another repository, passes `scripts/check-dashboard.sh`, lists the run of that repository, opens it and saves an approval in its
    `artifacts/decisions.db`. This check uses a browser. After an edit the approval says that it no longer applies.
13. In that repository, an `appsettings.json` and an `appsettings.Production.json` that are not valid JSON do not stop the dashboard. With valid ones, other addresses, allowed hosts and log levels change
    nothing. Neither does a `wwwroot` with files of the same names.
14. Ctrl+C ends both processes and gives 0. A taken port gives 3 and says so. Without the ASP.NET Core runtime it gives 3 with another message, which names the runtime. An option gives 2.
15. `Web` does not reference the CLI, and the CLI does not reference `Web`, ASP.NET Core or SQLite.
16. The runtime configuration of the tool and of the dashboard allows a later major version.
17. An empty list and a comparison without another run show the `verify` command and not the demo of this repository. An unreadable list shows neither.

## Outside this slice

Publishing the package, another port or several dashboards at once, and the rest of [M5](../../ROADMAP.md#m5-public-release): weak tests, `guard` and `attempt` for other repositories, and the user guide.
