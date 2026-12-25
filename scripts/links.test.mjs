// Skills and agent 2, in specs/agent-workflow/roles.md. Run with node --test scripts/links.test.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { posix } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));

// Front matter and code blocks have neither links nor headings.
const withoutBlocks = (text) =>
  text.replace(/^---\n[\s\S]*?\n---\n/, "").replace(/^ *(`{3,}|~{3,})[^\n]*\n[\s\S]*?^ *\1[`~]* *$/gm, "");

// The anchors that GitHub gives to the headings that start with #, without emphasis or HTML.
function anchors(text) {
  const names = new Set();
  for (const [, heading] of withoutBlocks(text).matchAll(/^#{1,6} (.*?)(?: +#+)? *$/gm)) {
    const name = heading
      .replace(/\[([^\]]*)\]\([^)]*\)/g, "$1")
      .trim()
      .toLowerCase()
      .replace(/[^\p{L}\p{N}_\- ]/gu, "")
      .replaceAll(" ", "-");
    let unique = name;
    for (let times = 1; names.has(unique); times++) unique = `${name}-${times}`;
    names.add(unique);
  }
  return names;
}

// Inline links, also with a title, and definitions such as [name]: path.
const links = (text) => {
  const prose = withoutBlocks(text).replace(/(?<!`)(`+)(?!`)[^\n]*?(?<!`)\1(?!`)/g, "code");
  const target = String.raw`(?:<([^>\n]+)>|((?:[^\s()<]|\([^\s()]*\))+))`;
  return [
    ...prose.matchAll(new RegExp(String.raw`\]\(\s*${target}(?:\s+["'(][^\n]*?["')])?\s*\)`, "g")),
    ...prose.matchAll(new RegExp(String.raw`^ {0,3}\[[^\]\n]+\]:\s*${target}`, "gm")),
  ].map(([, bracketed, plain]) => bracketed ?? plain);
};

/** @param files the text of each tracked file by path, or null when it is not a document. */
function broken(path, files) {
  // Only what Git tracks exists for a reader, with its exact case. Folders are not tracked, so they come from the paths.
  const folders = new Set(["."]);
  for (const file of files.keys()) for (let folder = posix.dirname(file); folder !== "."; folder = posix.dirname(folder)) folders.add(folder);
  return links(files.get(path)).filter((link) => {
    if (/^([a-z][a-z\d+.-]*:|\/\/)/i.test(link)) return false;
    const [, name, anchor] = /^([^?#]*)(?:\?[^#]*)?(?:#(.*))?$/s.exec(link);
    const file = decodeURIComponent(name);
    const target = !file ? path : posix.join(file.startsWith("/") ? "." : posix.dirname(path), file).replace(/^\/|\/$/g, "") || ".";
    if (!files.has(target)) return !folders.has(target);
    return Boolean(anchor) && files.get(target) !== null && !anchors(files.get(target)).has(decodeURIComponent(anchor));
  });
}

test("every relative link of the documents, skills and agents leads somewhere", () => {
  const tracked = execFileSync("git", ["ls-files", "-z"], { cwd: root, encoding: "utf8" }).split("\0").filter(Boolean);
  const files = new Map(tracked.map((path) => [path, path.endsWith(".md") ? readFileSync(root + path, "utf8") : null]));
  // The files of a recording are kept as the tool wrote them.
  const documents = tracked.filter((path) => path.endsWith(".md") && !path.startsWith("recordings/"));
  for (const path of ["AGENTS.md", ".claude/agents/implementer.md", "specs/agent-workflow/roles.md"]) assert.ok(documents.includes(path), path);
  assert.deepEqual(documents.flatMap((path) => broken(path, files).map((link) => `${path}: ${link}`)), []);
});

const files = (text) =>
  new Map([
    ["docs/a.md", text],
    ["docs/b (1).md", ""],
    ["README.md", "---\n# not a heading\n---\n# One\n## One\n## `code` and [link](x.md) ##\n~~~\n# in a block\n~~~\n"],
    ["src/app.cs", null],
  ]);

test("a link that leads nowhere is reported", () => {
  for (const link of [
    "missing.md", "../readme.md", "../../docs/a.md", "../..", "/missing.md", "../src/app", "<missing.md>", 'missing.md "title"',
    "../README.md#two", "../README.md#one#one", "../README.md#not-a-heading", "../README.md#in-a-block", "#missing",
  ])
    assert.equal(broken("docs/a.md", files(`# Here\n[x](${link})`)).length, 1, link);
  for (const text of ["[x][y]\n\n[y]: missing.md", "````\n```\n````\n[x](missing.md)", "- `code` [x](missing.md) `code`"])
    assert.deepEqual(broken("docs/a.md", files(text)), ["missing.md"], text);
});

test("a link that works, and what is not a link, are allowed", () => {
  for (const text of [
    "[x](../README.md)", "[x](../README.md#one)", "[x](../README.md#one-1)", "[x](../README.md#code-and-link)", "[x](/README.md)",
    "[x](../README.md?plain=1#one)", "[x](b%20(1).md)", "[x](<b (1).md>)", "[x](../src)", "[x](../src/)", "[x](../src/app.cs#L3)", "[x](..)",
    '[x](../README.md "title")', "[x](#here)\n# Here", "[x](https://example.com/a.md)", "[x](vscode-insiders://a)", "[x](//example.com)",
    "`[x](missing.md)`", "``a[0](x) ` ``", "```\n[x](missing.md)\n```", "  ~~~text\n  [x](missing.md)\n  ~~~", "````\n```\n[x](missing.md)\n````",
  ])
    assert.deepEqual(broken("docs/a.md", files(text)), [], text);
});
