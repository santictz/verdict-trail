# Guard and attempt in other repositories

**M5.5.** Accepted by Santiago on 2026-12-27. Base `56ade64`.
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

All fields are required. Both folder lists follow the nonempty v1 folder rules. Use strict versioned JSON. Both revisions are full lowercase
Git SHA-1s. The external file stays outside both checkouts. Its exact bytes identify
the approval and its correction budget as today. A source commit does not authenticate
a binary. The person controls the installation, the judge and the attempts directory.
The candidate can execute code during build or tests. The [limits](attempts.md#limits)
still apply, including the need for an isolated machine.

## Commands

Keep the existing command lines. Only `guard` and `attempt` accept v2 approvals.
Both require the installed verifier's embedded revision to match `toolRevision`
(exit 3 if missing or different) and the clean judge to match `approvedRevision`.
Check the approval format first, then the judge, then the inputs below and finally the binary pin. A missing approval field exits 2. Never infer the mode from missing files or a revision mismatch.

1. Read the protected folders from the approval. Apply the same overlap rules as
   for the v1 list. An existing tracked `specs/agent-workflow/protected-paths.json`
   in the approved Git tree adds its restrictions. Ignore an untracked copy.
   Reject a tracked link, nonregular entry or malformed list with 2. For that list
   and all four inputs below accept Git modes 100644 and 100755, require exact
   tracked paths and matching disk bytes, or those bytes with [converted line endings](approved-checks.md#what-changed), and reject links in any component.
   Use the bytes of the approved revision, never those of the disk. Only the evidence of `attempt` has the hashes of the criteria and links of the candidate checkout, which it
   describes: the approved ones, or those with converted line endings when the commit asks Git for it.
2. Both commands read the approved criteria and links and locate the suite in the
   judge before comparing the bundle. Apply the [approved checks](approved-checks.md#places)
   path restrictions to the judge, including closing the entire suite folder, even
   when omitted from protectedPaths. Require tracked regular files for all four
   inputs (criteria, links, project and checks), repository-relative slash paths
   without traversal, links in any component or option-like leading dashes.
   The checks file must also be outside every allowed folder. Invalid inputs exit 2
   before an attempt starts. The two paths supplied to `attempt` must match the approval exactly.
   Reject backslashes, absolute paths, empty, dot and .git segments. A solution
   (.sln, .slnx or .slnf) exits 3 before execution under the one-project rule.
   For attempt only, before creating a record, apply the runs folder checks
   with isolated Git settings in the judge. Probe bin/ and obj/ output paths
   for each tracked .NET project too. Missing ignores or linked artifacts/runs
   or artifacts stop with 3 and name the path. Repeat in the fresh checkout
   before restore (failure stops the checkout step). These probes cannot predict
   custom build outputs. The final clean checkout check remains mandatory.
3. Keep the same bundle comparison, ordinary file modes and .cs and .sql scope.
   A changed check still needs a person before any build. Guard never executes project code.
4. In the fresh candidate checkout, restore and build the linked test project explicitly
   from the root with `dotnet restore <suite>` and `dotnet build <suite> --no-restore`.
   Run the existing prepared suite. A repository need not have a solution at its root.
   Only the project and its dependencies are built here.
5. After ready evidence, check the candidate script again immediately before
   use. Require a regular file without links in the path and the SHA-256 of
   the approved bytes captured before checkout. Run `bash -- ./<sharedChecks>`
   from the candidate root using that candidate file, so scripts locating
   their own directory also test the candidate. No inline command or fallback.
   On Windows, `bash` is the one that comes with the Git in use, found from `git --exec-path` and only in the place of a standard installation: `bin\bash.exe`, three folders above
   `git-core`, in a folder whose `cmd\git.exe` gives the same `--exec-path`. The installer of Git does not add it to the PATH, and the one
   in the PATH can be that of WSL, which sees other paths. Without it, `attempt` stops with 3 before it starts.
   The script owns additional builds. A mismatch, a missing interpreter or
   timeout stops with `attempt-stopped:shared-checks`. A nonzero script exit
   stops with `shared-checks-failed`. Both exit 3. Keep the final recheck
   of evidence, candidate and judge. The hash check cannot prevent a concurrent
   replacement by hostile code on the same machine. Before hashing the working
   tree during verification, reject a script replaced with a named pipe. This
   stops verification with `attempt-stopped:verify` before the shared step.

## Compatibility and records

- With v1 approvals keep all existing behavior, including the mandatory list,
  root build, script and verifier equality for attempts. Do not reinterpret old records.
- Write v2 attempt records only for v2 approvals, including interrupted attempts.
  Keep all v1 fields and add `approvedToolRevision` from the approval. Require
  `toolRevision` from the running binary to equal that full SHA. Keep the independent
  application revision and approval hash. Also require `sharedChecksPath` and
  `sharedChecksSha256` from the judge. Validate all three recorded input paths
  by the v2 lexical and scope rules and hashes as lowercase SHA-256. Reject v2
  fields even when null in v1. These are consistency checks, not signatures.
- Read both record versions in mixed attempts folders. Count corrections by the exact
  approval hash. All scanners validate both versions and tolerate valid siblings
  of another approval. Malformed records still stop scanning. Reject a record of
  the wrong version for the active approval. A v2 approval or directly targeted
  v2 attempt exits 2 in review commands. Verify with v2 approval exits 2.
  The stop hook reports unsupported approval via systemMessage and exits 0.
  Replay requires v1 approvals and records even with updated hashes (exit 3).
  Document this boundary in CLI help and package instructions.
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
5. Omit each ignore rule separately and link each output directory. Verify early
   stops. Test a tracked list that adds restrictions, an ignored copy, executable
   inputs, empty lists, intermediate links, invalid paths, untracked inputs,
   solution extensions, and a suite outside the explicit protected list.
6. Use a script that locates itself through BASH_SOURCE and checks an unrelated
   broken project. Only the shared step should fail. Change the script after
   build, remove Bash, simulate timeout and change each rechecked input separately.
7. Test the documented consumer outcomes with valid siblings and invalid targets,
   null v2 fields in v1, missing v2 fields, and no fallback from v1. Check help
   and package documentation against the supported command list.
8. A judge whose files have CRLF, where the commit has LF, gives the same `guard` and `attempt` results, and the record has the hash of the approved script. An input with any other
   difference still exits with 2. A candidate with a `.gitattributes` that asks for CRLF in the criteria and the links can be ready for review.
9. From the folder that `git --exec-path` gives, the Bash of a standard installation of Git for Windows is found, and a folder without one gives none.
   One above the installation, or in another folder of it, is not used. On Windows, `attempt` runs the shared checks also when the first `bash` of the PATH is another program.
