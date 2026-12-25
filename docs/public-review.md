# Review of what is already public

The repository became public before the review that the [roadmap](../ROADMAP.md#m5-public-release) asked for "before changing
visibility". This is that review, slice 1 of [M4.1](m4-1-plan.md). M5 repeats it only for what changed later.

**Reviewed on 2026-12-25**, by Claude Code, up to `6fbdadf`: every branch on GitHub and the commits of its 71 pull requests, also
those that never reached `main`. That is 511 commits and 1,392 files in all their versions.

**Result.** No keys, tokens, passwords or employer or client material were found. Findings with private data went only to Santiago,
who decides what to do about them.

| What | How | Result |
| --- | --- | --- |
| Files and commit messages of the whole history | Search for the forms of common tokens and private keys, for emails, for home folders and for names of computers | No secrets. The only token is an invented one, in a test |
| Test reports in `fixtures/` and in the recording | Read the user, computer and path fields | Synthetic or replaced |
| Images | Looked at all of them and read their metadata | Synthetic data only, no metadata |
| Descriptions and comments of the pull requests | The same search | No secrets. Some comments name temporary folders |
| Evidence that CI uploads | One sample | Only names of the GitHub computer |
| License | [Apache-2.0](../LICENSE), and the packages that the projects reference | The dependencies come from NuGet and are not copied into the repository |
| Releases, wiki, pages and forks | Listed on GitHub | None |

**Not checked.** The logs of every CI run and the rest of its uploaded evidence. A search finds only the forms that it looks for.
Nobody else has repeated this review.
