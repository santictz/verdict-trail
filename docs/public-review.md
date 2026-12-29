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
| Messages of the commits | The same search | Nothing found |
| Test reports added in `fixtures/` | Read the user, computer and path fields | They have none |
| Material that is not ours | Search for "copyright" and "copied from", and read the list of web addresses and of file types | The fonts, with their license next to them, and the GitHub mark in the landing, as a link to the repository. The mark is a trademark of GitHub and the notices do not name it. A copy that does not say where it comes from would not be found |
| Authors of the commits | Read the names and emails. There are no tags | No new person. One commit is of a synthetic author |
| Images | Looked at the 42 versions in reduced size, and read their metadata. Read the text of 14 captures of the dashboard, at least one of each view, and of every frame of the two GIFs | Only data of the demo in what was read. Four have a color profile, and none has other metadata |
| Descriptions and comments of the pull requests. There are no formal reviews, comments on lines of code or issues: the reviews are comments | The search for tokens, emails and local paths | Only invented addresses |
| CI | The evidence and the log of one run | Names of the GitHub computer only |
| License | The license that each of the 89 restored packages of the projects declares, and the [notices](../src/verdict-trail-cli/third-party-notices.txt) of the package | 75 are MIT and 14 Apache-2.0. The package has parts of others, and the notices list them with their licenses. Stryker.NET 5.2.0, which the scripts restore apart, is Apache-2.0 |
| Public preview of the landing | Compared its 14 files with `main`, and asked for four paths that it must not serve | `index.html` and `verdict-trail-tracks.js` are older than `main`, and the rest are the same. The four paths answer 404. It still asks search engines not to list it |
| Releases, tags and forks | Listed on GitHub | None |
| The name `verdict-trail` on nuget.org | Asked for its versions | Free |

**Not checked.** The other logs and evidence of CI. The small text of the other captures, which were seen only in reduced size. What the fonts have inside, beyond a search for
names and folders. The licenses of the test frameworks that some tests restore apart, and of Blender, NumPy and Pillow, which made the images and are not copied here.
A search finds only the forms that it looks for. Nobody else has repeated it.

**After `fb0f185`.** On the same day, Claude Code repeated part of it for the 35 commits up to `9a1f0ad`, which was the first release candidate, and the pull requests from #99 to #101:

- The search of the lines added, of the messages, and of the descriptions and comments of those pull requests found nothing private. It found only the text of this review.
- No package, license or test report changed. Four images of the landing did. They show only the tracks, and a search for the names of the common metadata found none.
- Three commits have Claude as their author, with the public address of Anthropic. No other name is new.
- The package has local paths only in three files of SQLite, as their author published them. There are still no releases or forks, and the name is free on nuget.org.

Not repeated: the logs of CI, the licenses of the restored packages, which did not change, and the public preview.

**After `9a1f0ad`.** On 2026-12-28, Claude Code repeated the search for the 9 commits up to `8d75f61`, which is the second release candidate, and for pull request #102. It found nothing private. No package,
license, image or test report changed, and all the commits have Santiago as their author. The new package was searched again: it has the same list of files as the first one, with other contents, and no path of the computer that built it. There were no
releases, tags or forks, and the name was still free on nuget.org. The logs of CI, the licenses of the restored packages and the public preview were not looked at again.

That commit is the one of `0.3.0-preview.1`, published on 2026-12-28. What changes after it is reviewed again before the next version.

**After `8d75f61`.** On 2026-12-28, Claude Code repeated the search for the 101 commits up to `7752d4d`, which is the commit of `0.3.0-preview.2`, and for pull requests #103 to #114. It found nothing private. The package has the same list of
files as the one before, and local paths only in the files of SQLite. The share image of the landing has no metadata. All the commits have Santiago as their author, no library changed, and there were no releases, tags or forks. The logs of CI,
the licenses of the restored packages and the public preview were not looked at again.

**After `7752d4d`.** On 2026-12-28, Claude Code repeated the search for the 20 commits up to `cc0c545`, which is the commit of `0.3.0-preview.3`, and for pull requests #115, #116, #117 and #119. It found nothing private. The package has the same list of
files as the one before, and local paths only in the files of SQLite. All the commits have Santiago as their author, no library changed, and there were no releases, tags or forks. The logs of CI, the licenses of the restored packages and the public
preview were not looked at again. Pull requests #118 and #120, about the landing, came after that commit and are not in this review.
