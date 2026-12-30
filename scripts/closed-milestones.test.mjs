// A closed milestone cannot be the future of anything. Rule in AGENTS.md, Method. Run with node --test scripts/closed-milestones.test.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
const read = (path) => readFileSync(root + path, "utf8");

// They keep old statements as they were written.
const history = [
  "docs/m3-history.md",
  "docs/m4-1-plan.md",
  "docs/design/",
];

const milestone = String.raw`(?:milestone )?(M\d+(?:\.\d+)?)(?![\d.]*\d)`;
const promise = new RegExp(
  [
    String.raw`\b(?:planned|scheduled|deferred|postponed|reserved|left) (?:for|to|until) ${milestone}`,
    String.raw`\bplanned ?[·:—-] ?${milestone}`,
    String.raw`\b(?:defer|postpone|leave)s? (?:[\w-]+ ){1,4}(?:for|to|until) ${milestone}`,
    String.raw`\b(?:arrives?|comes?|coming) in ${milestone}`,
    String.raw`\b(?:waits? (?:for|until)|waiting (?:for|until)|not before) ${milestone}`,
    String.raw`\b(?:how to|before we) start ${milestone}`,
    String.raw`\b(M\d+(?:\.\d+)?)(?![\d.]*\d) (?:will|starts)\b`,
  ].join("|"),
  "gi",
);

// A sentence about a milestone, by its name or by a link to its part of the roadmap, that says it is not finished.
const unfinished = new RegExp(
  String.raw`(?:\]\([^)]*#m(\d+)-[^)]*\)|\bM(\d+(?:\.\d+)?)(?![\d.]*\d))[^.|]{0,40}?\b(?:in progress|not finished|unfinished|what is left)\b`,
  "gi",
);

function closedMilestones(roadmap) {
  const rows = roadmap.matchAll(
    /^\| \[?(M\d+(?:\.\d+)?) · [^|]*\| ([^|]*?) \|/gm,
  );
  return [...rows].filter((row) => row[2] === "Complete").map((row) => row[1]);
}

function promises(text, closed) {
  const plain = text
    .replace(/<[^>]*>/g, " ")
    .replaceAll("&middot;", "·");
  const open = [...plain.replace(/[*_`]/g, "").replace(/\s+/g, " ").matchAll(unfinished)]
    // The anchor of M4.1 is #m41-.
    .filter((found) => closed.some((name) => name.slice(1).replace(".", "") === (found[1] ?? found[2]).replace(".", "")))
    .map((found) => found[0]);
  const words = plain
    .replace(/\](?:\([^)]*\)|\[[^\]]*\])/g, "")
    .replace(/[[\]*_`]/g, "")
    .replace(/\s+/g, " ");
  const later = [...words.matchAll(promise)]
    .filter((found) => closed.includes(found.slice(1).find(Boolean)))
    .map((found) => found[0]);
  return [...later, ...open];
}

test("no document leaves something for a milestone that is complete, or says that it is not finished", () => {
  const closed = closedMilestones(read("ROADMAP.md"));
  assert.ok(closed.includes("M4"), "The table of the roadmap was not understood");

  const paths = execFileSync("git", ["ls-files", "-z"], {
    cwd: root,
    encoding: "utf8",
  })
    .split("\0")
    .filter(
      (path) =>
        /^(?:[^/]+\.md|(?:docs|specs)\/.+\.md|landing\/.+\.(?:html|js))$/.test(
          path,
        ) && !history.some((old) => path.startsWith(old)),
    );
  for (const expected of ["AGENTS.md", "landing/index.html", "specs/landing/page.md"])
    assert.ok(paths.includes(expected), `${expected} was not read`);

  const found = paths.flatMap((path) =>
    promises(read(path), closed).map((text) => `${path}: ${text}`),
  );
  assert.deepEqual(found, []);
});

test("the ways of leaving something for later are recognized", () => {
  for (const text of [
    "Skills and specialized agents arrive in M4.",
    "Label the automated integration as planned\n  for M4.",
    "<div>AI agent workflow <span>Planned · M4</span></div>",
    "Deferred until [M4](../ROADMAP.md#m4-agent-workflow).",
    "It waits for **M4**.",
    "M4 will add it.",
    "<span>Planned ·</span><span>M4</span>",
    "<b>Planned &middot; M4</b>",
    "Planned: M4",
    "Planned for [M4][plan].",
    "Defer publication to M4.",
    "M4 starts after it.",
    "Santiago decides how to start [M4](../ROADMAP.md#m4-agent-workflow).",
    "The [agent workflow](ROADMAP.md#m4-agent-workflow) is in progress.",
    "The [roadmap](ROADMAP.md#m4-agent-workflow) shows\n  what is left.",
    "**M4** is still in progress.",
  ])
    assert.equal(promises(text, ["M4"]).length, 1, text);
});

test("open milestones and plain mentions are allowed", () => {
  for (const text of [
    "Planned for M5.",
    "Planned for M4.1.",
    "`review-record` saves reviews since M4.",
    "M4 is complete.",
    "The M4 verification plan",
    "The dashboard was read-only until M4.",
    "It came with M4, and `replay` ships in M4.",
    "Planned for m4.example.",
    "The [public release](ROADMAP.md#m5-public-release) is in progress.",
    "The [agent workflow](ROADMAP.md#m4-agent-workflow) closed. M5 is in progress.",
  ])
    assert.deepEqual(promises(text, ["M4"]), [], text);
});
