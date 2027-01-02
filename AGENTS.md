# VerdictTrail collaboration

Read this file first. For the current slice and handoff, see the [handoff](docs/m3-handoff.md).
Use [the roadmap](ROADMAP.md) for product scope and [the ADRs](docs/decisions.md) for design rationale.

## Naming

Use **VerdictTrail** in prose and PascalCase in C# namespaces and types. Use `verdict-trail` for the repository, checkout, CLI and file prefixes. Name projects like `src/verdict-trail-web/verdict-trail-web.csproj` and `tests/verdict-trail-web-tests/verdict-trail-web-tests.csproj`, with explicit C# root namespaces. Use `VERDICT_TRAIL_` for environment variables.

## Ownership

| Owner | Responsibility |
| --- | --- |
| Santiago | Product scope, architecture decisions, visual acceptance, final PR review and merge |
| Planner | Propose requirements, counterexamples, evidence and scope for Santiago to approve |
| Implementer | Deliver the agreed change, tests, documentation and handoff within the approved paths |
| Independent reviewer | Review each PR against its exact head in a clean session. Report findings without editing or approving |
| Plan critic | Challenge large architectural plans before implementation, independently of the planner |
| Second reviewer | Independently review critical changes in a separate session without seeing the first verdict |

Choose tools outside this repository. Switching tools preserves the same permissions, checks and review obligations.
Client-specific examples and optional integrations grant no authority to delegate, transmit data or spend money.
Obtain Santiago's approval before delegation, external data transmission or paid services, including image APIs.
If a client limits execution, the implementer proposes tests and commands. The authorized operator runs them,
records the results and makes the required commits in order. Read-only assignments never grant execution rights.

Follow [REVIEW.md](REVIEW.md). Reviewers report findings and do not edit or approve. Exclude anyone who
implemented, coordinated or integrated the change. For security, authentication, permissions, persistent
data, migrations, architecture, evidence or controls, reserve a second reviewer at planning time.
For agent reviews exclude the implementing, coordinating and visual auditing families from both reviews.
Use a different family from the planner for plan critique. Reserve a second review family distinct
from the first and uninvolved in the task. Keep each review isolated from the other answer.
When in doubt treat the change as critical. A missing required review stays pending.
For critical PRs Santiago alone publishes both reports together with [one consolidated result](REVIEW.md#verdict).

## Blazor components

- Keep production decisions, evidence access and persistence out of `.razor` markup. Markup renders supplied
  state and binds agreed callbacks. Use synthetic examples for prototypes.
- Validate actions server-side and test behavior. Specify keyboard and focus behavior and check it in the
  rendered UI. [DESIGN.md](DESIGN.md) has the visual rules.
- Keep each PR focused. Report the base revision, changed surfaces, checks actually run,
  unresolved decisions and the next owner. Update the handoff when a dependency changes.
  Keep communication with Santiago in Spanish.

## Architecture boundaries

- `VerdictTrail.Core` is pure and deterministic. It references only the base class library: no
  ASP.NET Core, SQLite, Dapper, HTTP concepts, sample code or AI providers.
- `VerdictTrail.Workspace` reads the repository for every host: files inside it, the tree hash and the
  check of saved evidence. Starting processes is internal to it and visible only to the CLI.
- `VerdictTrail.Cli` runs suites and owns the clock, the console and the files a run writes.
- `VerdictTrail.Web` shows evidence and adds human decisions (ADR-006). It writes nothing else and never runs a suite.
- `samples/` is the system under verification. `src/` never references it.
- `expected` and `observed` are opaque strings to Core. Never parse assertion messages to get them.
- The demo fault lives only in `samples/Reservations.Api.Tests`. The API must not know it exists.
- Imported evidence is never `ReadyForReview`.
- The tool's JSON files are strict and versioned. A change that makes existing files unreadable
  means a new `schemaVersion`.
- Reason codes are a public contract: add new ones, do not rename them.

## Constraints

- Do not push, create remotes or publish without explicit approval from the owner.
- Pair each new NuGet version with a [GitHub Release](specs/verify/nuget-tool.md#github-release).
  Ask Santiago to approve both together for the exact version and commit. Attach the `.nupkg` from nuget.org
  and verify the public tag and package as described in the release steps.
- Synthetic data only. No employer or client material.
- Do not invent metrics, results or claims. Report what actually ran.
- Never add a production switch that disables validation.
- Add an abstraction only when a concrete need exists.

## Method

- Spec first: change `specs/` before changing behavior, then link tests to criteria.
- TDD where it applies: see the test fail for the right reason before fixing it. Commit the failing
  test first, with `(red)` in the subject. Every other commit keeps the suite green.
- If a new test passes from the start, break the code on purpose to prove that it can fail.
- When the same kind of error appears a second time, in any pull request, review or correction from Santiago, the same
  change adds a control that detects the whole kind, not only the new case. Use the first of these that can express it:
  a structure or a type that prevents it, a lint rule, a test or a CI step. Show that it fails with the original error
  and report the result. Write an instruction only if none of them can express it, and say why.
- Add that control only if the task allows every file that it changes. Under the
  [frozen checks](specs/agent-workflow/frozen-checks.md#rules), an allowed path opens only its `.cs` and `.sql` files.
  Otherwise do not touch those files, not even to try the control. Propose it to Santiago in the report.
- Before correcting an error that can be in other places, search the code for all of them. Put a table in the pull request: each place,
  what its contract asks for and the test that covers it.
- A correction stops when it began only in tests and reaches `src/`, or when it has to change what a contract asks for. This includes the
  corrections of a review and the control for a repeated error. Tell Santiago what grew and propose a plan. He decides whether the
  contract changes and whether the work gets a pull request of its own. After his yes, the independent plan critic reviews the plan before the code is written.
- A new "all", "any", "always" or "only" in a specification or in the handoff has its cases and their tests before its review. If one is
  missing, add it or say that it is not covered. Only Santiago makes an accepted requirement narrower.
- Atomic commits with conventional messages, such as `feat(core): ...`.
- Significant architectural decisions are discussed with the owner before implementation.
- Code, tests and public documentation are written in English.

Skills and specialized agents follow their [contract](specs/agent-workflow/roles.md). Do not add others without asking Santiago.
