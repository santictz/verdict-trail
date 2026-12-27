# Guard and attempt in other repositories

**Proposed for M5.5.** Pending Santiago's decision. Base `56ade64`.
Extends [frozen checks](frozen-checks.md) and [attempts](attempts.md).
Their order, isolation, limits, exit codes and reasons still apply except where specified here.

## What a person approves

A person installs a trusted build of the tool and records its full source commit
from the package metadata. The application has its own approved commit. A new
external approval binds both commits to the inputs of one suite. For example:

```json
{
  "schemaVersion": 2,
  "approvedRevision": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
  "toolRevision": "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb",
  "allowedPaths": ["src/Orders/"],
  "protectedPaths": ["tests/", "ci/"],
  "criteria": "acceptance/criteria.json",
  "links": "acceptance/links.json",
  "sharedChecks": "ci/check.sh"
}
```

All fields are required. Use strict versioned JSON. Both revisions are full lowercase
Git SHA-1s. The external file stays outside both checkouts. Its exact bytes identify
the approval and its correction budget as today. A source commit does not authenticate
a binary. The person controls the installation, the judge and the attempts directory.
The candidate can execute code during build or tests. The [limits](attempts.md#limits)
still apply, including the need for an isolated machine.

## Commands

Keep the existing command lines. Only `guard` and `attempt` accept v2 approvals.
Both require the installed verifier's embedded revision to match `toolRevision`
(exit 3 if missing or different) and the clean judge to match `approvedRevision`.
Never infer the mode from missing files or a revision mismatch.

1. Read the protected folders from the approval. Apply the same overlap rules as
   for the v1 list. An existing tracked `specs/agent-workflow/protected-paths.json`
   in the judge adds its restrictions. Never ignore a malformed list.
2. Both commands read the approved criteria and links and locate the suite in the
   judge before comparing the bundle. Apply the [approved checks](approved-checks.md#places)
   path restrictions to the judge, including closing the entire suite folder, even
   when omitted from protectedPaths. Require tracked regular files for all four
   inputs (criteria, links, project and checks), repository-relative slash paths
   without traversal, links in any component or option-like leading dashes.
   The checks file must also be outside every allowed folder. Invalid inputs exit 2
   before an attempt starts. The two paths supplied to `attempt` must match the approval exactly.
3. Keep the same bundle comparison, ordinary file modes and .cs and .sql scope.
   A changed check still needs a person before any build. Guard never executes project code.
4. In the fresh candidate checkout, restore and build the linked test project explicitly
   from the root with `dotnet restore <suite>` and `dotnet build <suite> --no-restore`.
   Run the existing prepared suite. A repository need not have a solution at its root.
   Only the project and its dependencies are built here.
5. After ready evidence, run `bash -- <absolute approved script path>` from the
   candidate root, reading the script from the judge. It must use the working directory
   for candidate files. Bash is required. No inline command, fallback or skipped check.
   The script owns any additional builds. Failure still stops with code 3.
   Keep the final recheck of evidence, candidate and judge.

## Compatibility and records

- With v1 approvals keep all existing behavior, including the mandatory list,
  root build, script and verifier equality for attempts. Do not reinterpret old records.
- Write v2 attempt records only for v2 approvals, including interrupted attempts.
  Keep all v1 fields and add `approvedToolRevision` from the approval. Require
  `toolRevision` from the running binary to equal that full SHA. Keep the independent
  application revision and approval hash. These are consistency checks, not signatures.
- Read both record versions in mixed attempts folders. Count corrections by the exact
  approval hash. Reject inconsistent records. Keep v1-only consumers (review commands,
  stop hook, replay and verify with approval) on their existing contracts. Reject v2
  inputs there explicitly. Document this boundary in CLI help and package instructions.
  Human review remains necessary. Extending the automated review flow is separate.

## Acceptance checks

1. Install a locally packed tool into a clean location. Use a separate synthetic Git
   repository with a nested NUnit suite, no root solution and no VerdictTrail scripts
   or list. A permitted fix passes guard and attempt, including a script that checks
   the candidate working directory. Check the two distinct revisions and evidence.
2. Wrong tool, wrong judge, missing pin, malformed list, mismatched paths, symlinks,
   overlapping test folders and a script in scope each stop before running candidate
   code. Check the exit code and absence of an attempt folder in each case.
3. Change a test or script in the bundle. Expect guard 1 and attempt 4 with the
   changed path and no execution. A compile failure or failed test blocks with 1.
   A failing shared check stops with 3 even when the linked suite passed.
4. Reject altered tool revisions in either record version. Exercise mixed folders,
   correction limits, interrupted writes and the v1-only consumers. Run the original
   workflow and recorded session unchanged.
