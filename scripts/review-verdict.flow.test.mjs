// Runs the steps of the workflow against a fake GitHub that remembers its statuses.
// Contract in specs/agent-workflow/review-verdict.md. Run with node --test scripts/review-verdict.flow.test.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import {
  chmodSync,
  mkdtempSync,
  readFileSync,
  rmSync,
  writeFileSync,
} from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("..", import.meta.url));
const workflow = readFileSync(
  join(root, ".github/workflows/review-verdict.yml"),
  "utf8",
);
const owner = "santictz";
const first = "a".repeat(40);
const last = "b".repeat(40);
const verdict = (result, sha = last) =>
  `Findings.\n\nVERDICT: ${result}\nHEAD: ${sha}\n`;

const fakeGh = `#!${process.execPath}
const { readFileSync, writeFileSync } = require("node:fs");
const file = process.env.FAKE_GITHUB;
const github = JSON.parse(readFileSync(file, "utf8"));
const args = process.argv.slice(3);
const url = new URL(args[0], "https://github.test/");
const path = url.pathname.split("/").slice(4).join("/");
const save = () => writeFileSync(file, JSON.stringify(github));
const fail = (message) => { save(); console.error(message); process.exit(1); };
github.requests = (github.requests ?? 0) + 1;
const failing = github.failures > 0 && github.requests >= (github.failFrom ?? 0) && new RegExp(github.failOn).test(path);
if (failing) github.failures--;
// With answersLost, GitHub saves the status and only its answer fails.
if (failing && !(github.answersLost && path.startsWith("statuses/"))) fail("HTTP 503");
const page = (items) => {
  const size = Number(url.searchParams.get("per_page") ?? 30);
  const number = Number(url.searchParams.get("page") ?? 1);
  return items.slice((number - 1) * size, number * size);
};
const pull = (number) => github.pulls.find((item) => item.number === Number(number));
if (path.endsWith("comments") && github.deletions?.[0]?.beforePage === Number(url.searchParams.get("page"))) {
  github.pulls[0].comments.splice(1, github.deletions.shift().count);
}
let match, answer;
if (path === "pulls") answer = page(github.pulls.filter((item) => item.state === "open"));
else if ((match = /^pulls\\/(\\d+)$/.exec(path))) answer = pull(match[1]);
else if ((match = /^pulls\\/(\\d+)\\/commits$/.exec(path))) answer = page(pull(match[1]).commits.map((sha) => ({ sha })));
else if ((match = /^issues\\/(\\d+)\\/comments$/.exec(path))) answer = page(pull(match[1]).comments);
else if ((match = /^commits\\/(\\w+)\\/statuses$/.exec(path))) {
  answer = page(github.statuses.filter((item) => item.sha === match[1]).reverse());
  github.burst = github.burstAfterRead ?? 0;
  delete github.burstAfterRead;
}
else if (/^compare\\//.test(path)) answer = github.comparison;
else if ((match = /^statuses\\/(\\w+)$/.exec(path))) {
  const status = { sha: match[1], creator: { login: "github-actions[bot]" } };
  args.forEach((arg, index) => {
    if (arg !== "--raw-field") return;
    const [key, ...value] = args[index + 1].split("=");
    status[key] = value.join("=");
  });
  if (status.state === "success" && github.refusedSuccesses > 0) {
    github.refusedSuccesses--;
    fail("HTTP 503");
  }
  // Other runs that write between the read and this write.
  const used = () => github.statuses.filter((item) => item.sha === status.sha && item.context === status.context).length;
  for (; github.burst > 0; github.burst--) if (used() < 1000) github.statuses.push({ ...status, state: "pending" });
  if (used() >= 1000) fail("HTTP 422");
  github.statuses.push(status);
  if (status.state === "success" && github.opensAfterSuccess) {
    github.pulls.push(github.opensAfterSuccess);
    delete github.opensAfterSuccess;
  }
  if (status.state === "success" && github.commentAfterSuccess) {
    github.pulls[0].comments.push(github.commentAfterSuccess);
    delete github.commentAfterSuccess;
  }
  if (status.state === "success" && github.failsAfterSuccess) {
    Object.assign(github, { failOn: github.failsAfterSuccess, failures: 1 });
  }
  if (failing || (status.state === "success" && github.loseSuccess)) fail("The connection was closed");
  answer = {};
} else fail("Unexpected request: " + path);
save();
if (args.includes("--jq")) console.log(answer.head.sha);
else if (!args.includes("--silent")) console.log(JSON.stringify(answer));
`;

// The commands of the workflow, in order. The checkout is not one of them.
function commands() {
  const lines = workflow.split("\n");
  return lines.flatMap((line, index) => {
    const found = /^( *)(?:- )?run: (.*)$/.exec(line);
    if (!found) return [];
    if (found[2] !== "|") return [found[2]];
    const block = [];
    for (const next of lines.slice(index + 1)) {
      if (next.trim() && next.search(/\S/) <= found[1].length) break;
      block.push(next);
    }
    return [block.join("\n")];
  });
}

const pull = (number, ...bodies) => ({
  number,
  state: "open",
  head: { sha: last },
  commits: [first, last],
  comments: bodies.map((body) => ({ body, user: { login: owner } })),
});

function github(t, ...pulls) {
  const folder = mkdtempSync(join(tmpdir(), "review-verdict-"));
  t.after(() => rmSync(folder, { recursive: true }));
  const file = join(folder, "github.json");
  const write = (name, text) => {
    writeFileSync(join(folder, name), text);
    chmodSync(join(folder, name), 0o755);
  };
  write("gh", fakeGh);
  write("sleep", "#!/bin/sh\n");
  const state = { pulls, statuses: [], failures: 0 };
  return {
    state,
    run(number) {
      writeFileSync(file, JSON.stringify(state));
      const env = {
        ...process.env,
        PATH: folder + ":" + process.env.PATH,
        FAKE_GITHUB: file,
        GITHUB_REPOSITORY: owner + "/verdict-trail",
        NUMBER: String(number),
      };
      const failed = commands().some(
        (command) =>
          spawnSync("bash", ["-e", "-c", command], { cwd: root, env })
            .status !== 0,
      );
      for (const key of Object.keys(state)) delete state[key];
      Object.assign(state, JSON.parse(readFileSync(file, "utf8")));
      return !failed;
    },
    status: (sha = last) =>
      state.statuses.findLast(
        (item) => item.sha === sha && item.context === "review-verdict",
      )?.state,
  };
}

const comment = (body, login = owner) => ({ body, user: { login } });

test("a PASS on the last commit is published", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  assert.ok(hub.run(1));
  assert.equal(hub.status(), "success");
});

test("a later FAIL replaces a PASS, however it is written", (t) => {
  for (const line of [
    "VERDICT: FAIL",
    "VERDICT FAIL",
    "VERDICT： FAIL",
    "VEREDICTO - FAIL",
  ]) {
    const hub = github(t, pull(1, verdict("PASS")));
    hub.run(1);
    hub.state.pulls[0].comments.push(comment(`${line}\nHEAD: ${last}`));
    hub.run(1);
    assert.equal(hub.status(), "failure", line);
  }
});

test("a request that fails for a moment does not keep an earlier success", (t) => {
  for (const failOn of ["^pulls/1$", "^statuses/", "comments$", "^pulls$"]) {
    const hub = github(t, pull(1, verdict("PASS")));
    hub.run(1);
    hub.state.pulls[0].comments.push(comment(verdict("FAIL")));
    Object.assign(hub.state, { failOn, failures: 1 });
    hub.run(1);
    assert.notEqual(hub.status(), "success", failOn);
  }
});

test("the earlier status is withdrawn before the checkout", () => {
  const withdraw = workflow.indexOf("state=pending");
  assert.ok(withdraw > 0 && withdraw < workflow.indexOf("actions/checkout"));
});

test("the last status that GitHub allows is never a success", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  const used = { sha: last, context: "review-verdict", state: "pending" };
  for (const count of [100, 997, 998, 999]) {
    hub.state.statuses = Array(count).fill(used);
    hub.run(1);
    assert.notEqual(hub.status(), "success", String(count));
  }
});

test("two open pull requests with the same commit do not share a success", (t) => {
  const hub = github(t, pull(1, verdict("PASS")), pull(2, verdict("FAIL")));
  hub.run(2);
  hub.run(1);
  assert.notEqual(hub.status(), "success");
});

test("a pull request that opens during the run is seen", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  hub.state.opensAfterSuccess = pull(2, verdict("FAIL"));
  hub.run(1);
  assert.notEqual(hub.status(), "success");
});

test("a success does not stay if it cannot be checked again", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  hub.state.failsAfterSuccess = "comments$";
  assert.equal(hub.run(1), false);
  assert.notEqual(hub.status(), "success");
});

test("a closed pull request does not decide for an open one", (t) => {
  const hub = github(t, pull(1, verdict("PASS")), pull(2, verdict("FAIL")));
  hub.state.pulls[0].state = "closed";
  hub.run(1);
  assert.equal(hub.status(), "failure");
  hub.state.pulls[0].state = "open";
  hub.state.pulls[1].state = "closed";
  hub.run(2);
  assert.equal(hub.status(), "success");
});

test("an accepted risk ends with the comment of the owner", (t) => {
  const risk = verdict("RISK-ACCEPTED");
  const hub = github(t, pull(1, verdict("FAIL"), risk));
  hub.run(1);
  assert.equal(hub.status(), "success");
  hub.state.pulls[0].comments.splice(1, 1, comment(risk, "someone"));
  hub.run(1);
  assert.equal(hub.status(), "failure");
});

// The limit of the contract: GitHub refuses the five tries, or the run is cancelled before the first one.
test("a status that cannot be withdrawn fails the run", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  hub.run(1);
  hub.state.pulls[0].comments.push(comment(verdict("FAIL")));
  Object.assign(hub.state, { failOn: "^statuses/", failures: 5 });
  assert.equal(hub.run(1), false);
  assert.ok(hub.run(1));
  assert.equal(hub.status(), "failure");
});

for (const [title, failure] of [
  ["four failures in a row", { failures: 4, failOn: "" }],
  // Here five or more are not a limit, because each status is saved.
  [
    "five lost answers in a row",
    { failures: 5, failOn: "^statuses/", answersLost: true },
  ],
  [
    "only lost answers",
    { failures: 1000, failOn: "^statuses/", answersLost: true },
  ],
]) {
  test(`${title}, from any request, never leave a wrong success`, (t) => {
    const fail = comment(verdict("FAIL"));
    const check = (failFrom, prepare) => {
      const hub = github(t, pull(1, verdict("PASS")));
      hub.run(1);
      Object.assign(hub.state, {
        ...failure,

        failFrom,
        requests: 0,
      });
      prepare(hub.state);
      hub.run(1);
      assert.notEqual(hub.status(), "success", `from request ${failFrom}`);
      return hub.state.requests < failFrom;
    };
    for (const prepare of [
      (state) => state.pulls[0].comments.push(fail),
      (state) => (state.commentAfterSuccess = fail),
    ]) {
      let failFrom = 1;
      while (!check(failFrom, prepare)) failFrom++;
      assert.ok(failFrom > 5);
    }
  });
}

test("a success whose fifth try is saved without an answer is withdrawn", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  hub.state.refusedSuccesses = 4;
  hub.state.commentAfterSuccess = comment(verdict("FAIL"));
  hub.state.loseSuccess = true;
  hub.run(1);
  assert.equal(hub.state.refusedSuccesses, 0);
  assert.equal(hub.state.pulls[0].comments.length, 2);
  const states = hub.state.statuses.map((item) => item.state);
  assert.deepEqual(states, ["pending", "success", "pending"]);
});

test("comments deleted during the run cannot hide the last verdict", (t) => {
  const others = Array(199).fill("Hello");
  const hub = github(t, pull(1, verdict("PASS"), ...others, verdict("FAIL")));
  for (const item of hub.state.pulls[0].comments.slice(1, 200)) {
    item.user = { login: "someone" };
  }
  hub.state.deletions = [
    { beforePage: 3, count: 1 },
    { beforePage: 2, count: 100 },
  ];
  hub.run(1);
  assert.notEqual(hub.status(), "success");
});

test("a list of open pull requests that may be incomplete never gives a success", (t) => {
  const others = Array.from({ length: 99 }, (_, i) => ({
    ...pull(i + 2),
    head: { sha: "f".repeat(40) },
  }));
  const hub = github(t, pull(1, verdict("PASS")), ...others);
  hub.run(1);
  assert.equal(hub.status(), "failure");
});

test("a success can be withdrawn after 890 statuses written at once", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  const used = { sha: last, context: "review-verdict", state: "pending" };
  // With the first pending there are 99, the most that allows a success.
  hub.state.statuses = Array(98).fill(used);
  hub.state.burstAfterRead = 890;
  hub.state.commentAfterSuccess = comment(verdict("FAIL"));
  hub.run(1);
  const states = hub.state.statuses.map((item) => item.state);
  assert.equal(states.length, 991);
  assert.deepEqual(states.slice(-2), ["success", "failure"]);
});

test("a commit with 100 statuses never gets a success", (t) => {
  const hub = github(t, pull(1, verdict("PASS")));
  const used = { sha: last, context: "review-verdict", state: "pending" };
  hub.state.statuses = Array(99).fill(used);
  hub.run(1);
  const states = hub.state.statuses.slice(99).map((item) => item.state);
  assert.deepEqual(states, ["pending", "failure"]);
});

test("a comment of someone else never shares the queue of the owner", () => {
  const group = /^concurrency:\n(?: +#.*\n)* +group: (.+)$/m.exec(workflow)[1];
  assert.match(group, /github\.event\.comment\.user\.login/);
});
