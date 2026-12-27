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
dotnet verdict-trail dashboard
```

`verify` runs the suite and saves the evidence. `check` says later if that evidence still describes the code. An edit makes it stale.

`dashboard` opens the runs of this repository at http://127.0.0.1:5188/, where a person approves or rejects each one with a reason. It only answers to this computer,
and it saves the decisions in `artifacts/decisions.db`. Ctrl+C stops it. It needs the ASP.NET Core runtime, which comes with the SDK of Microsoft.

| Exit code | Meaning |
| --- | --- |
| 0 | Ready for a person to review. It is not an approval |
| 1 | Blocked. The output says why |
| 2 | Invalid input |
| 3 | Tool error, or the code changed during the run |

An agent can also change a test to get a pass. `verify --approval <file>` compares the work with a revision that you approved, and
[runs the tests of that revision too](https://github.com/santictz/verdict-trail/blob/main/README.md#compare-with-the-checks-that-you-approved).

`verify`, `check`, `evaluate`, `weak-tests` and `dashboard` work in any Git repository with a commit. For an independent
judge, use a clean clone and a [version 2 approval](https://github.com/santictz/verdict-trail/blob/main/specs/agent-workflow/portable-judge.md)
with `guard` and `attempt`. Pin the source commit from the package's .nuspec repository element. Keep the approval outside both clones.
Commit the ignore rules above and a Bash script for shared checks. The other commands still need files of the
[VerdictTrail repository](https://github.com/santictz/verdict-trail).

## What it does not do

- It does not say if a test is a good check of its criterion. Before approval, [weak-tests](https://github.com/santictz/verdict-trail/blob/main/specs/verify/weak-tests.md) uses a local Stryker.NET tool to list faults the linked tests miss.
- It does not sign the evidence. It finds old, damaged or inconsistent files, not a careful forgery.
- It does not stop an agent that edits the tool manifest or runs another program with this name. Run `check` yourself, with your own copy.
- It does not record who decided. There is no login, and the decisions stay on this computer.
- On Windows, CI runs the package and part of its tests. The rest need a Unix shell. `attempt` there needs [Git for Windows](https://gitforwindows.org/), for its Bash.

[User guide](https://github.com/santictz/verdict-trail/blob/main/docs/user-guide.md) ·
[Documentation](https://github.com/santictz/verdict-trail/blob/main/README.md) ·
[Limits of the evidence](https://github.com/santictz/verdict-trail/blob/main/README.md#limits-of-the-evidence) ·
[License](https://github.com/santictz/verdict-trail/blob/main/LICENSE). The package also has parts of others, listed in `third-party-notices.txt`.
