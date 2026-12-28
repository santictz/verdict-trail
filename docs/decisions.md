# Architecture decision records

These records describe decisions made since M2. Each one points to the code and tests that define the
behavior, or to its contract while the implementation is pending.

## ADR-001 · Keep verdicts independent of the test runner

**Status** — Accepted

**Context.** The demo evaluates the same passing report twice. Changing only the mapping
for AC-01 must be enough to explain why the decision changes. Running the suite again would
introduce another variable.

**Decision.** The CLI runs the suite and captures its results, with file and Git access from
Workspace (ADR-004). It supplies the inputs to Core, which evaluates criteria and applies the
review policy. Core uses the base class library and has no dependency on the reservations API.

**Trade-off.** Keeping evaluation inside the command handler would require less plumbing.
The split lets tests exercise the policy without starting a process. It also means the CLI
must capture inputs explicitly, including the test process exit code. A passing report
alone cannot tell Core whether the process exited successfully.

[Demo replay](../src/verdict-trail-cli/DemoCommand.cs) ·
[Decision policy](../src/verdict-trail-core/DecisionPolicy.cs) ·
[Dependency test](../tests/verdict-trail-core-tests/ArchitectureTests.cs) ·
[Policy tests](../tests/verdict-trail-core-tests/DecisionPolicyTests.cs)

## ADR-002 · Require explicit links for every expected test case

**Status** — Accepted

**Context.** AC-04 covers invalid reservation intervals. A theory checks both an end time
equal to the start and an end time before the start. If one case disappears, every result
in the report can still be green.

**Decision.** List the expected cases in the mapping. Match each case by its reported
identifier and parent method. A failed linked test takes precedence. Otherwise, apply
these rules to the criterion.

| Observed results | Verdict | Reviewer action |
| --- | --- | --- |
| All expected cases passed and no extra case ran | `Passed` | Inspect the assertions |
| No link, or a linked case is missing or skipped | `Unverified` | Check the mapping and test discovery |
| An unlisted case ran for the linked theory | `Unverified` | Review the extra case before updating the mapping |

An unlisted case also adds `criterion-ambiguous:<id>` to the run, even when a linked
failure already blocks review.

**Trade-off.** Linking only the method would make renaming cases cheaper. Explicit case
names expose changes in coverage, at the cost of maintaining the mapping when display
names change. A human still has to decide whether the tests cover the intended behavior.

[AC-04 mapping](../specs/reservations/links.json) ·
[Evaluator](../src/verdict-trail-core/CriterionEvaluator.cs) ·
[Case matching tests](../tests/verdict-trail-core-tests/ParameterizedLinkTests.cs)

## ADR-003 · Bind review evidence to working tree content

**Status** — Accepted. [ADR-016](#adr-016--hash-every-file-that-git-does-not-ignore) changes which files it hashes, and [ADR-019](#adr-019--tell-a-link-from-a-file-in-the-hash) how

**Context.** A developer runs `verify`, edits a file and stays on the same commit.
A commit-only check would accept the old result. Committing the exact files just tested
creates the opposite problem: the commit changes while the content stays identical.

**Decision.** Record the commit for reference and compare content hashes for freshness.
The CLI snapshots the tree before and after the suite runs. Later, `check` compares the
saved evidence with the files on disk.

| Change since verification | Effect on review |
| --- | --- |
| Commit the same content | The previous decision stands |
| Edit the tree, criteria or mapping | `evidence-stale` blocks review |
| Alter the TRX report | `evidence-tampered-or-corrupt` blocks review |
| Supply an imported report without a bound run | `evidence-not-bound-to-code` blocks review |

**Trade-off.** Hashing the tree catches uncommitted edits, including non-ignored untracked
files. Even a documentation edit can require a fresh run. Ignored inputs and installed tools
can still affect execution. The evidence is unsigned, so these checks cannot establish who
produced it or rule out deliberate forgery.

[Tree hash rules](../README.md#how-a-run-is-tied-to-the-code) ·
[Snapshot](../src/verdict-trail-workspace/CodeState.cs) ·
[Evidence checks](../src/verdict-trail-core/EvidenceCheck.cs) ·
[Replay tests](../tests/verdict-trail-cli-tests/CheckCommandTests.cs)

## ADR-004 · Share repository access without sharing process control

**Status** — Accepted

**Context.** The M3 dashboard must tell whether evidence is still current. That needs the same
file access, tree hash and recomputation as `check`, which lived inside the CLI. The dashboard
must not run suites or accept commands.

**Decision.** Move that code to `VerdictTrail.Workspace`, used by both hosts. Code that starts
processes is internal and visible only to the CLI and its tests. Other hosts can ask for a check,
which runs three fixed, read-only Git queries.

**Trade-off.** One more project. Copying the code would let `check` and the dashboard disagree
about the same evidence. Referencing the CLI would put suite execution within the dashboard's reach.

[Evidence checker](../src/verdict-trail-workspace/EvidenceChecker.cs) ·
[Boundary tests](../tests/verdict-trail-cli-tests/ArchitectureTests.cs)

## ADR-005 · Refuse a nested checkout instead of hashing it

**Status** — Accepted, 2026-12-20

**Context.** Git lists a worktree or clone inside the tree as one folder, without its files. `check`
stops there and names it. The hash contract never said what that folder should contribute.
Its content can matter: the SDK compiles any `.cs` file below a project folder, including
those of a nested repository.

**Decision.** Keep refusing. A nested checkout contributes nothing, because no hash is produced
while one is in the tree. The way out is to move it or list it in `.gitignore`. That file is hashed,
so leaving the folder out is a visible change that makes earlier evidence stale.

| Alternative | Result in a disposable repository |
| --- | --- |
| Leave it out, as Git does | A type from the nested checkout was compiled into the outer assembly. Editing it would never make evidence stale |
| Hash its `HEAD` and status | Two different edits to one file gave the same value. Committing the same bytes changed it, which contradicts ADR-003 |
| Hash its files | Needs Git queries inside it, under its own configuration. Its `core.fsmonitor` program ran during `ls-files`; the three queries at the root did not start it |

**Trade-off.** A harmless worktree blocks `check` until someone moves or ignores it. Once ignored,
its edits are invisible, like those of any ignored file. An entry in `.git/info/exclude` or in a global
ignore file has the same effect and leaves no trace in the hash. Hash values do not change, so
existing evidence stays valid and `schemaVersion` stays at 2.

[Snapshot](../src/verdict-trail-workspace/CodeState.cs) ·
[Nested checkout tests](../tests/verdict-trail-cli-tests/CodeStateTests.cs) ·
[Run review 16](../specs/dashboard/run-review.md#acceptance-checks)

## ADR-006 · Let the dashboard record human decisions, and nothing else

**Status** — Accepted, 2026-12-20. Extends ADR-004. The run page records decisions

**Context.** ADR-004 gives the dashboard a check and no control over processes. The first slice is read
only. Step 5 of the M3 walkthrough needs a person to approve a run and later see why that approval
stopped applying. Santiago already chose the storage: an insert-only SQLite table, through Dapper, in
`artifacts/decisions.db`.

**Decision.** Allow one write: inserting a row in that database. Everything else in ADR-004 stands.
The dashboard starts no suite, runs only the three fixed Git queries and never writes evidence,
mappings or code.

- The store lives in `VerdictTrail.Web`. Core stays pure and Workspace keeps its dependencies.
- A row belongs to one evidence file, by SHA-256. It never carries over to another file, even for the same code.
- Whether an approval applies is worked out on each load from the current check. It is never stored.
  When the code changes, the row stays and the screen says why it no longer applies.
- An approval is checked against a fresh snapshot before it is inserted. A human decision never
  changes the tool's own decision or its reasons.
- `/_blazor` refuses a foreign `Origin` on every transport. Before that check the WebSocket handshake
  returned 101, because host filtering does not cover this case.

**Trade-off.** The dashboard stops being read only, so a defect in it can now leave a false record.
Keeping decisions in the CLI would avoid that, but the reviewer would leave the evidence to type a hash.
Triggers stop updates and deletes made through SQL. They do not stop someone who can edit the
file, and deleting `artifacts/` deletes the history. Rows are unsigned and the dashboard has no login,
so a row proves that someone on this computer decided, not who.

[Decision contract](../specs/dashboard/decisions.md)

## ADR-007 · Judge the agent from the approved revision

**Status** — Accepted, 2026-12-24

**Context.** The verifier runs from the same checkout that the agent edits. Changing one line of the decision policy gave
`READY FOR REVIEW` with AC-01 failed. CI does not prevent it either: a pull request can change the workflow and
the script that the required job runs.

**Decision.** A person approves one revision and the paths that the agent may change. A verifier built from that
revision, in a checkout outside the agent's, compares the candidate commit before anything else runs. It reads that
commit from a Git bundle and never opens the agent's repository, whose configuration can name programs to run. A change
outside the scope pauses the workflow until a person approves a new revision. The work has to start from the approved
revision, and a tracked list names the folders that no approval can open.

| Alternative | Why not |
| --- | --- |
| List the protected paths | A forgotten path is open. A new `Directory.Build.targets` can change the tests from a folder that nobody listed |
| Compare tree hashes | A hash shows that something changed, not what, nor that a person agreed |
| Rely on CI alone | The candidate supplies its own workflow and scripts |
| Fetch from the agent's repository | Git refuses it when another user owns it, which is the best way to keep the agent out of the judge. Declaring it safe turns that protection off |

**Trade-off.** A legitimate change to a test or a project file always stops for a person. Each approval needs a new
checkout and build, and each attempt needs an export. The tool cannot stop an agent that can write to the judge
checkout, so that protection depends on the environment.

[Contract](../specs/agent-workflow/frozen-checks.md) ·
[Rules](../src/verdict-trail-core/AgentScope.cs) ·
[Git commands](../src/verdict-trail-cli/CandidateRepository.cs) ·
[Tests](../tests/verdict-trail-cli-tests/GuardCommandTests.cs) ·
[Verification plan](m4-verification.md)

## ADR-008 · Verify each attempt in its own checkout

**Status** — Accepted, 2026-12-24

**Context.** `guard` accepts a commit, but `verify` runs on whatever is in a folder. Someone has to make sure by hand that
both are the same, that the folder is clean and that the verifier is the approved one. A build also reads files from the
folders above it: one of them ran a command in a clean clone, without a trace in its tree hash.

**Decision.** One command compares the commit, creates a new checkout from the same objects, verifies it with the
judge's verifier and then runs the shared checks. Each attempt keeps its checkout and a record, also when it fails.

| Alternative | Why not |
| --- | --- |
| Run `guard` and then `verify` by hand or from a script | Two steps can see two different commits, and an interrupted one leaves nothing |
| Only run `scripts/check.sh` in the checkout | It runs a verifier from a folder that the candidate's code can write to while the tests run |
| Only run `verify` | It leaves out the build of the whole solution, the other tests and the demo, which the plan requires |
| Use one checkout and clean it each time | Ignored files survive, and the previous attempt is lost |

**Trade-off.** Each attempt takes a full build, a second run of the suite and more disk. The candidate's code still runs
with the user's permissions and can forge its own report, so a person has to read the diff.

[Contract](../specs/agent-workflow/attempts.md) ·
[Steps](../src/verdict-trail-cli/Attempt.cs) ·
[Record](../src/verdict-trail-core/AttemptRecord.cs) ·
[Tests](../tests/verdict-trail-cli-tests/AttemptCommandTests.cs) ·
[Verification plan](m4-verification.md)

## ADR-009 · Count corrections in the records, not in the agent

**Status** — Accepted, 2026-12-24

**Context.** The plan gives an agent two rounds to correct its work, with or without a Claude Code hook. The hook has a
limit of its own, but it starts again each time the agent calls a tool. An agent that keeps its own count can lose it.

**Decision.** `attempt` counts the verdicts of the same approval, blocked or ready, and stops for a person after the third.
The corrections that a reviewer asks for use the same count. The hook is a thin command that reads the bundle that the
agent leaves, runs an attempt and translates the outcome. Only a blocked attempt with corrections left makes the agent
continue. Everything else, failures included, lets it stop, because stopping approves nothing. The count protects against
mistakes. It does not protect against code that deletes records on purpose.

| Alternative | Why not |
| --- | --- |
| Use `attempt` itself as the hook | Its exit code 2 means an invalid option, and to Claude Code it means "continue" |
| Count in the hook, or trust the limit of Claude Code | An orchestrator without hooks would have another count, and that limit starts again |
| Let the hook export the commit from the agent's repository | It runs outside the sandbox, and the agent's Git configuration can name programs to run |
| Track `.claude/settings.json` with the hook | It would apply to every session in this repository, and the agent can edit it |

**Trade-off.** The agent has to export its own bundle, and if it forgets, nothing is verified. The hook also runs the
candidate's code before a person reads it, so it needs an environment that can be thrown away. A ready attempt that the
review rejects uses the same limit, so a late review can leave no correction.

[Contract](../specs/agent-workflow/corrections.md) ·
[Verification plan](m4-verification.md)

## ADR-010 · Publish the review verdict as a commit status

**Status** — Accepted, 2026-12-24

**Context.** A verdict covers one commit, but only the instructions said so. Several pull requests were merged with a last
version that had no clean review. The same kind of error appeared more than once, so it needs a control.

**Decision.** A workflow reads the verdicts in the comments and publishes `review-verdict` on the last commit. It runs from
`main`, reads only the owner's comments and never runs the code of the pull request. Santiago can accept the risk of one
commit with a comment in the same form. He chose it over a label on 2026-12-24.

| Alternative | Why not |
| --- | --- |
| A step in the CI of the pull request | It runs before the review exists, does not run again with a comment, and the pull request can edit it |
| GitHub's required approvals | The reviews are published with the owner's account, which cannot approve its own pull requests |
| A label to accept a risk | It belongs to the pull request, not to a commit, and an old one can come back into force |
| Ask the reviewer to check it | The error happens after the review, when a new commit arrives |

**Trade-off.** It stops an oversight, not an agent that writes a false verdict with the owner's account. A status stays
until another one replaces it, so a `FAIL` that GitHub does not process leaves an earlier `PASS` on that same commit. Santiago accepted
that limit. Each review has to be published as a comment, and a change in `specs/` or in the instructions needs another
round.

[Contract](../specs/agent-workflow/review-verdict.md) ·
[Script](../scripts/review-verdict.mjs) ·
[Tests of the rules](../scripts/review-verdict.test.mjs) ·
[Tests of the workflow](../scripts/review-verdict.flow.test.mjs)

## ADR-011 · Hand the reviewer a file and record only its verdict

**Status** — Accepted, 2026-12-24

**Context.** Tests cannot prove that the agent did not deceive them, so someone has to read the change. An ordinary diff can
hide code: a null byte makes Git show a whole file as binary, and some characters end a comment without a visible line.
The reviewer can be a model of any provider or a person, and what it answers is only text.

**Decision.** One command writes a packet with the rules, the criteria, the complete change and the evidence of an attempt,
with every character outside printable ASCII written as its number. Another one saves the answer and its verdict beside the
attempt, after checking that it names the same commit. The tool never starts the reviewer. Each attempt gets one review,
and it changes neither the decision of the tool nor the record of the attempt.

| Alternative | Why not |
| --- | --- |
| Start the reviewer from the tool | It ties the tool to a provider, its account and its network, and the permissions of the reviewer would still depend on the environment |
| Give the reviewer read access to a checkout | It can read less than it should without anyone knowing, and it follows the files and settings that it finds there |
| Refuse the special characters in `guard` | A legitimate string in another language would need a person. Showing them is enough for whoever reads the packet |
| Add the review to `attempt.json` | The verdict of the tool would change after the fact, and a retry could replace it |

**Trade-off.** The tool cannot prove who reviewed, with which permissions, or that the answer was not edited. A long change
gives a long packet, and it can be too long for a model. Text in other languages is hard to read in it. A person has to
carry two files.

[Contract](../specs/agent-workflow/reviews.md) ·
[Verification plan](m4-verification.md)

## ADR-012 · Record the files, and check them again at playback

**Status** — Accepted, 2026-12-24

**Context.** M4 ends with a real session that anyone can see without an agent, an account or a network. A video or a
transcript would show it, but nobody could tell if what it says follows from what happened. The records and the evidence of
the session already have what is needed, and `check` cannot use them later because it compares with the current code.

**Decision.** The recording is the files that the tool wrote, unchanged, in `recordings/`, with one list of events and
hashes. `replay` evaluates the evidence again from its test report, checks that every record agrees with the others, and only
then prints the session. The results come from those records, not from a copy of the console, and what cannot be checked says
so. Every line says that it is recorded. It starts nothing and decides nothing.

| Alternative | Why not |
| --- | --- |
| A video or a terminal recording | It cannot be checked, searched or compared, and it looks the same if it is invented |
| Run the session again with a stand-in for the agent | It would be a simulation, and the plan asks for a real session |
| Show it in the dashboard | Its runs could be taken for current ones. It can come later, once the files exist |
| Clean the private details from the files | The hashes of the records would no longer match. Recording in a neutral place avoids it |

**Trade-off.** The hashes find mistakes, not a forgery, and who took part is only a statement. The files add weight to the
repository and must keep a format that later versions can read. Recording again costs a whole session.

[Contract](../specs/agent-workflow/recorded-session.md) ·
[Verification plan](m4-verification.md)

## ADR-013 · Run the approved tests again on the new code

**Status** — Accepted, 2026-12-25

**Context.** `verify` uses the tests that it finds. With a defect in the API and its tests edited to expect it, it says `READY FOR
REVIEW`. One new file in the test project gets the same result without touching any approved test. `guard` stops both, but it needs a
separate clone and a bundle, so whoever only uses `verify` has no protection.

**Decision.** With the approval file of ADR-007, `verify` compares every file outside the code with the approved revision. Then it runs two
copies: one with the files that Git shows, and one with the approved checks and the same code. It is ready only if both runs are. A changed check blocks until a person
approves a new revision, and so does any other new file, because the copy would not have the same code. Only a new test in the folder of
the suite is listed without blocking.

| Alternative | Why not |
| --- | --- |
| Only report which tests changed | It does not say if the change hides a defect, and a new file can change the result too |
| Only run the approved tests | A test could be weakened without anyone noticing, and it would be in the next approved revision |
| Run the current suite in the repository, as without an approval | An ignored file, such as a `.csproj.user`, can change that build and hide a defect. No list of the files that a build reads is complete |
| Copy only the test project from the approved revision | A `Directory.Build.targets` in another folder still changes the run |
| Block every new file, as `guard` does | Each new test would need an approval. In `guard` it is right, because there is only one run |
| Let every new file pass, because the copy leaves it out | A new `Directory.Build.targets` can put a defect in the real build, and the copy would never see it |
| Compare with `main` | The agent can move a local branch. A full SHA in a file of the person names the content |
| Ask a model if the change is legitimate | The verdict would no longer be deterministic |

**Trade-off.** The suite is built from nothing and run twice, and a suite that needs ignored files cannot use this. A legitimate change to a test stops for a person, and so does a refactor that the
approved tests cannot compile with. It runs in the agent's folder, so it protects against a wrong or careless change, not against an
agent that edits the approval or the tool. For that, `guard` and `attempt` are still needed.

[Contract](../specs/agent-workflow/approved-checks.md)

## ADR-014 · Ask each suite for a TRX report in its own platform

**Status** — Accepted, 2026-12-26

**Context.** `verify` passed an option that only xUnit v3 on Microsoft.Testing.Platform has. The reader of TRX reports already understands
those of NUnit, MSTest, xUnit v2 and TUnit, but only xUnit writes the class in the name of a test, so two tests can have the same name.

**Decision.** `verify` builds the suite, reads in `global.json` which platform `dotnet test` uses, and looks in the built folder for the
extension that writes the report. Core puts the class in front of a name that does not have it. A link is `Namespace.Class.Method` in every framework.

| Alternative | Why not |
| --- | --- |
| An option or a file that names the framework | One more thing to get wrong, and what was built already says it |
| Try one option and then the other | A suite would run twice, and an error in the tests could look like a wrong option |
| Read the packages of the project | They can come from another package or from a shared file. The built folder has what is really used |
| Start the suite without `dotnet test` | Only Testing.Platform allows it. VSTest needs its own host, so there would be two ways to run |
| An adapter for each framework | All of them already write TRX. There is nothing else to adapt |
| Link by class and method in separate fields | Every links file would need a new version for the same information |

**Trade-off.** NUnit on VSTest does not say which method a chosen name belongs to, so a new case with one can go unnoticed. NUnit on Testing.Platform
needs one more package. A suite with several target frameworks stops, because one report would replace the
other. The text of a case is still the one of each framework, so moving a suite to another one means changing those links.

[Contract](../specs/verify/test-frameworks.md)

## ADR-015 · Ship the CLI and the dashboard as one .NET tool

**Status** — Accepted, 2026-12-26

**Context.** VerdictTrail only runs from a clone of its repository. To use it elsewhere, a person has to write the path to that clone in the instructions of
the agent. The evidence has a version, but it is the same `0.2.0.0` in clones with different code, and a preview could not be told apart from a final version.

**Decision.** Publish one package, `verdict-trail`, that installs the CLI with `dotnet tool install`. The documents teach the local tool. Its version is the one that the
evidence records. The package also has the published dashboard, which `verdict-trail dashboard` starts as another process. Santiago chose to include it on 2026-12-26.

| Alternative | Why not |
| --- | --- |
| A library that the tests reference | The verifier would be inside the code that it judges, and each framework would need its own |
| An MSBuild task | It would run in the build that the agent controls, and only when someone builds |
| One package for each command | More versions to keep equal, for commands that share almost all of their code |
| A single executable for each system | One download for each system, and the .NET SDK is needed anyway to run the suite |
| Leave the dashboard out | Whoever installs the tool could verify a change, but not record a decision without a clone of this repository |
| The dashboard in a second package | Possible, because the evidence has a version, but two installations to keep compatible. Today both change together |
| Two commands in one package | No process to watch, but one more public name, and a tool with two commands has to be proven to install locally and globally |
| One package for each system | Smaller downloads, but several packages to publish together |
| The dashboard inside the process of the CLI | The CLI would depend on ASP.NET Core and SQLite, and the code that starts suites would be next to the page, which ADR-004 avoids |

**Trade-off.** The package is much larger, and it has third-party libraries that need updates. Some commands of the package only work in this repository until their own slice. A published
version cannot be replaced.

[Contract](../specs/verify/nuget-tool.md)

## ADR-016 · Hash every file that Git does not ignore

**Status** — Accepted, 2026-12-26. Changes ADR-003. [ADR-019](#adr-019--tell-a-link-from-a-file-in-the-hash) changes the format of the hash

**Context.** The hash of ADR-003 leaves out the root `artifacts` folder and any `bin` or `obj`, because a build writes there. It also left out files
that Git shows in them. Tried on 2026-12-26: a source file followed in `bin/` was edited after a run, and `check` still said ready for review. An approval would still apply. In another repository nobody
knows what those folders have.

**Decision.** The hash includes every file that Git lists, followed or new, wherever it is. What Git ignores is the only thing left out. The tool asks for its own folder to be ignored before it runs, and says which
lines to add for the build. The format of each line of the hash does not change.

| Alternative | Why not |
| --- | --- |
| Include only the files that Git follows there | A new source file in a nested `bin` is compiled, and could be added after an approval |
| Compare those files only during a run | `verify` and `check` would not agree on what the code is, and an edit after the run would go unnoticed |
| Tell what a build writes from what is code | It depends on each project. The `.gitignore` already says it |
| Record also the permission to execute | Every hash would change, and it does not alter what .NET compiles |
| A new version of the evidence | Its fields and format are the same, and an old hash can still be compared |

**Trade-off.** A repository has to ignore what it builds, or its runs stop and its evidence does not last. Old evidence of a repository where Git shows files in those folders becomes `evidence-stale` and has to be
made again. It never becomes ready by this change. This repository ignores them and follows none, so its evidence and its recordings keep their hash. A pattern that ignores too much still hides code, as before.

[Contract](../specs/verify/nuget-tool.md#files-and-the-first-run)

## ADR-017 · Measure weak tests with Stryker.NET, and do not block with them

**Status** — Accepted, 2026-12-26

**Context.** `--approval` keeps the approved tests, also the ones that would not notice a defect. Tried on 2026-12-26: with the test of AC-01 five minutes away from the
boundary, everything passes with the defect of our demo. The way to know it is to put faults in the code and see which tests fail.

**Decision.** A command apart, `weak-tests`, runs Stryker.NET on a copy, only with the linked tests, and turns its report into criteria: which faults nobody notices, which
criteria notice none, and which ones notice only what all the others notice. It does not change the decision of `verify` or its evidence. Stryker is a local tool of the repository and not part of our package.

| Alternative | Why not |
| --- | --- |
| An engine of our own | Changing C# so that it still compiles, and running only the tests that reach each change, is most of the work of Stryker, which is maintained and has the Apache 2.0 license |
| Stryker inside our package | A larger package with its own updates. The person could not choose its version |
| Only explain how to use Stryker | Its score is for the whole suite. It does not know the criteria, and unit tests that no criterion links hide what the criteria miss |
| Block in `verify` when a fault goes unnoticed | The sample of this repository has some that do not matter, one changed between two equal runs, and the decision has to be the same every time |
| Block below a score | A number to negotiate that does not say what is missing |
| Measure the coverage of lines | A test without any check covers the same lines |
| Ask a model if a test is weak | It can help a person, but nothing runs to support its answer |

**Trade-off.** One more tool to install, whose runner for Microsoft.Testing.Platform is in preview and can be wrong when the code keeps values in static fields, and a run that is much longer than `verify`. A person has to read the faults,
and some do not matter. Nothing forces anyone to run it.

[Contract](../specs/verify/weak-tests.md)

## ADR-018 · Approve the application and the verifier separately

**Status** — Accepted, 2026-12-27

**Context.** A package built from VerdictTrail cannot carry the commit of another repository.
The same-commit rule of ADR-008 prevents an installed verifier from judging that application.

**Decision.** A person pins both source commits, the scope, criteria, links and shared checks in a
version 2 approval. The installed verifier checks its embedded revision, reads the approved tree and
builds the linked project in the candidate checkout. It compares the script there with the approved
bytes before running it. A script that finds the repository from its own path must see the candidate.
Record both commits and the script hash. Keep version 1 for the original workflow.

**Trade-off.** The person trusts the installation and supplies the additional checks. A commit
identifier cannot authenticate a package. A hostile build still needs isolation. The automatic review
and replay formats remain limited to version 1.

[Contract](../specs/agent-workflow/portable-judge.md)

## ADR-019 · Tell a link from a file in the hash

**Status** — Accepted, 2026-12-28. Changes ADR-003 and ADR-016

**Context.** In the hash, a symbolic link was the hash of its target path. A file whose content is that text had the same line. Reproduced on macOS: an approved source file was replaced by
such a link to other code, and `check` still said ready for review. An approval would still apply.

**Decision.** The line of a link has a mark that no line of a file can have. The hash starts with a line that has its version. So every hash changes once, and all the earlier evidence of a run becomes `evidence-stale`. Imported evidence stays `evidence-not-bound-to-code`. The
fields of the evidence do not change, so its `schemaVersion` does not either, and old evidence can still be read.

| Alternative | Why not |
| --- | --- |
| Only the mark, so that repositories without links keep their hash | Old evidence of a link would be equal to the new hash of a file with that text. Nothing in the evidence says which of the two it was |
| Accept the old hash as well as the new one | It keeps the defect |
| A field in the evidence with the version of the hash | It needs a new `schemaVersion`, and gives the same result |
| Add the mode of Git, with the permission to execute | ADR-016 left that permission out, and its reason has not changed |

**Trade-off.** Each repository has to run `verify` and approve again once. Where Git writes links as files, as with `core.symlinks=false` on Windows, evidence does not pass from one computer to the other when the repository
has links. The mark does not say if a link of Windows is to a file or to a folder. Names and targets that are not valid UTF-8 are for [ADR-020](#adr-020--refuse-names-and-targets-that-are-not-valid-utf-8).

[Contract](../specs/verify/nuget-tool.md#files-and-the-first-run) ·
[Tree hash rules](../README.md#how-a-run-is-tied-to-the-code) ·
[Snapshot](../src/verdict-trail-workspace/CodeState.cs)

## ADR-020 · Refuse names and targets that are not valid UTF-8

**Status** — Accepted, 2026-12-28. Completes ADR-019

**Context.** Linux accepts any bytes in the name of a file, and Linux and macOS in the target of a link. .NET gives them as text, with U+FFFD in the place of what is not valid. So a file with such a name counted as deleted, and an edit of
it left the hash as it was. Two links to different places could have the same hash, and the copy that the suite runs had another link.

**Decision.** The tool stops and names the path. It reads the bytes of each target itself, in one place. A valid U+FFFD keeps working. `verify --approval` already blocked on such a name, and still does.

| Alternative | Why not |
| --- | --- |
| Support them | .NET cannot open such a name. Each reading, copy and link would need calls to the system |
| Hash the bytes of the name and not the content | An edit of the file would still not be seen |
| Refuse every U+FFFD | It is a valid character |
| Another version of the hash | Nobody has evidence with version 2: no published package makes it. Evidence of version 1 is already stale |

**Trade-off.** A repository with such a name or target cannot be verified until it is renamed, replaced or ignored. If a package with version 2 of the hash is published before this decision is in the code, the last alternative stops being
valid, and the version has to change.

[Contract](../specs/verify/nuget-tool.md#files-and-the-first-run)
