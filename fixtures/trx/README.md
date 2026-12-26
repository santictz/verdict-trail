# TRX fixtures

The reports of the reservations are synthetic and keep the shape produced by `dotnet test --report-xunit-trx` with
xunit.v3 4.0.4 on Microsoft Testing Platform. Identifiers, user names and paths were removed.

Observed behavior this shape relies on:

- `testName` is the test display name: the fully qualified name unless `DisplayName` overrides it.
  Theory cases append their arguments, as in `Test(n: 1)`, or their `Label`, as in `Test [label]`.
- `TestDefinitions` holds the class and method behind each result, whatever its display name is.
- A skipped test is reported as `NotExecuted`.
- The test process exits with 2 when a test fails and with 8 when no test ran.

## Other frameworks

`<framework>-<platform>.trx` come from running [the same small suite](../frameworks) in each framework with the SDK 10.0.404 on Linux. Only
the names, the outcomes and the class and method of each test are left, and the identifiers are new. `xunit3-method.trx` has
`"methodDisplay": "method"`. The versions are the ones of `TestFrameworksTests`.
