# Motion on the landing

This is the history of the first animation. On 2026-12-26 the [five tracks](../DESIGN.md) replaced the painted trail and its walk, and the
[page spec](../specs/landing/page.md#the-tracks-that-fill-with-the-scroll) has the motion of today.

The visual pilot was optional and waited for after M5. On 2026-12-25 Santiago asked for it before M5, with a wider goal: an
animation along the painted trail that also makes the product easier to understand.

## How it was chosen

Claude Code and Gemini made prototypes over a copy of the landing, and Santiago compared five in a private page.

| Santiago said | What it became |
| --- | --- |
| A brush that goes on after a blocked trail makes no sense | Nothing advances past the obstacle |
| The mist feels incomplete without somebody in it | A person with a lantern, whose light clears it |
| Green marks after a failed criterion are confusing | What is further on stays without a mark |
| Say what each circle means, and make the person less of a doll | Names, a key, and a walk where the steps follow the ground |
| Paint the pictures further down with the scroll | The three pictures of the workflow |

Gemini then reviewed the chosen one. Its findings on pace, the wording of the empty circles, the size of the person, the labels on
a phone and reduced motion are fixed. "Approval unavailable" stays, because the card uses the same words.

## Limits

- In Fixed the climb is faster than the steps, so the feet slide a little.
- Transitions.dev, which the pilot suggested, was not used. The page has no new dependency.
- The sample, the evidence, the CLI and the dashboard did not change.
