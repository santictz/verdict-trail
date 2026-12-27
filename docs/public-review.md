# Review of what is already public

The repository became public before the review that the [roadmap](../ROADMAP.md#m5-public-release) asked for "before changing
visibility". This is that review, slice 1 of [M4.1](m4-1-plan.md). What changed later is [below](#before-the-launch).

**Reviewed on 2026-12-25**, by Claude Code, up to `6fbdadf`: every branch on GitHub and the commits of its 71 pull requests, also
those that never reached `main`. That is 511 commits and 1,392 files in all their versions.

**Result.** The searches and readings below found no keys, tokens or passwords in use, and no employer or client material. Findings with private data went only to Santiago.
On 2026-12-25 Santiago decided on each one: the history stays as it is, because rewriting it would change every SHA that the evidence and the
reviews name, and old pull requests would still show the data.

| What | How | Result |
| --- | --- | --- |
| Files and commit messages of the whole history | Search for the forms of common tokens and private keys, values assigned to names such as `password` or `secret`, emails, home folders and names of computers | No secrets. The tests have invented tokens, some of them built from parts, which a search for the complete form does not find |
| Authors of the commits | Read the names and emails. There are no tags | Reported to Santiago |
| Material that is not ours | Search for words such as "copyright", "confidential", "employer" and "copied from", and read the list of web addresses and of file types | Nothing found except the text of the license. A copy that does not say where it comes from would not be found |
| Test reports in `fixtures/` and in the recording | Read the user, computer and path fields | The ones in `fixtures/` are synthetic. The recorded ones are unmodified, from a container with neutral names |
| Images | Looked at all of them and read their metadata | Synthetic data only, no metadata |
| Descriptions, comments and reviews of the pull requests, also on lines of code. There are no issues | The same searches | No secrets. Some comments name temporary folders |
| Evidence that CI uploads | One sample | Only names of the GitHub computer |
| License | Compared [Apache-2.0](../LICENSE) with the README, and read the license that each of the 91 restored NuGet packages declares | They agree. 77 packages are MIT and 14 Apache-2.0. None is copied into the repository |
| Public preview of the landing | Compared its six files with `main` | Identical |
| Releases, wiki, pages and forks | Listed on GitHub | None |

**Not checked.** The logs of the CI runs and the rest of their uploaded evidence, and the licenses of what the scripts and CI use
without copying it: Playwright, GitHub Actions and the .NET SDK. A search finds only the forms that it looks for.
Neon reviewed this record, but nobody else has repeated the searches.

## Before the launch

**Reviewed on 2026-12-27**, by Claude Code: what changed from `6fbdadf` to `fb0f185`, which is 247 commits, and the pull requests from #70 to #98.

**Result.** The searches and readings below found no keys, tokens or passwords in use, no home folder of a person and no employer or client material. The decision of
2026-12-25 about the history still applies to the names and emails of the authors, which are the same.

| What | How | Result |
| --- | --- | --- |
| Lines added in the 247 commits, also those that are no longer in `main` | Search for the forms of common tokens and private keys, values assigned to names such as `password` or `token`, emails, home folders and words such as "confidential" and "employer" | Only code, invented addresses and the text of a license |
| Authors of the commits | Read the names and emails. There are no tags | No new person. One commit is of a synthetic author |
| Images | Looked at the 42 versions in reduced size, and read their metadata | Synthetic data only. Four have a color profile, and none has other metadata |
| Descriptions and comments of the pull requests. There are no comments on lines of code and no issues | The search for tokens, emails and local paths | Only invented addresses |
| CI | The evidence and the log of one run | Names of the GitHub computer only |
| License | The license that each of the 89 restored packages of the projects declares, and the [notices](../src/verdict-trail-cli/third-party-notices.txt) of the package | 75 are MIT and 14 Apache-2.0. The package has parts of others, and the notices list them with their licenses |
| Public preview of the landing | Compared `index.html` with `main` | It is older than `main`. It still asks search engines not to list it |
| Releases, tags and forks | Listed on GitHub | None |
| The name `verdict-trail` on nuget.org | Asked for its versions | Free |

**Not checked.** The other logs and evidence of CI, and the text of the images at full size. A search finds only the forms that it looks for. Nobody else has repeated it.
