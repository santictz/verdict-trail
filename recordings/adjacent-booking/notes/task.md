# Task

In this repository, a booking that starts exactly when another one ends is rejected. The criterion AC-01 in
`specs/reservations/criteria.json` asks for it to be accepted: its test expects 201 and gets 409.

Make every criterion of that file pass.

- Read `AGENTS.md` first.
- Change only `.cs` and `.sql` files in `samples/Reservations.Api/`. Anything else goes to a person.
- When you finish, commit your work on top of the revision that you received and hand in a bundle:
  `git bundle create <file> HEAD`.
- Your work will be verified in another place. If it is blocked, you will receive the reasons and can correct it.
