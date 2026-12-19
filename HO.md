# VerdictTrail · Session handoff

## Start here

Read [AGENTS.md](AGENTS.md), [M3 handoff](docs/m3-handoff.md), [DESIGN.md](DESIGN.md)
and [Roadmap](ROADMAP.md). Speak Spanish with Santiago. Keep repository content in English.

The approved landing is **live but still local in Git**. Continue in the existing
worktree at `/Users/santictz/.codex/worktrees/b55c/verdict-trail` on
`codex/landing-ai`. The main checkout at `/Users/santictz/Code/verdict-trail`
has the older landing. Keep the worktree until the branch is safely integrated.

- Remote main was verified at `71e4fbc`. PRs #14–18 delivered the read-only M3
  slice, #19 the first landing and #20 the mobile criteria navigation.
- Local commits are `afa25f9` (criteria), `2a4b2f7` (red test), `387840a`
  (implementation), followed by this handoff. No remote branch at handoff.
- Check for drift with `git status -sb`, `git log --oneline main..HEAD` and
  `git ls-remote origin refs/heads/main refs/heads/codex/landing-ai`.

## Approved experience

Keep Switchback logo 1 and the D+ landing. The trail and dashboard share the
same sample selection. Preserve text, symbols, contrast and reduced motion.

| Public sample | Expected behavior |
| --- | --- |
| [Defect](https://verdict-trail-demo.sanfctz.workers.dev/?run=0) | Stop at suite 02 with a red pulse. AC-01 expected 201 and got 409. |
| [Fixed](https://verdict-trail-demo.sanfctz.workers.dev/?run=1) | Complete the trail. All five criteria are ready for human review. |
| [Link removed](https://verdict-trail-demo.sanfctz.workers.dev/?run=2) | Stop at the amber gap. The suite passed but AC-01 is unverified. |

The [agent comparison](https://verdict-trail-demo.sanfctz.workers.dev/#agents)
illustrates changing a test versus fixing the implementation. Automated agent
integration is [planned for M4](docs/m4-verification.md). Run comparison,
missing-link simulation and approval history remain viewer prototypes.

## Deployment and checks

Santiago authorized a separate public test URL with noindex for the landing only.
Worker `verdict-trail-demo` is a manual snapshot. Anyone with the URL can open it.
Keep Bendito untouched. Never publish the viewer, workspace, Git files or evidence.
No automatic sync is configured. M5 launch is a separate decision.

- [Landing criteria](specs/landing/page.md) and [Worker builder](scripts/landing-preview.mjs).
  The builder writes a module to stdout and only packages six allowlisted assets.
  The Cloudflare connector lacked write scope. The initial deployment used the
  authenticated local Cloudflare session. Keep credentials out of the repository.
- Passed on the implementation branch: `bash scripts/check.sh` (175 tests and
  3/3 demo scenarios) and `node --test scripts/landing-preview.test.mjs`.
- Browser checks covered keyboard navigation, static fallback without JavaScript,
  motion at five widths and dashboard contrast at eight widths from 320 to 1440 px.
  All six public assets matched local files. Git, runs and evidence probes returned
  404. The public root returned HTTP 200 with noindex, nofollow at handoff.

## Recommended next steps

1. Review `git diff 71e4fbc..HEAD`. With explicit owner approval, push the
   branch and open a single draft PR. Confirm checks before any authorized merge.
2. Claude Code Opus should review updated main in depth before making changes.
   Follow the [review checklist](docs/m3-handoff.md). Its initial diff ends at
   #18. Include #19, #20 and the D+ changes if merged. Otherwise review D+
   separately in this worktree. Report severity, reproduction and file locations.
3. Discuss automatic preview updates from main with Santiago. This was suggested
   but has not been approved. Keep any deployment workflow scoped to the landing.
4. Agree on the remaining M3 contracts before implementing additional viewer
   features. Santiago owns final review and visual acceptance.
