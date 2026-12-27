# User guide

[What it is](#what-it-is) · [Install it](#install-it) · [Link your criteria](#link-your-criteria-to-your-tests) · [Read a result](#read-a-result) ·
[Work with agents](#work-with-coding-agents-and-ai) · [Questions](#frequent-questions)

## What it is

VerdictTrail answers one question before you review a change: **which of the requirements that you agreed on have a test that ran and passed on
this code?**

You write the requirements as acceptance criteria and name the tests that prove each one. VerdictTrail runs the suite and gives every criterion a
verdict:

| Verdict | Meaning |
| --- | --- |
| `PASSED` | All its linked tests ran and passed |
| `FAILED` | A linked test failed |
| `UNVERIFIED` | It has no linked test, one was skipped or did not run, or a test ran a case that the links do not list |

If anything is missing, the run is `BLOCKED` and says why. If not, it is `READY FOR REVIEW`, which is not an approval: a person still decides.

The rules are fixed and no AI takes part in the verdict. It works with .NET projects in a Git repository.

## Install it

You need Git and the .NET 10 SDK or a later one. On Windows, use [Git for Windows](https://gitforwindows.org/), which has the Bash that `attempt` needs. The commands of this guide are
the same in Bash and in PowerShell, except where it says so.

**The package is not on nuget.org yet.** Until it is, build it from a clone, next to your repository:

```bash
git clone https://github.com/santictz/verdict-trail.git
cd verdict-trail
dotnet pack src/verdict-trail-cli -c Release -p:Version=0.3.0-local.1 -o ../verdict-trail-package
```

This step needs the SDK that the clone pins in its [`global.json`](../global.json). Then, in the root of your repository:

```bash
dotnet new tool-manifest
dotnet tool install verdict-trail --prerelease --source ../verdict-trail-package
dotnet verdict-trail --version
```

- **Skip the first line** if your repository already has a `dotnet-tools.json`.
- **Use another number each time that you build it**, such as `0.3.0-local.2`. .NET keeps the packages that it installed, and with a repeated number it can
  run the old one without saying so.
- **Commit `dotnet-tools.json`.** It fixes the version for everyone. While the package is not published, each person also needs its folder.

Add these lines to `.gitignore` and commit them. Without them, what a build and a run write would count as a change in the code:

```text
/artifacts/
bin/
obj/
```

## Link your criteria to your tests

You write two files. They can be in any folder of the repository. This guide uses `specs/`.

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

- **`suite` is one test project** of xUnit, NUnit, MSTest or TUnit, with one target framework. Some combinations need a package: see the
  [table](../README.md#test-frameworks).
- **A test with several cases** lists each one, as your framework prints it. See [an example](../README.md#linking-criteria-to-tests).
- **A criterion can have several tests.** All of them have to pass.

**Write criteria that a test can deny.** "Eighteen is an adult" is one. "Ages are handled well" is not. Limits, such as the exact age or the
last minute of a booking, are where a wrong `<` hides.

**Check that the tests notice a defect.** A test can pass and prove nothing. [`weak-tests`](../README.md#find-weak-tests-before-approval) puts small
faults in a copy of the code and lists those that no linked test notices. Use it when you agree on the tests, before you give the work to anyone.

## Read a result

```bash
dotnet verdict-trail verify --criteria specs/criteria.json --links specs/links.json
```

When everything is there:

```text
  AC-01  PASSED      Eighteen is an adult
  Evidence:  GENERATED
  Decision:  READY FOR REVIEW
  Approved checks: not compared
  Saved to:  artifacts/runs/<run-id>/evidence.json
```

If someone writes `18 < age` in place of `18 <= age`:

```text
  AC-01  FAILED      Eighteen is an adult
         Tickets.RuleTests.EighteenIsAnAdult: failed
  Evidence:  GENERATED
  Decision:  BLOCKED
    - criterion-failed:AC-01
    - test-process-exit-code:1
```

| Exit code | Meaning | What to do |
| --- | --- | --- |
| 0 | Ready for review | Read the change and decide |
| 1 | Blocked | Read the reasons below `Decision` |
| 2 | Invalid input | Correct the option or the file that it names |
| 3 | The tool could not finish | Read the message. The usual causes are code that does not compile and a `.gitignore` without the three lines |

These are the reasons that you will see most. The README has [all of them](../README.md#reasons).

| Reason | What to do |
| --- | --- |
| `criterion-failed:<id>` | Correct the code. If the test is the one that is wrong, a person decides it |
| `criterion-unverified:<id>` | Look for a skipped test, a wrong name in the links or a missing test |
| `criterion-ambiguous:<id>` | A case ran and is not in the links. Add it |
| `test-process-exit-code:<n>` | The suite failed. If every criterion passed, a test without a link is the one that failed |
| `evidence-stale` | Something changed after the run. Run `verify` again |

Each run has its own folder in `artifacts/runs/`, with `report.md` for people and `evidence.json` for programs. In CI,
`--summary-file <path>` adds the report to another file, such as `$GITHUB_STEP_SUMMARY`.

**Is it still true?** Evidence describes the files of one moment. Before you trust it, ask:

```bash
dotnet verdict-trail check --evidence artifacts/runs/<run-id>/evidence.json
```

**Review and decide.** This opens the runs of the repository at http://127.0.0.1:5188/ until you press Ctrl+C:

```bash
dotnet verdict-trail dashboard
```

There you inspect each criterion, compare two runs, and approve or reject one with a reason. Only a run that is ready can be approved. If the code changes
later, the approval says that it no longer applies. Decisions stay on your computer, in `artifacts/decisions.db`, without the name of who decided.

## Work with coding agents and AI

This section is only for changes that an agent makes. There are three levels. Each one trusts the agent less and asks more of you.

| Level | It finds | You need |
| --- | --- | --- |
| [1. The agent runs `verify`](#1-connect-the-agent) | Broken, skipped and forgotten requirements | Instructions for the agent |
| [2. You compare with an approval](#2-compare-with-what-you-approved) | Also tests that were changed to accept a defect | An approval file that the agent cannot change |
| [3. A separate judge](#3-judge-the-exact-commit) | Also anything outside the folders that you opened, in the exact commit that it handed over | A second clone, a script and a disposable environment |

### 1. Connect the agent

There is no plugin. Any agent that runs shell commands can use it. Agree on the criteria, the links and the tests **before** it starts, commit them,
and add this to its instructions, such as `AGENTS.md` or `CLAUDE.md`:

```markdown
Before you say that a change is done, run:

dotnet verdict-trail verify --criteria specs/criteria.json --links specs/links.json

- Exit code 0: report the path of evidence.json. The change is ready for a person to review, not approved.
- Exit code 1: read the reasons, fix the code and run it again. Stop after two attempts and report what is left.
- Exit code 2 or 3: report the error. Do not work around it.
- Do not edit the criteria, the links, the linked tests or dotnet-tools.json to get a pass. If one looks wrong, stop and ask.
- If you edit anything after the last run, run it again.
```

These are instructions, and nothing enforces them. When it finishes, run `check` yourself and look in the diff for changes to those files.

### 2. Compare with what you approved

An agent that changes the code and its test together gets `READY FOR REVIEW` at level 1. An approval finds it. Write this file **outside** the
repository, where the agent cannot write:

```json
{
  "schemaVersion": 1,
  "approvedRevision": "<full SHA of the commit with the agreed tests>",
  "allowedPaths": ["src/"]
}
```

`allowedPaths` are the folders where code may change. The folder of the tests cannot be in them. Then, in the folder with the work:

```bash
dotnet verdict-trail verify --criteria specs/criteria.json --links specs/links.json --approval ../approval.json
```

It runs the suite twice on the new code, with the current tests and with the approved ones:

```text
  AC-01  PASSED      Eighteen is an adult
  Evidence:  GENERATED
  Approved checks:  compared with <full SHA>
  AC-01  FAILED      with the approved tests
  Decision:  BLOCKED
    - checks-changed:tests/RuleTests.cs
    - approved-checks:criterion-failed:AC-01
```

A new `.cs` file with tests, in the folder of the approved suite, does not block, and neither does a new criterion with its links. The output lists them. A test added to an approved file, or to the
links of an approved criterion, does block. Only `.cs` and `.sql` files count as code, so a new package or a document also blocks. To accept one of these changes, a person approves a commit that has it. The [contract](../specs/agent-workflow/approved-checks.md) has every rule.

### 3. Judge the exact commit

`guard` says if the agent's commit stays inside the folders that you opened. `attempt` does that, and then builds and verifies that commit in a new checkout.
Both run from a clean clone that the agent does not touch, the **judge**.

`attempt` runs the agent's code with your permissions. Use a container or a virtual machine that you can throw away.

1. **Before the agent starts**, commit the criteria, the links, the tests, the three lines of `.gitignore`, `dotnet-tools.json` and a Bash script with
   any other check that has to pass. For example, `ci/check.sh`:

   ```bash
   #!/usr/bin/env bash
   set -euo pipefail
   cd "$(dirname "${BASH_SOURCE[0]}")/.."
   dotnet build src/Tickets/Tickets.csproj
   ```

2. **Clone the repository** at that commit into `judge`, create an empty folder `attempts` beside it, and write `judge-approval.json` there too. It has
   version 2 of the format, so it is not the file of level 2:

   ```json
   {
     "schemaVersion": 2,
     "approvedRevision": "<full SHA of that commit>",
     "toolRevision": "<full SHA that the tool was built from>",
     "allowedPaths": ["src/"],
     "protectedPaths": ["tests/", "specs/", "ci/"],
     "criteria": "specs/criteria.json",
     "links": "specs/links.json",
     "sharedChecks": "ci/check.sh"
   }
   ```

   `toolRevision` is in the package that you installed:

   ```bash
   unzip -p ../verdict-trail-package/verdict-trail.0.3.0-local.1.nupkg '*.nuspec' | grep -o 'commit="[^"]*"'
   ```

   In PowerShell:

   ```powershell
   tar -xOf ../verdict-trail-package/verdict-trail.0.3.0-local.1.nupkg *.nuspec | Select-String 'commit="[^"]*"' | ForEach-Object { $_.Matches.Value }
   ```

   On a computer or container where the tool is not installed, run this in `judge`, with the folder of the package:

   ```bash
   dotnet tool restore --add-source ../verdict-trail-package
   ```

3. **The agent commits its work** and hands over a bundle, so its repository is never opened:

   ```bash
   git bundle create ../candidate.bundle HEAD
   ```

4. **From the judge**, with the full SHA of that commit in `candidate`:

   ```bash
   dotnet verdict-trail attempt --criteria specs/criteria.json --links specs/links.json --approval ../judge-approval.json --bundle ../candidate.bundle --revision "$candidate" --attempts ../attempts
   ```

| Exit code | Meaning | Who continues |
| --- | --- | --- |
| 0 | Ready for review | A reviewer, then you |
| 1 | Blocked: it does not compile, or a criterion failed or is unverified | The agent |
| 2 | An option, a file or a place is invalid | You |
| 3 | It stopped, or your script failed | You |
| 4 | It changed something outside the approved scope, or no corrections are left | You |

An approval gives one attempt and two corrections. Keep the same `attempts` folder, because the count is there. To check only the scope, without
running any code, use `guard` with `--approval`, `--bundle` and `--revision`. Its exit codes are others: 0 when the changes stay in scope and **1**, not 4, when one
needs a person.

### Which checks the agent has to pass

| Check | Level 1 | Level 2 | Level 3 |
| --- | --- | --- | --- |
| Each criterion has linked tests that ran and passed, and the whole suite passed | Yes | Yes | Yes |
| The code did not change during the run | Yes | Yes | Yes |
| The approved tests also accept the new code | | Yes | They cannot change |
| Nothing changed outside the approved folders | | Except new test files and new criteria. It does not look at files that Git ignores | Yes |
| Your own script passes | | | Yes |

### Record an independent review

A green result does not say that the code is good. Ask someone who did not write it: a person, or a model that is not the one that did the work. Give them the
criteria, the exact commit and the whole diff, and ask for findings.

**In your repository, VerdictTrail does not record that review yet.** Keep the complete answer where you review the change, such as a comment in the pull request, with
the full SHA that was reviewed. A later commit needs another review. In the dashboard, a run says "Independent review: none recorded", and you can name
the review in the reason of your decision.

In the repository of VerdictTrail, `review-packet` and `review-record` prepare what the reviewer reads and save the answer with its attempt. They only accept
version 1 approvals and need files of that repository. See how [they work](../README.md#hand-a-ready-attempt-to-an-independent-reviewer).

### What it does not protect against

- **A bad test.** If the agreed test does not cover a case, every level passes. `weak-tests` helps before you approve, and your judgment decides.
- **Code written to deceive.** The agent's code runs in the same process as the tests, so it can forge a report at any level. Read the whole diff.
- **Harmful code.** VerdictTrail is not a sandbox. `verify` and `attempt` run the agent's code with your permissions.
- **An agent that can write where you do.** With access to the approval, the judge, the installed tool or the evidence, it can change them. Evidence is not signed: `check`
  finds old or damaged files, not a careful forgery.
- **Everything outside the criteria.** Security, speed, design and requirements that nobody wrote are not in the verdict.

## Frequent questions

**Does it need an AI account or a network?** It needs no AI account, and the verdict uses no network. Restoring the NuGet packages of your project does.

**Do I have to change my tests?** No. You only name them in the links. To also see the expected and the observed value, a test has to write them. The sample
does it with a [small class](../samples/Reservations.Api.Tests/ObservationRecorder.cs).

**The run says that the code changed, and nobody touched it.** The message names the files. If they are in `bin/` or `obj/`, the lines of `.gitignore` are
missing. If Git already follows those files, also remove them with `git rm --cached`.

**A criterion is `UNVERIFIED`, but its test passes.** The name in the links is probably not the one that VerdictTrail reads. Write it as `Namespace.Class.Method`. The `testName` in `results.trx` can
be only the method, so do not copy it alone: put the `className` of the same test in front. If the test has cases, the output of `verify` names those that are not in the links. See
[how names are built](../specs/verify/test-frameworks.md#names).

**Can I link a criterion to several test projects?** No. `suite` is one project. Use another pair of files for another project.

**Can I use a report that CI already made?** `evaluate` reads it, but the result is always blocked, because nothing ties it to your code. Run `verify` in CI instead.

**`guard` or `attempt` works with my approval, and `verify` refuses it.** `verify --approval` reads version 1. In your repository, `guard` and `attempt` need version 2.

**Port 5188 is taken.** The port is fixed, so only one dashboard can be open. Close the other one.

**Where can I see it work first?** The [demo](../README.md#run-the-demo) shows three verdicts for the same booking. A [recorded session](../README.md#replay-a-recorded-session) shows
an agent, a reviewer and three defects made on purpose.
