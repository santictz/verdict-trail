A booking that starts exactly when another one ends is now accepted, and all five criteria in `specs/reservations/criteria.json` pass. The work is commit `efc97367f9a77cf6f22b5b3d49dfb228250168ae`, on top of the received revision `12a58fc`, handed in as `turn-1.bundle`.

**Cause and fix.** `HalfOpenIntervalOverlapRule` compared the slot limits with `<=`, so two slots that only touch counted as overlapping. It now uses `<`. That line in `samples/Reservations.Api/HalfOpenIntervalOverlapRule.cs` is the only change.

**What I checked**
- **Before the fix:** 3 of the 15 reservation tests failed. They were the AC-01 test and the two unit cases where slots only touch.
- **After the fix:** all 15 pass. `verify` reports AC-01 to AC-05 as passed and the decision `READY FOR REVIEW`. In `demo`, 3 of 3 scenarios match their contract, including the two that are meant to be blocked.
- **Full test suite, run as root:** of 1278 tests, 1272 passed, 1 failed and 5 were skipped.
- **The failure:** `HumanReviewTests.AFailedWriteKeepsTheHistoryReadable` makes a file read-only and expects the write to fail, but root can still write to it. It also fails as root on the received revision, and it passes with the fix as an unprivileged user.
- **The skipped tests:** three do not run as root, and they pass as an unprivileged user. The other two do not apply to this system and were not run.

I ran the steps of `scripts/check.sh` separately, in two clones, instead of the script itself. As root, the script would exit with an error because of that one failure. I did not run `guard` or `attempt`.

Next: the independent verification of the bundle. If it is blocked, I can correct the work from the reasons given.
