# NuGet tool · Technical contract

**Status.** Accepted by Santiago on 2026-12-26. Third slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-015](../../docs/decisions.md#adr-015--ship-the-cli-and-the-dashboard-as-one-net-tool)
and [ADR-016](../../docs/decisions.md#adr-016--hash-every-file-that-git-does-not-ignore).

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
2. **It needs the .NET 10 SDK or a later one**, as `verify` does. The tool and the dashboard allow a later major version of .NET when 10 is not installed. The dashboard also needs the ASP.NET Core runtime, which comes with the SDK of Microsoft. Some systems install it apart.
3. **Its page** has a description, the license expression `Apache-2.0 AND MIT AND OFL-1.1`, the [landing](../landing/page.md) as its website, the address of this repository, the commit that it was built from, notes of what changed since the version before, which start with the number of theirs and say what each update needs (a new run, `approvedRevision` and `toolRevision`), and a readme of its own. That
   readme says what it is, how to install it, the two files with a complete example, the exit codes and what it does not protect against. Its links are absolute, because
   nuget.org does not follow relative ones.
4. **SQLite is included only for** Windows, macOS and Linux, with glibc and with musl, on x64 and arm64.
5. **The licenses** are files in the package: the one of this repository, and those of the third-party libraries and of the fonts. The code of VerdictTrail is `Apache-2.0`. The others in the expression are of what the dashboard brings, and the
   expression changes if they do.
6. **No path of the computer that built it** is in the files that this repository builds. The native files of SQLite are as their author published them, and have some of theirs.
7. **One version**, in the project of the CLI. The first was `0.3.0-preview.1` and the published one is `0.3.0-preview.3`, so the command to install it needs `--prerelease`. Santiago decides when it stops being a preview.
8. **One portable package.** There is no package for each system. The dashboard is published for the installed runtime, without an executable of its own, and starts from its DLL.

A local tool is the way that the documents teach, because its manifest fixes the version for everyone in a repository.

## The commands

1. **`--version`** prints the version of the package and ends with 0, also outside a repository.
2. **`--help`**, `-h` and `help` print the usage to the standard output and end with 0, also outside a repository. Without a command, or with an unknown one, the
   usage is an error with 2, also outside a repository, where today it is 3. After `--version`, `--help`, `-h` or `help`, anything else is an error with 2, and so is `--help` after a command.
3. **`toolVersion`** in new evidence is the version of the package, such as `0.3.0-preview.1`, without the commit. The commit stays in the assembly, where `attempt` reads it. The version is a text that no rule
   reads, so the `schemaVersion` does not change and old evidence can still be read. If it is stale is for [rule 9](#files-and-the-first-run) to say, and not for this version.
4. **`verify`, `check` and `evaluate`** work in any Git repository with a commit, with every rule of their contracts and under the [limits](#limits).
5. **`dashboard`** opens the review of the repository where it is called, as the [next section](#the-dashboard) says.
6. **`demo`** needs the sample of this repository. In another one it ends with 2 and says so, with the address where the demo is.
7. **`guard`, `attempt`, `stop-hook`, `review-packet`, `review-record` and `replay`** are in the package.
   Only `guard` and `attempt` accept [version 2 approvals](../agent-workflow/portable-judge.md) in other repositories.
   The usage and the readme of the package say which commands work in any repository.

## The dashboard

`verdict-trail dashboard` starts the dashboard for the repository that contains the current folder. When the port is open, and not before, it says which repository it shows and its address, `http://127.0.0.1:5188/`. It is what `dotnet run --project
src/verdict-trail-web` starts today, which still works, with the same [review](../dashboard/run-review.md) and [decisions](../dashboard/decisions.md), except for the texts of rule 6.

1. **Another process.** The CLI starts the published dashboard and waits for it. The CLI does not load ASP.NET Core or SQLite, and the dashboard does not reference the CLI, so
   [ADR-004](../../docs/decisions.md#adr-004--share-repository-access-without-sharing-process-control) stands: it cannot run a suite. This separates dependencies and responsibilities. It is not a security boundary, because both have the permissions of the person.
2. **The same limits.** It only listens on this computer, refuses other hosts and origins, and writes only `artifacts/decisions.db` in that repository.
3. **The repository does not configure it.** Its `appsettings.json`, those for an environment such as `appsettings.Production.json`, and its `wwwroot` are not read. Before this slice the dashboard took its settings and its files from
   the folder where it was started. Now there are two folders: the installed one, for settings and files, and the root of the repository, which the CLI finds and gives to the dashboard. The dashboard does not look for a
   repository around the installed folder.
4. **It takes no options.** Any option is an error with 2. A folder that is not in a Git repository gives 3, as in the other commands.
5. **It ends** with Ctrl+C or SIGTERM, with 0. The CLI passes on the output as it arrives, has no limit of time, waits for the dashboard to end and leaves no process behind and the port free. A page that is open does not delay it: while it ends, it refuses new connections of the pages, which connect again by themselves. If the dashboard ends by itself, the CLI gives 3. If the port is taken or the ASP.NET Core runtime is missing, it ends with 3 and says which.
   When `dotnet verdict-trail` starts it, it also ends when that `dotnet` ends in any way. The one of .NET 11.0.101 ends on SIGTERM without passing it on, and then the exit code is the one of that `dotnet`, 143. With another parent, such as a shell, it goes on when the parent ends.
   The dashboard knows it by its input, which the CLI keeps open. No other process that the tool starts, such as Git, gets that input: each one has its own, already closed. On Windows, Git does not
   answer while another process reads the same one.
6. **Two texts change**, here and in a clone: those of an empty list and of a [comparison](../dashboard/comparison.md) without another run. Today they say to run the demo of this repository. They say
   to run `dotnet verdict-trail verify --criteria <path> --links <path>`, which is how a local tool is called.

## Files and the first run

1. **What the tool writes has to be ignored.** Before running, `verify`, `demo` and `evaluate` ask Git whether it ignores what they and the dashboard write in the root `artifacts` folder. If not, they stop with 3,
   create nothing and name the three lines to add: `/artifacts/`, `bin/` and `obj/`. Nothing in a run then has to be told apart from the code, and evidence, logs and decisions do
   not end in a commit by accident. The slash of the first line matters: without it, Git also hides a folder named `artifacts` inside a project, which is code.
2. **The hash includes every file that Git does not ignore**, wherever it is, followed or new ([ADR-016](../../docs/decisions.md#adr-016--hash-every-file-that-git-does-not-ignore)). Today it leaves out the root
   `artifacts` and any `bin` or `obj`, although Git shows them. So an edit there was not seen by `check`, and an approval still applied. `verify`, `check` and the dashboard use the same definition, and what
   Git ignores is the only thing left out. In `check` and the dashboard, a file that goes away while they read it counts as deleted, also when
   it was there a moment before. A command that runs a suite stops with 3 instead, because its results have to be tied to one state of the code.
3. **The message of a change says what changed.** During a run, `verify` compares the commit, the hash and whether Git shows changes, before and after, as today. If something is different it stops with 3, as today, and
   names up to three paths, and the total when there are more. When one is in a `bin` or `obj`, it names the lines to add. So without those two lines the first run stops. A later one can work, if the build writes the same
   files, and then they are part of its hash.
4. **No links in the folders of the tool.** If `artifacts` or `artifacts/runs` is a symbolic link, also to a folder inside the repository, every command that writes there stops with 3 before writing. Today the run is written where the link leads.
5. **A folder that cannot be written** stops with 3 and names it. `check` needs no permission to write. The dashboard keeps its [states](../dashboard/decisions.md): there, it shows the runs and the history and cannot save a decision. When it cannot read the decisions, it shows the runs and says that the history is not available.
6. **The repository is the one of the folder.** The Git queries of every command that works in any repository, of `demo` and of the dashboard do not inherit the `GIT_` variables, such as `GIT_DIR` and `GIT_INDEX_FILE`. They could point to another repository or list other files.
7. **A repository without commits** stops with 3, and the message asks for a first commit.
8. **No command writes a `.gitignore`.** `verify`, `demo` and `evaluate` write only in `artifacts/runs/`, besides the file of `--summary-file` and what the build and the suite write.
9. **A link is not a file.** The hash marks each symbolic link, so a link and a file whose content is the text of its target are different ([ADR-019](../../docs/decisions.md#adr-019--tell-a-link-from-a-file-in-the-hash)). The hash
   also starts with its own version. Evidence of a run made before this rule is `evidence-stale` in `check` and the dashboard, even without a change, because it could be about either of the two. It can still be read.
10. **What cannot be read exactly is refused.** On Linux and macOS a name and the target of a link are bytes, and reading invalid UTF-8 as text gives another name or another target
    ([ADR-020](../../docs/decisions.md#adr-020--refuse-names-and-targets-that-are-not-valid-utf-8)). `verify`, `check`, `weak-tests` and the last step of `attempt` stop with 3 and name the path, with each invalid byte as `\xff`, when Git shows
    a name that is not valid UTF-8, also of a file deleted without staging it, or a link whose target is not, or a file or link that cannot be read. So they do when a folder above a file that Git shows is such a link, also an ignored one. The dashboard says it
    in its [failure](../dashboard/run-review.md#functional-rules). With `--approval`, a name [blocks](../agent-workflow/approved-checks.md#the-two-copies) with 1 as before, and a target stops with 3, also one of the approved revision, before anything runs.
    An ignored file or link that none of this needs changes nothing. The character U+FFFD is valid. An option whose path goes through such a link is invalid and ends with 2, before anything runs. A file that the tool looks for on its own, such as the suite or the manifest of the tools, is not an option, so it stops with 3. In the dashboard, such a link in one run makes only that run unreadable.
    This is about names that Git gives. It does not look for them in the folders of the tool.

With `--approval`, the lines of rule 1 and the tool manifest have to be in the approved revision. Otherwise they are [changed checks](../agent-workflow/approved-checks.md#what-changed), and that rule does not change.

## Publishing

This slice does **not** publish anything. CI builds the package and tries it, and keeps no key. Publishing on nuget.org cannot be undone: a version can be
hidden, never deleted or replaced. It is a separate step that Santiago approves each time, with the exact version and commit.

On 2026-12-26 nobody had the names `verdict-trail` and `VerdictTrail` on nuget.org. Santiago published the first version, `0.3.0-preview.1`, on
[2026-12-28](../../docs/m3-handoff.md#launch), and on the same day [`0.3.0-preview.2`](../../docs/m3-handoff.md#second-preview)
and [`0.3.0-preview.3`](../../docs/m3-handoff.md#third-preview).

### GitHub Release

For each new version, ask Santiago to approve the NuGet publication and the GitHub Release together for the same version and commit.

1. Once Santiago uploads the package and it is available on nuget.org, download `verdict-trail.<version>.nupkg` from there.
   Check that the package ID, version and repository commit in its `.nuspec` match the approved release. Stop on a mismatch.
2. Prepare the GitHub Release with tag `v<version>` at that commit. If the tag already exists, verify its commit and stop if it differs.
   Mark versions with a prerelease suffix as pre-releases and stable versions as regular releases.
3. Attach the downloaded `.nupkg` unchanged before publishing the release. NuGet adds its signature, so a local build has a different SHA-256.
4. Verify the public release, its pre-release status and the tag's commit. Download the public asset and compare its SHA-256 with
   the download from nuget.org. Report both links once the hashes match. If a check fails, report what remains open.

## Limits

- **An installed tool is not a frozen one.** An agent that can edit the manifest can change its version, or run something else with that name. As with any other
  instruction, run `check` yourself, with your own copy of the tool.
- **One dashboard at a time**, because the port is fixed. Another repository has to wait until it ends.
- **Decisions stay on this computer.** `artifacts/decisions.db` is not shared, and nobody signs a decision, as today.
- **The expected and the observed value** still need tests that write `observations.jsonl`.
- **A repository that does not ignore what it builds** stops with 3 when the build changes those files, and its evidence is stale after the next build that does.
- **Two moments are compared, not everything between them.** A file that is changed and restored during the run is not seen. Neither is a file that Git ignores and nobody added, nor a change in the permission to execute.
- **Any change in the repository during a run stops it**, also one in another project of the same repository.
- **The SDK is the one of the root.** `verify` runs `dotnet` there, whatever `global.json` the current folder has.
- **`--approval` needs the approved commit** in the clone. A CI checkout with a depth of 1 does not have it. A `NuGet.config` above the repository does not reach its copies.
- **A later major version of .NET is allowed but not checked.** Neither is a global installation.
- **Windows is checked less.** CI installs the package there, runs its tests and opens the dashboard in a browser. The end with Ctrl+C was tried by hand on Windows 11. The end when a parent process is killed was not.

## Acceptance checks

Tests cite the number, such as `NuGet tool 3`. Checks 1 to 4, 12 to 14 and 20 use the real package, installed from a folder in a new temporary repository with its own
tool manifest. They install it from that folder only, with an empty package cache of their own, and compare the installed files with those of the
package that was just built. The packages of the suite come from nuget.org, apart.

1. The installed tool gives `verify` ready for review, `check` ready and `check` with `evidence-stale` after an edit, in a repository with an NUnit suite.
2. In the same repository without a `.gitignore`, `verify`, `evaluate` and `verify --approval` stop with 3 before running, name the three lines and create nothing. With those lines, the first run and the second work, and so does `--approval` when they and
   the manifest are in the approved revision. With `/artifacts/` and without the other two, the first run stops with 3 and names a file in `bin` or `obj`.
3. A broken requirement in that repository gives 1 with `criterion-failed`.
4. The package has only the files of [The package](#the-package), its readme and its license, the metadata of rule 3, SQLite only for the systems of rule 4, the licenses of rule 5 and, in the files that this repository builds, no local path. It has no executable for one system. The links of its readme are absolute.
5. `--version` and `--help` end with 0 outside a repository. No command, an unknown one and an extra argument end with 2, inside and outside.
6. New evidence of `verify`, with and without `--approval`, has the version that `--version` prints. `check` accepts any text there, such as `0.2.0.0`, and can still read the evidence that this version made, which is stale by rule 9. The
   recordings still pass `replay`.
7. During a run, these stop it, with a clean tree and with one that already had changes: a file in `bin/`, `obj/` or a folder named `artifacts` that is not in the root, which Git does not ignore and which is new, changed or deleted. So does a change in a
   file that was already new before the run, and one that Git follows. The message names it.
8. A source file that changes during the run still stops with 3.
9. A repository without commits stops with 3 and asks for one. `demo` in another repository ends with 2 and names this one.
10. `guard` and `attempt` still refuse a judge checkout with a new file in `bin/` that is not ignored.
11. The README, the user guide and the landing give the command of the package only once it is published. It is since 2026-12-28, so they give the two commands of its readme and do not say that there is no package.
12. The installed `dashboard`, started from a folder inside another repository, passes `scripts/check-dashboard.sh`, lists the run of that repository, opens it and saves an approval in its
    `artifacts/decisions.db`. This check uses a browser. After an edit the approval says that it no longer applies.
13. In that repository, in its root and in the folder where the dashboard is started, an `appsettings.json` and an `appsettings.Production.json` that are not valid JSON do not stop the dashboard. With valid ones, other addresses, allowed hosts and log levels change
    nothing. Neither does a `wwwroot` with files of the same names. The dashboard of a clone gives the same.
14. Ctrl+C and SIGTERM end both processes, also through `dotnet verdict-trail`, give 0, or 143 as rule 5 says, and leave the port free. With a page open they take less than 5 seconds. So does killing that `dotnet`. The end of a shell that started it does not end it. A dashboard that ends by itself gives 3. A taken port gives 3 and says so. Without the ASP.NET Core runtime it gives 3 with another message, which names the runtime. An option gives 2.
15. `Web` does not reference the CLI, and the CLI does not reference `Web`, ASP.NET Core or SQLite.
16. The runtime configuration of the tool and of the dashboard allows a later major version.
17. After a run and an approval, these give `evidence-stale` in `check` and in the dashboard, and the approval no longer applies: an edit in a file that Git follows in `bin/`, `obj/` or the root `artifacts/`, and a new file, or an edit in one, in a nested `bin/` that Git does not
    ignore. A file that Git ignores changes nothing. The hash of this repository does not change with the new rule, and the recordings still pass `replay`.
18. With `artifacts` or `artifacts/runs` as a link, to a folder outside and to one inside the repository, `verify`, with and without `--approval`, `demo` and `evaluate` stop with 3 and that folder does not change. With a folder that cannot be written they stop with 3 and
    name it, `check` works, and the dashboard shows the runs and the history and says that a decision was not saved. With a file of the decisions that cannot be read, it shows the runs and says that the history is not available.
19. With `GIT_DIR` and `GIT_INDEX_FILE` pointing somewhere else, `verify`, `check`, `evaluate`, `demo` and the dashboard give the same as without them.
20. The dashboard uses, and says, the repository of the current folder also when the installed folder is inside another one.
21. An empty list and a comparison without another run show the `verify` command and not the demo of this repository. An unreadable list shows neither.
22. With the input of the command open and nothing in it, a program that reads its own input, such as a Git that waits for it to end, does not wait. The installed dashboard lists the runs on Windows, in a browser.
23. A file that is written and deleted without pause while the tool reads never ends in an error: it has its content or it is not there. This covers `check`, the dashboard and the files that the evidence names.
    Reading a file in `src/` goes through one place, except where the caller handles the error.
24. `verify`, with and without `--approval`, `attempt` and `weak-tests` stop with 3 and name the file when one was there and goes away before they read it. This covers the hash of the code, its comparison and its copies, the
    `global.json` that chooses how the suite runs, the assembly of the suite and its reports. `verify --approval` and `weak-tests` read the code twice, for the hash and to compare and copy it. They also stop when both do not
    see the same files with the same content, and when a file or a link goes away before its copy. The reading that stops leaves no evidence. `attempt` keeps the evidence that an earlier step saved, and its result is still
    `stopped`. A file that is not there the first time that a reading asks for it is deleted, as always. The last step of `attempt` stops
    too, but names only a file that goes away while the hash is read. The criteria and the links are read before anything runs, and end with 2 when they are not there. When the tool manifest of `weak-tests` goes away, it ends with 3.
25. In the message of a change, a quotation mark in the name of a file is escaped, so one name never looks like two.
26. After a run, a link is replaced by a file whose content is the text of its target, or the other way round. `check` ends with 1 and `evidence-stale`. If it happens between the two readings of a run, it stops with 3 and names the file.
27. Evidence with the hash of the version before rule 9 gives `evidence-stale`, also when nothing changed and when the repository has no links.
28. With a name that is not valid UTF-8, new or tracked, also next to the file whose name has U+FFFD in its place, `verify`, `check` and `weak-tests` stop with 3 and print the bytes, and nothing runs. An ignored one changes nothing. With `--approval` it blocks with 1.
29. With a link whose target is not valid UTF-8, also when the invalid byte is the last one of a long target, the same commands and `verify --approval` stop with 3 and name the link. So they do when the link is an ignored folder above a tracked file, and when only the
    approved revision has it. A target with U+FFFD, a broken link with a valid target and an ignored link that is above nothing work as any other. A tracked path in a folder that the person may not open stops with 3 too, and is not called a link. So does a file without permission to read it: one that Git shows, the criteria, the links, the report or the evidence, also when an option names it or its folder is closed, and the message has its path. The compiled suite and the `global.json` that applies stop with 3 too, with their name. On Windows, a closed folder gives the same failure when the code is read.
30. Each option of the help that takes a path ends with 2 when the path goes through such a link, and nothing runs. `stop-hook` says it in its answer. So does an `--approval` when a file with U+FFFD in its place has a valid approval. `--summary-file` is checked where it is written, also when it has `..` after a link.
31. The dashboard names the whole path of rule 10, however long, without its target. When the link is in one run, the others are still shown, and that one has the whole path too. A decision is not saved while the code cannot be read.

## Outside this slice

Publishing the package, which is a [separate step](#publishing), and another port or several dashboards at once. [Weak tests](weak-tests.md), and [`guard` and `attempt` for other repositories](../agent-workflow/portable-judge.md) have their own contracts, and the [user guide](../../docs/user-guide.md) is apart.
