// Skills and agent 2, in specs/agent-workflow/roles.md. Run with node --test scripts/links.test.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { existsSync, readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { posix } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
const read = (path) => readFileSync(root + path, "utf8");
const withoutCode = (text) => text.replace(/^```[\s\S]*?^```/gm, "");

// The anchors that GitHub gives to the headings.
function anchors(text) {
  const seen = new Map();
  return [...withoutCode(text).matchAll(/^#+ (.*)$/gm)].map(([, heading]) => {
    const name = heading
      .replace(/\[([^\]]*)\]\([^)]*\)/g, "$1")
      .trim()
      .toLowerCase()
      .replace(/[^\p{L}\p{N}_\- ]/gu, "")
      .replaceAll(" ", "-");
    const times = seen.get(name) ?? 0;
    seen.set(name, times + 1);
    return times === 0 ? name : `${name}-${times}`;
  });
}

function broken(path) {
  return [...withoutCode(read(path)).matchAll(/\]\(([^)\s]+)\)/g)]
    .map(([, link]) => link)
    .filter((link) => !/^[a-z]+:/i.test(link))
    .filter((link) => {
      const [file, anchor] = link.split("#");
      const target = file ? posix.join(posix.dirname(path), file) : path;
      if (!existsSync(root + target)) return true;
      return Boolean(anchor) && target.endsWith(".md") && !anchors(read(target)).includes(anchor);
    })
    .map((link) => `${path}: ${link}`);
}

test("every relative link of the documents, skills and agents leads somewhere", () => {
  // The files of a recording are kept as the tool wrote them.
  const paths = execFileSync("git", ["ls-files", "-z", "--", "*.md"], { cwd: root, encoding: "utf8" })
    .split("\0")
    .filter((path) => path && !path.startsWith("recordings/"));
  assert.ok(paths.includes("AGENTS.md"));
  assert.deepEqual(paths.flatMap(broken), []);
});
