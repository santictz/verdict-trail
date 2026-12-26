# VerdictTrail

A coding agent says that the work is done and the tests are green. VerdictTrail checks which acceptance criteria those tests cover, runs them on the
current code and saves the evidence. A person still reviews and decides.

It is a preview: its options can still change.

## Install

It needs the .NET 10 SDK or a later one, and Git.

```bash
dotnet new tool-manifest
dotnet tool install verdict-trail --prerelease
```

The manifest, `dotnet-tools.json`, fixes the version for everyone in the repository. Commit it.

Add these lines to `.gitignore`. Without them, what a build and a run write would count as a change in the code:

```text
/artifacts/
bin/
obj/
```

## Write two files

`specs/criteria.json` says what has to be true:

```json
{
  "schemaVersion": 1,
  "specVersion": "1.0",
  "criteria": [
    {
      "id": "AC-01",
      "title": "Eighteen is an adult",
      "given": "a person of 18",
      "when": "they buy a ticket",
      "then": "it is accepted"
    }
  ]
}
```

`specs/links.json` says which tests prove it, as `Namespace.Class.Method`:

```json
{
  "schemaVersion": 1,
  "specVersion": "1.0",
  "suite": "tests/Tests.csproj",
  "links": [
    { "criterionId": "AC-01", "tests": ["Tickets.RuleTests.EighteenIsAnAdult"] }
  ]
}
```

The suite is one project of xUnit, NUnit, MSTest or TUnit, with one target framework.

## Use it

```bash
dotnet verdict-trail verify --criteria specs/criteria.json --links specs/links.json
dotnet verdict-trail check --evidence artifacts/runs/<run-id>/evidence.json
```

`verify` runs the suite and saves the evidence. `check` says later if that evidence still describes the code. An edit makes it stale.

| Exit code | Meaning |
| --- | --- |
| 0 | Ready for a person to review. It is not an approval |
| 1 | Blocked. The output says why |
| 2 | Invalid input |
| 3 | Tool error, or the code changed during the run |

An agent can also change a test to get a pass. `verify --approval <file>` compares the work with a revision that you approved, and
[runs the tests of that revision too](https://github.com/santictz/verdict-trail/blob/main/README.md#compare-with-the-checks-that-you-approved).

`verify`, `check` and `evaluate` work in any Git repository with a commit. The other commands still need files of the
[VerdictTrail repository](https://github.com/santictz/verdict-trail).

## What it does not do

- It does not say if a test is a good check of its criterion. A weak test passes, and a person has to notice.
- It does not sign the evidence. It finds old, damaged or inconsistent files, not a careful forgery.
- It does not stop an agent that edits the tool manifest or runs another program with this name. Run `check` yourself, with your own copy.
- It was not tried on Windows.

[Documentation](https://github.com/santictz/verdict-trail/blob/main/README.md) ·
[Limits of the evidence](https://github.com/santictz/verdict-trail/blob/main/README.md#limits-of-the-evidence) ·
[License](https://github.com/santictz/verdict-trail/blob/main/LICENSE)
