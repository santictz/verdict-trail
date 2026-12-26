# Test frameworks · Technical contract

**Status.** Proposed on 2026-12-26. Not implemented. Second slice of [M5](../../ROADMAP.md#m5-public-release), under
[ADR-014](../../docs/decisions.md#adr-014--ask-each-suite-for-a-trx-report-in-its-own-platform).

`verify` only starts suites of xUnit v3 on Microsoft.Testing.Platform. With this slice it also starts NUnit, MSTest, xUnit v2 and
TUnit, and a link is written in the same way for all of them. Nothing has to be configured.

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
  `N.Outer+Inner` for a nested one. Today a link to `N.First.Same` in NUnit, MSTest or TUnit finds nothing.
- **NUnit on VSTest puts the arguments in the name of the method**, `Cases("a b",1)`. The others say `Cases`. Today a link with cases finds none.
- **`global.json` chooses the platform.** With `"test": { "runner": "Microsoft.Testing.Platform" }`, `dotnet test` refuses a VSTest suite. Without it, the
  SDK 10 refuses a suite that uses the other platform, also one of MSTest that has both.
- **An option that the suite does not know** ends it with 5 and no report.
- **A suite with several target frameworks** writes one report over the other. Only the last one is left.
- **An empty suite** ends with 8 in one platform and with 0 in VSTest.

## Running a suite

These rules are for `verify`, with and without `--approval`, `demo` and `attempt`.

1. **Build first.** `verify` and `demo` run `dotnet build` and then `dotnet test --no-build`, as `attempt` and `--approval` already do. The next steps
   need the built suite. Code that does not compile stops with 3, and the message names `build.log`.
2. **The platform** is the one of the `global.json` that the SDK uses: the nearest one from the folder where the command runs and up. A `test.runner` equal to
   `Microsoft.Testing.Platform`, ignoring case, is that platform. Anything else, or no file, is VSTest. `DOTNET_TEST_RUNNER`, which newer
   SDKs read before that file, is removed from the environment of the suite.
3. **The report** is `results.trx` in the folder of the run:

   | Platform | In the folder of the built suite | Options |
   | --- | --- | --- |
   | Testing.Platform | `xunit.v3.core.dll` | `--report-xunit-trx`, as today |
   | Testing.Platform | `Microsoft.Testing.Extensions.TrxReport.dll` and not the previous one | `--report-trx` |
   | Testing.Platform | Neither | None. It stops with 3 before running, and the message names the package to add |
   | VSTest | Anything | `--logger "trx;LogFileName=results.trx"` |

4. **A suite with several target frameworks** stops with 3 before running, and the message says so. A single report could hide the failure of
   another framework.
5. **A suite that ends without a report** stops with 3, as today. The message adds which platform was used and that `global.json` chooses it.

With `--approval`, each copy follows these rules on its own, because the approved suite and the current one can use different frameworks. A
change in `global.json` is a changed check.

Frameworks are not recorded in the evidence. Its versions and fields do not change.

## Names

The reader of TRX reports gives each result one name, whatever framework wrote it. `<class>` and `<method>` are the ones of its definition:

| `testName` in the report | Name for a link |
| --- | --- |
| Starts with `<class>.<method>` | The same, as today |
| The name of the method, alone or followed by `(` or ` (` | `<class>.` in front of it |
| Any other, which the author of the test chose | The same, as today |
| The test has no definition | The same, as today |

The method of a case is `<class>.<method>`. If the definition has the same text as `testName`, as in NUnit on VSTest, the method ends before
the first `(` or `<`.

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

A test whose name was chosen by its author is linked by its method with that name as its case, as in this repository. The rules of
[`criterion-ambiguous`](../../README.md#reasons), of repeated names and of tests that did not run stay the same.

The values in `observations.jsonl` use the name for a link in `testId`.

## Compatibility

- **Evidence without a change.** For xUnit suites that use the usual names, the evidence is the same as today, with the same version and reason codes.
- **One name can change.** An xUnit test whose name is its method without the class, because of the setting `methodDisplay` or of a chosen name, now has the
  class in front. A link that used the short name has to be updated, and `check` says that old evidence with it does not follow.
- **`evaluate`** gets the names too, for a report of any of these frameworks. An imported report is still never ready for review.
- **`guard`, `check` and the dashboard** have no new behavior.

## Limits

- **.NET 10 SDK or later**, as today. `dotnet test` does not run suites with a Testing.Platform older than 1.7: xUnit v3 1.1.0 and 2.0.3 ended without a
  report.
- **NUnit on VSTest does not say which method a chosen name belongs to.** `TestName = "Other"` is reported as the method `Other`. If a real `Other` exists,
  both have the same name and both have to pass.
- **Instances of one class** with different arguments have the same name in TUnit. All of them have to pass. NUnit puts them in the class,
  `N.Fix(1).Plain`, and the link uses that name.
- **A test can choose the full name of another one**, as today. If the other one exists, both have to pass. If someone deletes it, `--approval`
  says so.
- **A suite can leave more files** in the folder of the run, such as the HTML report of TUnit. Nothing reads them.
- **A suite published as one file or compiled ahead of time** is not supported.
- **Other platforms and other report formats**, such as JUnit, are not supported.
- **Windows is not checked.**

## Acceptance checks

Tests cite the number, such as `Test frameworks 3`. Checks 1 and 2 use small projects and the real SDK, one for each row of the table: xUnit v3,
NUnit, MSTest and TUnit on Testing.Platform, and xUnit v2, NUnit and MSTest on VSTest. Their packages come from NuGet, so they need the network, as the build does.

1. In each of the seven, a criterion linked to the test that passes is `PASSED` and one linked to the test with the same name in the other class is
   `FAILED`. The nested, the inherited and the skipped test are found, and the skipped one is `UNVERIFIED`.
2. In each of the seven, a criterion linked to every case passes, and leaving one out gives `criterion-ambiguous`. `check` accepts the evidence.
3. Reports saved from the seven, without personal data, give the names of [Names](#names), also those of chosen names, generic methods and classes with
   arguments. A report without definitions reads as today.
4. The evidence of this repository's suite has the same criteria, tests and reasons as before the change.
5. The platform follows `global.json`: in the root, in a folder above, with comments, with another value, without `test`, and none. `DOTNET_TEST_RUNNER` does not change it.
6. A NUnit suite without the extension stops with 3, names the package and does not run.
7. A suite with several target frameworks stops with 3 and does not run.
8. Code that does not compile stops with 3, names `build.log` and leaves no `evidence.json`. So does a suite without a report, and its message names the platform.
9. With `--approval`, a suite that moves from xUnit v3 to NUnit runs each copy with its own options, and the changed files are reported.
10. `attempt` and `demo` work as before with this repository's suite, and `attempt` with one of NUnit.
11. An empty suite gives `no-tests-discovered` in both platforms.
12. The rules of names are in Core, without files or processes.

## Outside this slice

The NuGet tool, weak tests, and `guard` and `attempt` for other repositories are the next slices of [M5](../../ROADMAP.md#m5-public-release). The README and the landing say which frameworks work
when this is implemented.
