# CLAUDE.md

SpecProof verifies that acceptance criteria are backed by passing tests. See `README.md` for
purpose and commands.

## Architecture boundaries

- `SpecProof.Core` is pure and deterministic. It references only the base class library: no
  ASP.NET Core, SQLite, Dapper, HTTP concepts, sample code or AI providers.
- `SpecProof.Cli` owns side effects: files, Git, processes, clock and console.
- `samples/` is the system under verification. `src/` never references it.
- `expected` and `observed` are opaque strings to Core. Never parse assertion messages to get them.
- The demo fault lives only in `samples/Reservations.Api.Tests`. The API must not know it exists.
- Imported evidence is never `ReadyForReview`.

## Constraints

- Do not push, create remotes or publish without explicit approval from the owner.
- Synthetic data only. No employer or client material.
- Do not invent metrics, results or claims. Report what actually ran.
- Never add a production switch that disables validation.
- Add an abstraction only when a concrete need exists.

## Method

- Spec first: change `specs/` before changing behavior, then link tests to criteria.
- TDD where it applies: see the test fail for the right reason before fixing it.
- Atomic commits with conventional messages, such as `feat(core): ...`.
- Significant architectural decisions are discussed with the owner before implementation.
- Code, tests and public documentation are written in English.

Skills and specialized agents arrive in M4. Do not add them earlier.
