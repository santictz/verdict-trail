# VerdictTrail collaboration

Read this file first. For the current slice and handoff, see [M3 handoff](docs/m3-handoff.md).
Use [the roadmap](ROADMAP.md) for product scope and [the ADRs](docs/decisions.md) for design rationale.

## Naming

Use **VerdictTrail** in prose and PascalCase in C# namespaces and types. Use `verdict-trail` for the repository, checkout, CLI and file prefixes. Name future projects `src/verdict-trail-web/verdict-trail-web.csproj` and `tests/verdict-trail-web-tests/verdict-trail-web-tests.csproj`, with explicit C# root namespaces. Use `VERDICT_TRAIL_` for environment variables.

## Ownership

| Owner | Responsibility |
| --- | --- |
| Santiago | Product scope, architecture decisions, visual acceptance, final PR review and merge |
| Codex | All visual work. UX, navigation design, prototypes, Razor markup, styles, icons, responsive layouts, motion, accessible presentation, visual QA, screenshots and demo assets |
| Claude Code · Opus | All technical planning, specifications, contracts, architecture, complex reviews and M4 workflow design |
| Claude Code · Sonnet | Functional implementation, integration, state, persistence, validation, test automation, CI, technical documentation and M4 implementation |

These are work assignments for separate sessions. Do not automatically invoke other models.
Use Opus for decisions and difficult reviews. Use Sonnet for routine delivery. Avoid duplicate reviews.

## Blazor handoff

- Codex owns component markup in `.razor`, scoped `.razor.css`, visual assets and design tokens.
  Render supplied state and bind agreed callbacks. Use synthetic examples for prototypes.
  Keep production decisions, evidence access and persistence out of markup.
- Claude Code owns `.razor.cs`, models, services, routing infrastructure, host setup, functional
  interop and tests. Sonnet wires callbacks, validates actions server-side and tests behavior.
  Codex specifies keyboard and focus behavior and checks it in the rendered UI.
- Agree on component parameters, events and example states before parallel edits. Use separate
  branches from the same contract commit. If scaffolding or wiring touches shared markup,
  name the file and hand it off before editing. Never overwrite the other branch's work.
- Keep each PR focused. Report the base revision, changed surfaces, checks actually run,
  unresolved decisions and the next owner. Update the handoff when a dependency changes.
  Keep communication with Santiago in Spanish.

## Architecture boundaries

- `VerdictTrail.Core` is pure and deterministic. It references only the base class library: no
  ASP.NET Core, SQLite, Dapper, HTTP concepts, sample code or AI providers.
- `VerdictTrail.Workspace` reads the repository for every host: files inside it, the tree hash and the
  check of saved evidence. Starting processes is internal to it and visible only to the CLI.
- `VerdictTrail.Cli` runs suites and owns the clock, the console and the files a run writes.
- `samples/` is the system under verification. `src/` never references it.
- `expected` and `observed` are opaque strings to Core. Never parse assertion messages to get them.
- The demo fault lives only in `samples/Reservations.Api.Tests`. The API must not know it exists.
- Imported evidence is never `ReadyForReview`.
- The tool's JSON files are strict and versioned. A change that makes existing files unreadable
  means a new `schemaVersion`.
- Reason codes are a public contract: add new ones, do not rename them.

## Constraints

- Do not push, create remotes or publish without explicit approval from the owner.
- Synthetic data only. No employer or client material.
- Do not invent metrics, results or claims. Report what actually ran.
- Never add a production switch that disables validation.
- Add an abstraction only when a concrete need exists.

## Method

- Spec first: change `specs/` before changing behavior, then link tests to criteria.
- TDD where it applies: see the test fail for the right reason before fixing it. Commit the failing
  test first, with `(red)` in the subject. Every other commit keeps the suite green.
- If a new test passes from the start, break the code on purpose to prove that it can fail.
- Atomic commits with conventional messages, such as `feat(core): ...`.
- Significant architectural decisions are discussed with the owner before implementation.
- Code, tests and public documentation are written in English.

Skills and specialized agents arrive in M4. Do not add them earlier.
