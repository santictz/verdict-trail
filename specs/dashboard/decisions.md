# Human decisions · Technical contract

**Status.** Accepted, 2026-12-20. Third dashboard slice and the first that writes, within the limits of
[ADR-006](../../docs/decisions.md#adr-006--let-the-dashboard-record-human-decisions-and-nothing-else).
Covers [walkthrough step 5](../../ROADMAP.md#m3-blazor-review).
Implemented, with the panel placed by the [navigation contract](run-review.md#navigation-contract).

## Rules

- **The reason is required** to approve and to reject. After trimming it has 1 to 1,000 characters. The server
  checks it, whatever the form does.
- **Approve** only when the current decision is `ReadyForReview`. On submit the server takes a new snapshot,
  finds the evidence again by its key and checks it. If it is blocked, nothing is saved.
- **Reject** any readable evidence, blocked or not. A rejection cannot make anything acceptable.
- **Imported evidence** can never be approved.
- **History only grows.** Changing your mind adds a row. There is no edit or delete.
- **Two separate facts.** The tool's decision and the person's are shown side by side. Neither changes the other.
- **Independent review** still says "none recorded" until M4. A human approval does not fill it.

## Does an approval still apply?

Worked out on every load for each row of one evidence file. Never stored.

| Standing | When | Must show |
| --- | --- | --- |
| `Superseded` | A later row exists for the same evidence | That a newer decision replaced it |
| `NoLongerApplies` | It is the latest row, an approval, and the evidence is now blocked | The approval, its reason and every current blocking reason |
| `Applies` | Any other latest row | The outcome, reason and time |

Undoing the edit restores the tree hash, so the approval applies again. This follows
[ADR-003](../../docs/decisions.md#adr-003--bind-review-evidence-to-working-tree-content): content decides, not
time. A new run creates a new file, which starts without decisions.

## Storage

`artifacts/decisions.db`, outside the tree hash and ignored by Git.

```sql
CREATE TABLE decisions (
    id              INTEGER PRIMARY KEY AUTOINCREMENT,
    decided_at_utc  TEXT NOT NULL,
    evidence_sha256 TEXT NOT NULL CHECK (length(evidence_sha256) = 64),
    run_id          TEXT NOT NULL,
    outcome         TEXT NOT NULL CHECK (outcome IN ('approved', 'rejected')),
    reason          TEXT NOT NULL CHECK (length(trim(reason)) BETWEEN 1 AND 1000)
) STRICT;
CREATE INDEX decisions_by_evidence ON decisions (evidence_sha256, id);
CREATE TRIGGER decisions_no_update BEFORE UPDATE ON decisions
BEGIN SELECT RAISE(ABORT, 'decisions are insert-only'); END;
CREATE TRIGGER decisions_no_delete BEFORE DELETE ON decisions
BEGIN SELECT RAISE(ABORT, 'decisions are insert-only'); END;
CREATE TRIGGER decisions_no_replace BEFORE INSERT ON decisions
WHEN EXISTS (SELECT 1 FROM decisions WHERE id = NEW.id)
BEGIN SELECT RAISE(ABORT, 'decisions are insert-only'); END;
PRAGMA user_version = 1;
```

- The third trigger is needed because `INSERT OR REPLACE` skips delete triggers by default.
- Viewing never creates the file. A missing file means no decisions. The first decision creates it, with the
  schema and the row in one transaction.
- The path is fixed. If `artifacts` or the file is a symbolic link, refuse to read and write.
- An empty file, left by a stop before that transaction, also means no decisions. Any other `user_version` is
  refused, not migrated.
- A locked database is retried for 2 seconds and then reported.
- `id` gives the order. The clock is UTC, from `TimeProvider`, and only informs.
- Queries are constant and use parameters.
- If an evidence file is deleted or rewritten, its rows stay in the database but no screen shows them. The key
  no longer matches any file.

## Model

`VerdictTrail.Web.Decisions`.

```csharp
public enum HumanOutcome { Approved, Rejected }

public enum DecisionStanding { Applies, NoLongerApplies, Superseded }

public sealed record HumanDecision(
    long Id, DateTimeOffset DecidedAtUtc, HumanOutcome Outcome, string Reason,
    DecisionStanding Standing, IReadOnlyList<string> BlockedBy);

/// <summary>Newest first. ApprovalBlockedBy is empty only when approving is possible.</summary>
public sealed record DecisionHistory(
    IReadOnlyList<HumanDecision> Decisions, bool CanApprove, IReadOnlyList<string> ApprovalBlockedBy);

public sealed record DecisionRequest(HumanOutcome Outcome, string Reason);

public abstract record SubmitState
{
    public sealed record Idle : SubmitState;
    public sealed record Saving : SubmitState;
    public sealed record Saved(HumanDecision Decision) : SubmitState;
    public sealed record ReasonRejected(string Message) : SubmitState;
    public sealed record NoLongerReady(IReadOnlyList<string> Reasons) : SubmitState;
    public sealed record Failed(string Message) : SubmitState;
}
```

## Component

| Component | Parameters | Event |
| --- | --- | --- |
| `DecisionPanel` | `ViewState<DecisionHistory> State`, `SubmitState Submit`, `SubmitState? Earlier`, `bool Hidden`, `string Draft` | `EventCallback<DecisionRequest> OnDecide`, `EventCallback<string> OnDraft` |

`RunDetailView` gains a `RenderFragment? Decisions` slot, so it stays free of services. The event carries no
key: the page uses the one it loaded. There is no HTTP endpoint for decisions.

`Earlier` is a `Failed` or `NoLongerReady` from a visit that the person had left. Otherwise it is null.

## On the run page

The panel sits beside the review on wide screens. On phones it comes before the criteria, and after
the selected evidence when there is a criterion. A **Human decision** link after the run title, and another beside a
selected criterion, lead to it. It stays at
[one place in the component tree](run-review.md#components-and-state), so choosing a criterion, jumping or loading
again never creates another panel.

The panel and the [list](run-review.md#acceptance-checks) say that approval is pending, only for a ready run with no decisions.

| Moment | The page |
| --- | --- |
| First load, unknown key or a run that cannot be checked | Hides the panel |
| `Saved` or `NoLongerReady` | Checks the run and reads the history again, with the run still on screen |
| That check fails after `Saved` | Says why the run cannot be checked. The panel keeps "Decision saved." and says that the history was not loaded |
| Refresh or Retry | Drops the last result and the notice about an earlier decision, and keeps the text typed, also when the check fails. A notice that was still hidden stays |
| Another run is opened | Starts a panel with the text of that run, if any. A result that arrives later for the first run is not shown on the other |

The history is read once per check, not on every render.

Between visits and inside a run:

| Moment | The page |
| --- | --- |
| A criterion, a jump, or Back between them in the same run | Keeps the panel, the text and the last result. Reads nothing |
| Leaving for the list, a comparison or another run | Keeps the text for the visit, by evidence key. Opening that run again shows it, without the last result |
| Closing or reloading the tab with unsent text | The browser asks first, because that text would be lost |
| A decision is saved | Drops the text of that run from the visit, unless a newer one was typed. If nothing is saved, the text stays |
| A decision is still being saved and its run is opened again | Shows the same Saving state. Both buttons stay disabled until that save ends, and the reason can be edited |
| That save ends | Does not show its result as the one of the new visit or move focus. If nothing was saved, a notice says so. The buttons are available again. After `Saved` or `NoLongerReady`, checks the run and reads the history again, so nothing on screen vouches for evidence that the server found blocked |
| It ends on the list, a comparison or another run | The text it dropped no longer makes the browser ask. If nothing was saved, the notice waits until its run is opened again. The other screens do not show it |

**A decision that was not saved is never silent.** The notice reads "The earlier decision was not saved." and gives the
cause: the message of `Failed`, or the reasons of `NoLongerReady`. It is neutral, sits under the panel's heading and is
announced through a live region without taking focus. It is separate from a problem with the decision of this visit, and it
also shows when the history is unavailable. It appears in one visit to the run. Submitting again, Refresh or leaving the run
removes it. Choosing a criterion or jumping does not.

**One submission at a time for each evidence file.** `HumanReview` keeps the ones that have not ended, for the browser
visit and not for the screen. Without that, an approval sent first could be written after a later rejection and replace it.
A second one for the same key adds no row, whatever its outcome and even if the event is raised directly. Other keys
do not wait. Another tab is another visit: the order of the rows decides between them.

`HumanReview` raises `Ended` with the key, the request and the result, once for each submission that started and after
its key is free. The open run uses it to notice one that another visit submitted. Its own already loads again. The list
uses it to show each new row.

## States to cover

| State | Synthetic example | Must show |
| --- | --- | --- |
| No decisions, ready | Corrected run | "Human approval pending", the reason field, Approve and Reject |
| No decisions, blocked | Boundary defect, missing link | That approving is not possible and for how many reasons. The summary above lists them. Reject still works |
| Imported | `evaluate` output | The same |
| Saving | | Both buttons disabled, and that the evidence is being checked |
| Approved | | The outcome, reason and time in UTC |
| Rejected | | The same. The tool's decision does not change |
| No longer applies | Approved, then a file edited | The earlier approval next to `evidence-stale` |
| Superseded | Approved, then rejected | Both, newest first |
| Reason missing or too long | Spaces only, 1,001 characters | The message next to the field, with the text kept |
| Changed while deciding | A file edited before submitting | The new reasons, that nothing was saved, and the text kept |
| History unavailable | A damaged, locked or newer database | The run as usual, the problem in the panel and no buttons |
| Saved but history unavailable | A failed refresh after a successful write | “Decision saved.” alongside the history problem, with no buttons |
| Save failed | A database that cannot be written | That nothing was saved, and the text kept |
| Earlier decision not saved | Leaving while it is saved, then a failed write or an edit | The notice and its cause, with the text kept and no focus change |

The reason stays editable while saving. A save clears the field once, and only if it still holds the text that was
submitted. Anything typed since then is kept, also when the same saved decision is rendered again.

Messages never show an absolute path, SQL or an exception's own text. A reason is shown as plain text.

## Keyboard

Opening a run leaves focus to the run view. Re-rendering a result without a new submission never moves focus.

1. Tab order in the panel is reason, Approve, then Reject. The history heading is outside the Tab order. The reason has a visible label.
2. Enter in the reason adds a line. Only a button submits.
3. When approving is not possible the button stays reachable, marked `aria-disabled` and described by the
   count in the panel and the reasons in the run summary. Activating it does nothing, and the server would refuse it too.
4. When both buttons become disabled, focus the saving status. The reason remains editable.
   After saving, wait for the row with the saved ID, then focus it once, even if history arrived later.
   On a submission problem focus the message once per attempt, even if a retry returns the same error.
   While the panel is hidden the message waits. The next Tab reaches the reason.
   Unavailable history has no form and announces the problem without taking initial focus. If it becomes unavailable
   right after saving, focus "Decision saved." once, because the status that had focus is gone.
5. Results are announced through a live region.
6. The "Human decision" heading has the ID `human-decision` and takes focus only from a link or the URL.
   It is outside the Tab order. The next Tab reaches the reason, or leaves the panel when the history is unavailable.

## Acceptance checks

Tests cite these as `Decisions N`.

1. Opening the list and a run without a database creates no file.
2. Approving the corrected run adds one row and shows it as `Applies`. The evidence files keep their hashes and
   a new check gives the same tree hash.
3. Empty, blank and 1,001-character reasons are refused by the server for both outcomes, and no row is added.
4. Approving blocked, stale, tampered or imported evidence is refused by the server even if the event is raised
   directly.
5. A file edited between opening the run and approving it gives `NoLongerReady`, and no row is added.
6. Editing a tracked file after approving gives `NoLongerApplies` with `evidence-stale`. The row is unchanged.
   Undoing the edit gives `Applies`.
7. Approving and then rejecting keeps both rows. Only the newest one applies.
8. Two evidence files with the same run ID keep separate histories.
9. `UPDATE`, `DELETE` and `INSERT OR REPLACE` over an existing row fail in the database itself.
10. A damaged, locked or newer database leaves the run visible and the panel disabled.
11. A linked `artifacts` folder or database file is refused.
12. `/_blazor` refuses a foreign `Origin` on the WebSocket and on every fallback transport. The dashboard's own
    address still connects. Checked on a real socket.
13. The dashboard still references neither the CLI nor the sample, and cannot reach `ChildProcess`. Core and
    Workspace reference neither SQLite nor Dapper.
14. A reason with HTML, quotes or SQL is stored and shown as typed, apart from trimmed ends.
15. bUnit covers every row in the states table and the event. A second activation while `Saving` raises nothing.
    A second submission for the same key while the first has not ended adds no row, with the same or the opposite outcome.
16. The whole walkthrough, steps 1 to 5, works in a browser with only the keyboard.
17. Every row in "On the run page" has a test with real evidence files and a real database.

Tests cite the letter, such as `Decisions 18b`.

18. Navigation inside and between runs:
    - a. The Human decision link focuses the panel's heading, with and without a criterion. The next Tab reaches the
      reason. Back returns to the link. With a blocked run, Approve is still reachable and explained, and Reject works.
    - b. Text typed before choosing a criterion, jumping, going Back, refreshing or a failed check is still there.
      There is one panel throughout.
    - c. Opening another key never shows the text or result of the first. Going back to the first key shows its
      unsent text without a result. A reason that was saved never comes back, and the browser stops asking about it
      on any screen, without another action there.
    - d. A result for the first key changes nothing on the second. After returning to the first key while it is being
      saved, nothing else can be submitted for it, the second key can be decided, and new text is kept. When the save
      ends, its row appears in the history without its result or a focus change, and deciding is possible again. The
      same after a save that fails, with the text kept and the notice that it was not saved, also when it failed on another screen. If the evidence was blocked, the verdict, the earlier approval and
      Approve show it without a Refresh.
    - e. With the history unavailable, the link still reaches the heading, the problem is visible and there is no form.
    - f. When the check fails after saving, "Decision saved." and the history problem are both visible, with a gap
      between them.
    - g. Choosing a criterion or jumping takes no snapshot and does not read the history.

    Tests: b to g in `DecisionPageTests` with real files and a real database. Back in a and b, and the gap in f,
    in a browser.
19. The latest decision of each evidence file is read with one query. Without a database the list creates none.
