# TRX fixtures

Synthetic reports that keep the shape produced by `dotnet test --report-xunit-trx` with
xunit.v3 4.0.4 on Microsoft Testing Platform. Identifiers, user names and paths were removed.

Observed behavior this shape relies on:

- `testName` is the test display name: the fully qualified name unless `DisplayName` overrides it.
  Theory cases append their arguments, as in `Test(n: 1)`, or their `Label`, as in `Test [label]`.
- `TestDefinitions` holds the class and method behind each result, whatever its display name is.
- A skipped test is reported as `NotExecuted`.
- The test process exits with 2 when a test fails and with 8 when no test ran.
