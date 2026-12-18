# Architecture decision records

These records describe decisions implemented since M2. Each example points to the code and
tests that define the behavior.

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

[Demo replay](../src/VerdictTrail.Cli/DemoCommand.cs) ·
[Decision policy](../src/VerdictTrail.Core/DecisionPolicy.cs) ·
[Dependency test](../tests/VerdictTrail.Core.Tests/ArchitectureTests.cs) ·
[Policy tests](../tests/VerdictTrail.Core.Tests/DecisionPolicyTests.cs)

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
[Evaluator](../src/VerdictTrail.Core/CriterionEvaluator.cs) ·
[Case matching tests](../tests/VerdictTrail.Core.Tests/ParameterizedLinkTests.cs)

## ADR-003 · Bind review evidence to working tree content

**Status** — Accepted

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
[Snapshot](../src/VerdictTrail.Workspace/CodeState.cs) ·
[Evidence checks](../src/VerdictTrail.Core/EvidenceCheck.cs) ·
[Replay tests](../tests/VerdictTrail.Cli.Tests/CheckCommandTests.cs)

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

[Evidence checker](../src/VerdictTrail.Workspace/EvidenceChecker.cs) ·
[Boundary tests](../tests/VerdictTrail.Cli.Tests/ArchitectureTests.cs)
