# Test frameworks · Technical contract

**Status.** Accepted by Santiago on 2026-12-26 and implemented. Second slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-014](../../docs/decisions.md#adr-014--ask-each-suite-for-a-trx-report-in-its-own-platform).

`verify` only started suites of xUnit v3 on Microsoft.Testing.Platform. It also starts NUnit, MSTest, xUnit v2 and TUnit, and a link is written in the same way for all of them. Nothing has to be configured.

## Why

Tried on 2026-12-26 with the SDK 10.0.404 on Linux. Each project has two classes with a method of the same name, one that passes and one
that fails, a nested class, an inherited test, cases with arguments, a name chosen by the author and a skipped test.

| Suite | Platform | How it gives a TRX report | Name of the test `Same` of the class `N.First` |
| --- | --- | --- | --- |
| xUnit v3 3.2.2 and 4.0.4 | Testing.Platform | `--report-xunit-trx`, always there | `N.First.Same` |
| NUnit 5.0.0, adapter 6.4.0 | Testing.Platform | `--report-trx`, only with the package `Microsoft.Testing.Extensions.TrxReport` | `Same` |
| MSTest 4.5.3 | Testing.Platform | `--report-trx`. The package `MSTest` brings the extension | `Same` |
| TUnit 1.95.10 | Testing.Platform | `--report-trx`. The package `TUnit` brings the extension | `Same` |
| xUnit 2.9.3, and xUnit v3 without its own platform (`xunit.v3.mtp-off`) | VSTest | `--logger trx` | `N.First.Same` |
| NUnit 5.0.0 and MSTest 4.5.3 | VSTest | `--logger trx` | `Same` |

- **Two tests with one name.** Only xUnit puts the class in `testName`. The class is always in the definition of the test, `N.First` and
  `N.Outer+Inner` for a nested one. Before this, a link to `N.First.Same` in NUnit, MSTest or TUnit found nothing.
- **NUnit on VSTest puts the arguments in the name of the method**, `Cases("a b",1)`. The others say `Cases`. Before this, a link with cases found none.
- **`global.json` chooses the platform.** With `"test": { "runner": "Microsoft.Testing.Platform" }`, `dotnet test` refuses a VSTest suite. Without it, the
  SDK 10 refuses a suite that uses the other platform, also one of MSTest that has both.
- **An option that the suite does not know** ends it with 5 and no report.
- **A suite with several target frameworks** writes one report over the other. Only the last one is left.
- **A solution as the suite** is accepted by `dotnet test` in VSTest, with the same result: one report over the other.
- **An empty suite** ends with 8 in one platform and with 0 in VSTest. Both leave a report without tests.
- **Generic methods** put the type between the name and the arguments: `G<Int32>(1)` in NUnit and `G<int>(1)` in TUnit. MSTest says `G (1)`.
- **A name chosen by the author**, such as `TestName` in NUnit, replaces `testName`. The definition keeps the real method, except in NUnit on VSTest,
  where both have the chosen name.

## Running a suite

These rules are for `verify`, with and without `--approval`, `demo` and `attempt`.

1. **The suite is one project.** A solution, or anything else that MSBuild cannot ask for the properties of step 3, stops with 3 before running.
2. **Build first.** `verify` and `demo` run `dotnet build` and then `dotnet test --no-build`, as `attempt` and `--approval` already do. The next steps
   need the built suite. In `verify` without `--approval` and in `demo`, code that does not compile stops with 3 and the message names `build.log`.
   `attempt` and `--approval` keep the codes and reasons of [their](../agent-workflow/attempts.md) [contracts](../agent-workflow/approved-checks.md),
   such as 1 with `build-failed`.
3. **One target framework.** If the project has `TargetFrameworks` with more than one, it stops with 3 before running, and the message says so. A single report
   could hide the failure of another framework. With exactly one, MSBuild is asked for the path of the assembly with that framework, because without it
   the path is empty.
4. **The platform** is the one of the `global.json` that `dotnet test` uses: the nearest one from its working folder and up. That folder is the root of the
   repository for `verify` and `demo`, also when they are called from a folder inside it, the root of each copy for `--approval`, and the
   checkout for `attempt`. Only that file counts: if it does not choose, one above it does not either. A `test.runner` equal to
   `Microsoft.Testing.Platform`, ignoring case, is that platform. Anything else, or no file, is VSTest. `DOTNET_TEST_RUNNER`, which newer SDKs read before
   that file, is removed from the environment of the suite.
5. **The command** is `dotnet test --no-build --results-directory <run>` with:

   | Platform | In the folder of the built assembly | Rest of the command |
   | --- | --- | --- |
   | Testing.Platform | `xunit.v3.core.dll`, with or without the next one | `--project <suite> --report-xunit-trx --report-xunit-trx-filename results.trx`, as today |
   | Testing.Platform | `Microsoft.Testing.Extensions.TrxReport.dll` | `--project <suite> --report-trx --report-trx-filename results.trx` |
   | Testing.Platform | Neither | None. It stops with 3 before running, and the message names the package to add |
   | VSTest | Anything | `<suite> --logger "trx;LogFileName=results.trx"` |

6. **A suite that ends without a report** stops with 3, as today. The message adds which platform was used and that `global.json` chooses it.

`attempt` turns the stops of steps 1, 3, 5 and 6 into `attempt-stopped:verify` with its own message, as today: its contract does not repeat what a suite says.

With `--approval`, each copy follows these rules on its own, because the approved suite and the current one can use different frameworks or
platforms. A change in the `global.json` of the repository is a changed check. One above the repository applies to `verify`, but the folders of
`--approval` and `attempt` already refuse to have one above them.

Frameworks are not recorded in the evidence. Its versions and fields do not change.

## Names

The reader of TRX reports gives each result one name, whatever framework wrote it. `<class>` and `<method>` are the two texts in the definition of its test:

| `testName` in the report | Name for a link |
| --- | --- |
| Equal to `<method>`, or `<method>` followed by `(`, ` (` or `<` | `<class>.` in front of `testName` |
| Any other: it already has the class, or the author chose it | `testName`, as today |
| The test has no definition, or its identifier, its class or its method is missing or empty | `testName`, as today, and it has no method |

The method of a result is `<class>.<method>`, and links with `cases` use it. NUnit on VSTest writes the arguments there too. So when `<method>` is equal to
`testName`, it ends before the first `(` or `<`, without the spaces before it. If nothing is left, it is kept whole.

So these links are valid in every framework:

```json
{ "criterionId": "AC-01", "tests": ["N.First.Same"] }
```

A test with cases lists them as the framework prints them. They are not the same text in all of them:

| Framework | Case of `N.First.Cases` |
| --- | --- |
| xUnit | `N.First.Cases(a: "a b", b: 1)` |
| NUnit | `N.First.Cases("a b",1)` |
| MSTest | `N.First.Cases ("a b",1)` |
| TUnit | `N.First.Cases(a b, 1)` |

A generic method is `N.First.G<Int32>(1)`, with the type as the framework prints it.

A test whose name was chosen by its author is linked by its method with that name as its case, as in this repository. NUnit on VSTest is the exception,
under [Limits](#limits). The rules of [`criterion-ambiguous`](../../README.md#reasons), of repeated names and of tests that did not run stay the same.

A report with `InnerResults`, where one result contains others, is refused as an unusable report. Only the outer result was read before, so
a case inside could be skipped or new without anyone seeing it. None of the suites that were tried writes them.

The values in `observations.jsonl` use the name for a link in `testId`.

## Compatibility

- **Evidence without a change.** For xUnit suites that use the usual names, the evidence is the same as today, with the same version and reason codes.
- **Some names change.** An xUnit test whose name is its method without the class, because of the setting `methodDisplay` or of a chosen name, now has the
  class in front. So does every test of a report of NUnit, MSTest or TUnit that `evaluate` already accepted. Their links have to be updated.
- **Old evidence with those names** does not follow from its files anymore. `check` and the dashboard say
  `evidence-tampered-or-corrupt`, although nobody touched it, and it has to be made again. The evidence and the recordings of this repository are
  not affected.
- **Old imported evidence with `InnerResults`** cannot be read: `check` exits with 2 and the dashboard lists it as unreadable.
- **`evaluate`** gets the names too, for a report of any of these frameworks. An imported report is still never ready for review.
- **`guard`, `check` and the dashboard** have no new rules of their own.

## Limits

- **.NET 10 SDK or later**, as today. `dotnet test` does not run suites with a Testing.Platform older than 1.7: xUnit v3 1.1.0 and 2.0.3 ended without a
  report.
- **NUnit on VSTest hides the method of a chosen name.** `[TestCase(3, TestName = "Extra")]` of `N.First.Cases` is reported as a method
  `Extra` of `N.First`. It is linked as `N.First.Extra`, without `cases`. This has two consequences:
  - If `N.First.Cases` is linked with its cases, a new one with a chosen name does **not** give `criterion-ambiguous`. If that case fails, the run is still blocked by
    the result of the suite. If it passes or is skipped, nothing says that it is not in the links. `--approval` lists the changed file.
  - If a real method `Extra` exists, both have the same name and both have to pass.

  Nothing in the report tells these cases apart. NUnit on Testing.Platform does not have this limit.
- **Instances of one class** with different arguments have the same name in TUnit. All of them have to pass. NUnit puts them in the class,
  `N.Fix(1).Plain`, and the link uses that name.
- **A test can choose the full name of another one**, as today. If the other one exists, both have to pass. If someone deletes it, `--approval`
  says so.
- **A suite can leave more files** in the folder of the run, such as the HTML report of TUnit. Nothing reads them.
- **A suite published as one file or compiled ahead of time** is not supported.
- **Other platforms and other report formats**, such as JUnit, are not supported.
- **Windows is checked less.** CI runs the tests there that do not need a Unix shell.

## Acceptance checks

Tests cite the number, such as `Test frameworks 3`. Checks 1 and 2 use small projects and the real SDK, one for each of these: xUnit v3,
NUnit, MSTest and TUnit on Testing.Platform, and xUnit v2, NUnit and MSTest on VSTest. Their packages come from NuGet, so they need the network, as the build does.

1. In each of the seven, a criterion linked to the test that passes is `PASSED` and one linked to the test with the same name in the other class is
   `FAILED`. The nested and the skipped test are found, and the skipped one is `UNVERIFIED`. One test inherited by two classes has two names.
2. In each of the seven, a criterion linked to every case passes, and leaving one out gives `criterion-ambiguous`. `check` accepts the evidence.
3. Reports saved from the seven, without personal data, and one of xUnit v3 with `methodDisplay` give the names of [Names](#names), also those of chosen names,
   and of classes with arguments. Two classes with the same generic method have two names, and a link to the one that was deleted is `UNVERIFIED`.
4. For NUnit on VSTest, the chosen names `Extra`, `Cases (extra)` and `(edge)` give the names and methods of the contract. `Cases (extra)` counts as an unlisted
   case. A test shows the limit of `Extra`.
5. A definition without class, method or identifier, or with an empty one, reads as no definition. A report with `InnerResults` is refused.
6. The evidence of this repository's suite has the same criteria, tests and reasons as before the change, and the committed recordings still pass `check`.
   Evidence with an old short name gives `evidence-tampered-or-corrupt`.
7. The platform follows `global.json`: in the root, in a folder above, with comments, in other letter case, with another value, without `test`, and none. A nearest file that
   does not choose hides one above that does. Calling `verify` from a folder with its own `global.json` uses the one of the root. `DOTNET_TEST_RUNNER` does not
   change it.
8. The command is the one of the table for each row, also with both libraries present, and for xUnit v3 on VSTest.
9. A NUnit suite without the extension stops with 3, names the package and does not run. So do a solution and a suite with several target frameworks, with
   their own messages. A suite with one framework in `TargetFrameworks` runs.
10. In `verify` and `demo`, code that does not compile stops with 3, names `build.log` and leaves no `evidence.json`. So does a suite without a report, and its
    message names the platform. The codes and reasons of `attempt` and `--approval` for the same cases do not change.
11. With `--approval`, a suite that moves from xUnit v3 on Testing.Platform to NUnit on VSTest runs each copy with its own command, and `global.json` is among the
    changed checks.
12. `attempt` and `demo` work as before with this repository's suite, and `attempt` with one of NUnit.
13. An observation with the name for a link in `testId` is shown with a result of NUnit. One with the bare name is not.
14. `evaluate` on a report of NUnit gives the names of the contract and `evidence-not-bound-to-code`.
15. An empty suite gives `no-tests-discovered` in both platforms.
16. The rules of names are in Core, without files or processes.

## Outside this slice

The [NuGet tool](nuget-tool.md), [weak tests](weak-tests.md), and [`guard` and `attempt` for other repositories](../agent-workflow/portable-judge.md) have their own contracts. The README and the landing say which frameworks work.
