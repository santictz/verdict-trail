// specs/dashboard/decisions.md, 18h to 18l: saves that end after the evidence changed, in real browsers.
// It edits files, so it only accepts a disposable clone where `demo` already ran. It builds and starts the dashboard there,
// and only that process gets a Git that waits at `git --no-optional-locks status --porcelain` when it is told to.
//
//   PLAYWRIGHT=/path/to/node_modules/playwright/index.mjs node scripts/late-decisions.mjs /path/to/clone [chromium|webkit] [text]
//
// With a text, only the scenarios that have it in their name run.
import { spawn, spawnSync, execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import * as fs from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { DatabaseSync } from "node:sqlite";
import { setTimeout as sleep } from "node:timers/promises";
import { fileURLToPath } from "node:url";

const [clone, only, wanted = ""] = [process.argv[2] && fs.realpathSync(process.argv[2]), process.argv[3], process.argv[4]];
if (!clone || clone === fs.realpathSync(resolve(fileURLToPath(import.meta.url), "../..")))
  throw Error("Pass a disposable clone, not the checkout that you work in.");
const playwright = await import(process.env.PLAYWRIGHT ?? "playwright");

const home = "http://127.0.0.1:5188/";
const runs = join(clone, "artifacts/runs");
const database = join(clone, "artifacts/decisions.db");
const code = join(clone, "README.md");
const original = fs.readFileSync(code);
const failures = [];
let checks = 0;
let scenarios = 0;
const check = (ok, label) => { checks++; if (!ok) failures.push(label); };

const until = async (test, label) => {
  for (let attempt = 0; attempt < 400; attempt++) {
    if (await test()) return;
    await sleep(25);
  }
  throw Error(`Timed out: ${label}`);
};

// Each armed gate stops one `status`, in order. The rest of Git is untouched.
const gates = fs.mkdtempSync(join(tmpdir(), "verdict-trail-gates-"));
const git = execFileSync("which", ["git"], { encoding: "utf8" }).trim();
fs.mkdirSync(join(gates, "bin"));
fs.writeFileSync(join(gates, "bin/git"), `#!/bin/bash
if [[ "$*" == "--no-optional-locks status --porcelain" ]]; then
  for gate in "${gates}"/armed-*; do
    name="\${gate##*/armed-}"
    mv "$gate" "${gates}/held-$name" 2>/dev/null || continue
    while [[ -e "${gates}/held-$name" ]]; do sleep 0.02; done
    [[ -e "${gates}/fail-$name" ]] && { echo "fatal: simulated failure" >&2; exit 128; }
    break
  done
fi
exec "${git}" "$@"
`, { mode: 0o755 });
let last = 100;
const arm = () => {
  const name = ++last;
  fs.writeFileSync(join(gates, `armed-${name}`), "");
  return {
    held: () => until(() => fs.existsSync(join(gates, `held-${name}`)), `gate ${name} was not reached`),
    release: ({ fail = false } = {}) => {
      if (fail) fs.writeFileSync(join(gates, `fail-${name}`), "");
      fs.rmSync(join(gates, `held-${name}`));
    },
  };
};

const example = fs.globSync("*/evidence*.json", { cwd: runs }).filter(path => !path.startsWith("late-"))
  .map(path => ({ path, text: fs.readFileSync(join(runs, path), "utf8") })).find(({ path, text }) => {
    const evidence = JSON.parse(text);
    return !path.includes("missing") && evidence.source !== "imported" && !evidence.subject?.variant?.includes("fault");
  });
if (!example) throw Error("Run `demo` in the clone first.");

// The same evidence with other white space at the end is another file. Each scenario has its own key, also when the script
// runs again over the same database.
const mark = Date.now().toString(2).replaceAll("0", " ").replaceAll("1", "\n");
let copies = 0;
const newRun = () => {
  const folder = join(runs, `late-${++copies}`);
  fs.mkdirSync(folder, { recursive: true });
  const text = example.text + mark + "\t".repeat(copies);
  fs.writeFileSync(join(folder, "evidence.json"), text);
  return { key: createHash("sha256").update(text).digest("hex"), file: join(folder, "evidence.json"), folder };
};
const removeCopies = () =>
  fs.globSync("late-*", { cwd: runs }).forEach(folder => fs.rmSync(join(runs, folder), { recursive: true }));
const rows = key => {
  if (!fs.existsSync(database) || fs.statSync(database).size === 0) return "";
  const connection = new DatabaseSync(database, { readOnly: true });
  try {
    // The dashboard can be writing. A lock that lasts longer still fails.
    connection.exec("PRAGMA busy_timeout = 5000");
    if (!connection.prepare("SELECT 1 FROM sqlite_schema WHERE name = 'decisions'").get()) return "";
    return connection.prepare("SELECT id, outcome, reason FROM decisions WHERE evidence_sha256 = ? ORDER BY id").all(key)
      .map(row => `${row.id} ${row.outcome} ${row.reason}`).join("\n");
  } finally { connection.close(); }
};

async function walk(name) {
  const browser = await playwright[name].launch();
  const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
  const page = await context.newPage();
  page.setDefaultTimeout(10_000);
  const errors = [];
  page.on("pageerror", error => errors.push(error.message));
  page.on("console", message => { if (message.type() === "error") errors.push(message.text()); });

  // A slow connection: what the server sends waits, in order, and the page can still send.
  // It can also start at the first message that moves the focus, which is then already on its way. The names on the left are the
  // ones of Blazor. A screen moves the focus when it opens, and some move it again when their runs are there.
  const wire = { paused: false, at: null, queue: [] };
  const opens = /domWrapper\.focusBySelector|verdictTrail\.focusTitle/;
  const moves = /domWrapper\.focus(?!BySelector)|verdictTrail\.(moveFocus|arrive)/;
  await page.routeWebSocket(/\/_blazor(\?|$)/, route => {
    const server = route.connectToServer();
    server.onMessage(data => {
      wire.paused ||= wire.at !== null && wire.at.test(Buffer.from(data).toString("latin1"));
      if (wire.paused) wire.queue.push({ text: Buffer.from(data).toString("latin1"), send: () => route.send(data) });
      else route.send(data);
    });
  });
  const deliver = () => {
    wire.paused = false;
    wire.at = null;
    for (const { send } of wire.queue.splice(0)) send();
  };

  // Where the focus went, also for a moment, and how many times the page asked for it.
  await page.addInitScript(() => {
    const name = element => `${element.tagName} ${element.innerText ?? ""}`.replace(/\s+/g, " ").trim();
    globalThis.focusLog = { moves: [], asked: [] };
    addEventListener("focusin", event => focusLog.moves.push(name(event.target)), true);
    const focus = HTMLElement.prototype.focus;
    HTMLElement.prototype.focus = function (...options) {
      // Blazor also asks for the element that it has just removed, which moves nothing.
      if (this.isConnected) focusLog.asked.push(name(this));
      return focus.apply(this, options);
    };
  });
  const watch = () => page.evaluate(() => { focusLog.moves = []; focusLog.asked = []; });

  let scenario = "";
  const that = (ok, label) => check(ok, `${name}, ${scenario}: ${label}`);
  const row = key => page.locator(`a.run[href="/runs/${key}"]`);
  const notice = page.locator("#earlier-decision");
  const badge = page.locator(".summary .badge");
  const reason = page.locator("#decision-reason");
  const approve = page.locator("button.approve");
  const refresh = page.locator(".refresh");
  const title = page.locator("main h1");
  const text = async target => (await target.innerText()).replace(/\s+/g, " ").trim();
  // A hidden panel still has its text.
  const told = async () => await notice.isVisible() && /was not saved/.test(await text(notice));
  const settled = (test, label) => until(test, `${name}, ${scenario}: ${label}`);

  const open = async (key, wait = "button.approve") => {
    await page.goto(`${home}runs/${key}`);
    await page.locator(wait).first().waitFor();
    await page.waitForFunction(() => globalThis.Blazor !== undefined);
  };
  const reject = page.locator("button.reject");
  const decide = async (value, button = approve) => { await reason.fill(value); await button.click(); };
  const has = target => target.evaluate(element => element === document.activeElement);
  const seen = target => target.evaluate(element => element.checkVisibility({ opacityProperty: true, visibilityProperty: true }) &&
    element.getBoundingClientRect().height > 0);

  // The dashboard has its own theme and does not follow the system. A click from the page leaves the focus where it is.
  const setTheme = async theme => {
    const isDark = () => page.locator(".shell").evaluate(element => element.classList.contains("dark"));
    if (await isDark() !== (theme === "dark")) await page.locator("button.theme").evaluate(button => button.click());
    await settled(async () => await isDark() === (theme === "dark"), `the ${theme} theme`);
    backgrounds[theme] = await page.locator(".shell").evaluate(element => getComputedStyle(element).backgroundColor);
  };
  const backgrounds = {};

  // The same state at the three widths and in both themes.
  const look = async (label, ...targets) => {
    for (const theme of ["light", "dark"]) {
      await setTheme(theme);
      for (const width of [360, 1024, 1440]) {
        await page.setViewportSize({ width, height: 900 });
        that(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), `${label} scrolls sideways at ${width} ${theme}`);
        for (const target of targets) that(await seen(target), `${label} is not visible at ${width} ${theme}`);
      }
    }
    that(backgrounds.light !== backgrounds.dark, `${label}: both themes look the same`);
    await setTheme("light");
  };
  const run = async (label, work) => {
    if (!label.includes(wanted)) return;
    scenarios++;
    scenario = label;
    try { await work(); } catch (error) {
      failures.push(`${name}, ${scenario}: ${error.message.replace(/\s+/g, " ").slice(0, 900)}`);
    } finally {
      deliver();
      fs.writeFileSync(code, original);
      for (const file of fs.readdirSync(gates)) if (/^(armed|held)-/.test(file)) fs.rmSync(join(gates, file), { force: true });
      // Nothing of this scenario may end during the next one.
      await page.goto("about:blank");
      await sleep(300);
      // With more than 12 runs the row could be on another page of the list.
      removeCopies();
    }
  };
  const status = page.getByRole("status").filter({ hasText: "Decision saved." });
  const savedRow = page.locator(".decision").filter({ hasText: "Late approval" });

  /** The focus ends on the target after one move, or after none if it was already there. */
  const movedOnceTo = async (target, wasThere = false) => {
    await settled(() => has(target), "the focus did not arrive");
    await sleep(300);
    const { moves, asked } = await page.evaluate(() => focusLog);
    const expected = wasThere ? 0 : 1;
    that(await has(target), "the focus did not stay");
    that(moves.length === expected && asked.length === expected, `moves: ${JSON.stringify(moves)}, asked: ${JSON.stringify(asked)}`);
  };
  /** The newer approval has its row, the earlier one stays, and nothing says that it was not saved. */
  const savedBoth = async target => {
    that(/^\d+ approved Earlier approval\n\d+ approved Late approval$/.test(rows(target.key)), `the rows: ${rows(target.key)}`);
    that(!/not saved|Nothing was saved/.test(await text(page.locator("main"))), "it says that the decision was not saved");
  };
  /** Without a history the save is still confirmed, and the problem is told. */
  const savedWithoutHistory = async problem => {
    that(await seen(status), "Decision saved. is not visible");
    that(await seen(page.locator(".decisions").getByRole("alert").filter({ hasText: problem })), "the history problem is not visible");
  };
  const breakHistory = async work => {
    const saved = fs.readFileSync(database);
    try {
      fs.writeFileSync(database, "x".repeat(5000));
      await work();
    } finally { fs.writeFileSync(database, saved); }
  };
  const failRefresh = async () => {
    const manual = arm();
    await refresh.click();
    await manual.held();
    manual.release({ fail: true });
    await page.getByText("Unable to check run").waitFor();
  };
  const approved = async () => {
    const target = newRun();
    await open(target.key);
    await decide("Earlier approval");
    await settled(() => rows(target.key) !== "" , "the first approval was not saved");
    await page.locator(".decision").first().waitFor();
    return { ...target, before: rows(target.key) };
  };

  // The list checks everything after the result. That takes one status, which must not be the next one of the scenario.
  const refuseOnTheList = async (gate, target) => {
    const next = arm();
    fs.appendFileSync(code, "edited\n");
    gate.release();
    await next.held();
    await settled(async () => /no longer applies/.test(await text(row(target.key))), "the list did not change");
    next.release();
    await sleep(500);
  };

  for (const filtered of [false, true]) await run(`18h, ${filtered ? "filter on Ready" : "all runs"}`, async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await page.locator("a.back").click();
    await row(target.key).waitFor();
    if (filtered) await page.locator(".filter").nth(2).click();
    await settled(async () => /Human · Approved/.test(await text(row(target.key))), "the earlier approval is not in the list");
    await row(target.key).focus();
    fs.appendFileSync(code, "edited\n");
    gate.release();
    if (filtered) {
      await row(target.key).waitFor({ state: "detached" });
      await settled(() => has(title), "the title did not take the focus of the row that went away");
      await look("The empty list", page.getByText("No matching runs"));
    } else {
      await settled(async () => /Approval no longer applies/.test(await text(row(target.key))), "the row still vouches for the approval");
      that(/Blocked/.test(await text(row(target.key))), "the row is not blocked");
      that(await has(row(target.key)), "the row lost the focus");
      await look("The row", row(target.key));
    }
    that(!/not saved/.test(await text(page.locator("main"))), "the list used up the notice");
    that(rows(target.key) === target.before, "the rows changed");
    await page.goBack();
    await settled(told, "the run does not tell it");
  });

  for (const change of ["deleted", "rewritten"]) for (const returned of [false, true])
    await run(`18i, ${change}${returned ? ", later visit" : ""}`, async () => {
      const target = await approved();
      const gate = arm();
      await decide("Late approval");
      await gate.held();
      if (returned) {
        await page.locator("a.back").click();
        await row(target.key).click();
        await reason.waitFor();
        await reason.focus();
      }
      if (change === "deleted") fs.rmSync(target.folder, { recursive: true });
      const next = target.key && fs.existsSync(target.file) ? fs.readFileSync(target.file, "utf8") + "\n".repeat(50) : null;
      if (next) fs.writeFileSync(target.file, next);
      gate.release();
      const alert = page.getByRole("alert").filter({ hasText: "The decision that you sent for it was not saved." });
      await alert.waitFor();
      that(await text(title) === "Run not found", "the title");
      that(await page.locator(".badge, .decision").filter({ visible: true }).count() === 0, "something still vouches for the run");
      await settled(() => has(title), "the title did not take the focus");
      that(rows(target.key) === target.before, "the rows changed");
      await look("The message", alert);
      if (!next) return;
      const key = createHash("sha256").update(next).digest("hex");
      await page.locator("a.back").click();
      await row(key).click();
      await reason.waitFor();
      that(await text(notice) === "" && await page.locator(".decision").count() === 0, "the new file has a notice or a history");
      that(rows(key) === "", "the new file has rows");
    });

  await run("18j, failed checks, Retry and one telling", async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await page.locator("a.back").click();
    await row(target.key).waitFor();
    await refuseOnTheList(gate, target);
    let failing = arm();
    await row(target.key).click();
    await failing.held();
    failing.release({ fail: true });
    for (let retry = 0; retry < 2; retry++) {
      await page.getByText("Unable to check run").waitFor();
      that(!await notice.isVisible(), "a hidden notice is visible");
      failing = arm();
      await refresh.click();
      await failing.held();
      failing.release({ fail: retry === 0 });
    }
    await settled(told, "the notice was lost");
    that(await notice.getAttribute("aria-live") === "polite" && await notice.getAttribute("aria-atomic") === "true", "no live region");
    that(!await notice.evaluate(element => element.contains(document.activeElement)), "the notice took the focus");
    await look("The notice", notice);
    await page.locator("a.back").click();
    await row(target.key).click();
    await reason.waitFor();
    that(await text(notice) === "", "it was told twice");
    that(rows(target.key) === target.before, "the rows changed");
  });

  await run("18j, leaving during the first load", async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await page.locator("a.back").click();
    await row(target.key).waitFor();
    await refuseOnTheList(gate, target);
    const loading = arm();
    await row(target.key).click();
    await loading.held();
    await page.locator("a.back").click();
    await page.locator("a.run").first().waitFor();
    loading.release();
    await row(target.key).click();
    await settled(told, "the notice was lost");
  });

  await run("18j, a failed check right after the result", async () => {
    const target = await approved();
    const [gate, next] = [arm(), arm()];
    await decide("Late approval");
    await gate.held();
    fs.appendFileSync(code, "edited\n");
    gate.release();
    await next.held();
    next.release({ fail: true });
    await page.getByText("Unable to check run").waitFor();
    await refresh.click();
    await settled(told, "the reason was lost");
    await look("The notice", notice);
  });

  await run("18j, a check that Refresh replaced", async () => {
    const target = await approved();
    const [gate, older] = [arm(), arm()];
    await decide("Late approval");
    await gate.held();
    fs.appendFileSync(code, "edited\n");
    gate.release();
    await older.held();
    await page.locator("#decision-problem").waitFor();
    const manual = arm();
    await refresh.click();
    await manual.held();
    manual.release({ fail: true });
    await page.getByText("Unable to check run").waitFor();
    older.release();
    await sleep(500);
    await refresh.click();
    await reason.waitFor();
    that(await text(notice) === "", "Refresh dropped it, and it came back");
    that(rows(target.key) === target.before, "the rows changed");
  });

  for (const returned of [true, false]) for (const focusedOn of ["title", "back", "refresh"])
    await run(`18l, evidence that comes back${returned ? ", later visit" : ""}, focus on ${focusedOn}`, async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    if (returned) {
      await page.locator("a.back").click();
      await row(target.key).click();
      await reason.waitFor();
      await reason.focus();
    }
    const next = arm();
    const evidence = fs.readFileSync(target.file);
    fs.rmSync(target.file);
    gate.release();
    await next.held();
    await page.getByText("Run not found").waitFor();
    await settled(() => has(title), "the title did not take the focus");
    const holder = { title, refresh, back: page.locator("a.back") }[focusedOn];
    if (focusedOn !== "title") await holder.focus();
    fs.writeFileSync(target.file, evidence);
    next.release();
    await reason.waitFor();
    await settled(() => has(holder), "the focus was lost");
    await sleep(300);
    that(await has(holder), "the focus did not stay");
    that(await text(title) !== "Run not found", "the run did not come back");
    that(rows(target.key) === target.before, "the rows changed");
  });

  for (const focusedOn of ["status", "back"]) await run(`18l, saved after a failed Refresh, focus on ${focusedOn}`, async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await failRefresh();
    const next = arm();
    gate.release();
    await next.held();
    await settled(() => has(status), "the saved status did not take the focus");
    if (focusedOn === "back") await page.locator("a.back").focus();
    next.release();
    await reason.waitFor();
    const holder = focusedOn === "back" ? page.locator("a.back") : title;
    await settled(() => has(holder), "the focus was lost");
    await sleep(300);
    that(await has(holder), "the focus did not stay");
    that(rows(target.key).split("\n").length === 2, "the rows");
  });

  await run("18j, slow connection, a check that Retry replaced", async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await failRefresh();
    fs.appendFileSync(code, "edited\n");
    const older = arm();
    gate.release();
    await older.held();
    await refresh.click();
    await settled(told, "the notice is not on screen");
    that(/evidence-stale/.test(await text(notice)), "the cause");
    // The server hears that the notice was drawn before it hears these clicks.
    await setTheme("dark");
    await setTheme("light");

    wire.paused = true;
    older.release({ fail: true });
    await settled(() => wire.queue.length > 0, "the older check sent nothing");
    const newer = arm();
    await refresh.click();
    await newer.held();
    deliver();
    newer.release();
    await reason.waitFor();
    await sleep(300);
    that(await text(notice) === "", "Refresh dropped it, and it came back");
    that(rows(target.key) === target.before, "the rows changed");
  });

  await run("18l, slow connection, the saved row", async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await reason.fill("My next reason");
    await failRefresh();
    await title.focus();
    await watch();

    const next = arm();
    wire.paused = true;
    gate.release();
    await next.held();
    await settled(() => wire.queue.length > 0, "the save sent nothing");
    const sent = wire.queue.length;
    next.release();
    await settled(() => wire.queue.length > sent, "the check sent nothing");
    deliver();
    await movedOnceTo(savedRow);
    that(await reason.inputValue() === "My next reason", "the next reason was lost");
    await savedBoth(target);
  });

  for (const failed of [false, true]) await run(`Keyboard 4, slow connection, ${failed ? "Retry" : "Refresh"} during a save`, async () => {
    const target = await approved();
    const gate = arm();
    await reason.fill("Late approval");
    // With the keyboard, because Safari does not focus a button on a click.
    await approve.focus();
    wire.paused = true;
    await page.keyboard.press("Enter");
    await gate.held();
    await refresh.focus();
    await watch();
    for (const fail of failed ? [true, false] : [false]) {
      const manual = arm();
      await page.keyboard.press("Enter");
      await manual.held();
      await settled(() => wire.queue.length > 0, "Refresh sent nothing");
      const sent = wire.queue.length;
      manual.release({ fail });
      await settled(() => wire.queue.length > sent, "the check sent nothing");
    }
    deliver();
    await page.getByText("Checking the evidence and saving").waitFor();
    await movedOnceTo(refresh, true);

    // The result has its own request.
    gate.release();
    await movedOnceTo(savedRow);
    await savedBoth(target);
  });

  for (const moved of ["Saving", "the saved row", "a problem", "Decision saved."])
    await run(`Keyboard 4, slow connection, ${moved === "Decision saved." ? "Retry" : "Refresh"} after the move to ${moved} was sent`, async () => {
      const target = await approved();
      const gate = arm();
      await reason.fill("Late approval");
      await approve.focus();
      if (moved === "Saving") wire.at = moves;
      await page.keyboard.press("Enter");
      await gate.held();
      let follow;
      if (moved !== "Saving") {
        await settled(() => has(page.getByRole("status").filter({ hasText: "Checking the evidence and saving" })), "the saving status");
        if (moved === "Decision saved.") await failRefresh();
        if (moved === "a problem") fs.appendFileSync(code, "edited\n");
        // The check after the result comes before the row, and after the other two.
        if (moved !== "the saved row") follow = arm();
        wire.at = moves;
        gate.release();
        await follow?.held();
      }
      await settled(() => wire.paused, "the server moved no focus");
      await refresh.focus();
      await watch();
      const manual = arm();
      await page.keyboard.press("Enter");
      await manual.held();
      deliver();
      await page.getByText("Checking runs").first().waitFor();
      follow?.release();
      manual.release();
      await reason.waitFor();
      await movedOnceTo(refresh, true);
      if (moved === "a problem") return that(rows(target.key) === target.before, "the rows changed");
      if (moved === "Saving") {
        // The save ends after Refresh, so its result has its own move.
        gate.release();
        await movedOnceTo(savedRow);
      }
      await savedBoth(target);
    });

  // Run review 23e: the same while a screen opens. Some moves are sent before the first check ends.
  for (const [moved, path, at, checked] of [
    ["the run, opening", key => `runs/${key}`, opens, false],
    ["the list, opening", () => "", opens, false],
    ["the choice of a run, opening", key => `runs/${key}/compare`, opens, false],
    ["a comparison, opening", (key, other) => `compare/${key}/${other}`, opens, false],
    ["the title of a comparison", (key, other) => `compare/${key}/${other}`, moves, false],
    ["the run title", key => `runs/${key}`, moves, true],
    ["a criterion", key => `runs/${key}?criterion=AC-01`, moves, true],
    ["a section", key => `runs/${key}#human-decision`, moves, true],
    ["the row on return", null, moves, true],
  ]) await run(`23e, slow connection, Refresh after the move to ${moved} was sent`, async () => {
    const [target, other] = [newRun(), newRun()];
    if (!path) {
      // Only a run opened from the list has a row to return to.
      await page.goto(home);
      await row(target.key).click();
      await reason.waitFor();
      await settled(() => has(title), "the title did not take the focus");
    }
    const first = checked ? null : arm();
    wire.at = at;
    if (path) await page.goto(home + path(target.key, other.key));
    else await page.locator("a.back").click();
    await settled(() => wire.paused, "the server moved no focus");
    await first?.held();
    await refresh.focus();
    await watch();
    const manual = arm();
    await page.keyboard.press("Enter");
    await manual.held();
    deliver();
    const checking = page.getByText("Checking runs").first();
    await checking.waitFor();
    first?.release();
    manual.release();
    await checking.waitFor({ state: "hidden" });
    await movedOnceTo(refresh, true);
  });

  // The server still has the move when it handles the press, because the browser has not confirmed the render that asks for it.
  for (const step of ["Swap", "All runs", "Clear filters"])
    await run(`23e, slow connection, Refresh before the render of ${step} is confirmed`, async () => {
      const [target, other] = [newRun(), newRun()];
      if (step === "Swap") {
        await page.goto(`${home}compare/${target.key}/${other.key}`);
        await page.locator(".swap").waitFor();
      } else {
        await page.goto(home);
        await row(target.key).waitFor();
      }
      await settled(() => has(title), "the title did not take the focus");
      let first;
      if (step === "Clear filters") {
        await page.locator("input[type=search]").fill("no such run");
        const clear = page.getByRole("button", { name: "Clear filters" });
        await clear.waitFor();
        wire.paused = true;
        await clear.click();
      } else {
        if (step === "All runs") {
          await row(target.key).click();
          await reason.waitFor();
          await settled(() => has(title), "the title did not take the focus");
        }
        first = arm();
        wire.paused = step === "Swap";
        await page.locator(step === "Swap" ? ".swap" : "a.back").click();
        await first.held();
      }
      if (step === "All runs") {
        // This one asks for the row when the runs are there.
        await page.getByText("Checking runs").first().waitFor();
        await settled(() => has(title), "the title did not take the focus");
        wire.paused = true;
        first.release();
        first = null;
      }
      await settled(() => wire.queue.length > 0, "the server sent nothing");
      await sleep(200);
      await refresh.focus();
      await watch();
      const manual = arm();
      await page.keyboard.press("Enter");
      await manual.held();
      deliver();
      const checking = page.getByText("Checking runs").first();
      await checking.waitFor();
      first?.release();
      manual.release();
      await checking.waitFor({ state: "hidden" });
      await movedOnceTo(refresh, true);
    });

  // The new screen has its own button, so a press on the old one says nothing about it.
  await run("23e, slow connection, Refresh on a screen that is about to go away", async () => {
    const target = newRun();
    await page.goto(home);
    await row(target.key).click();
    await reason.waitFor();
    wire.paused = true;
    await page.locator("a.back").click();
    await settled(() => wire.queue.length > 0, "the server sent nothing");
    await refresh.focus();
    await page.keyboard.press("Enter");
    await sleep(300);
    deliver();
    await row(target.key).waitFor();
    await settled(() => has(row(target.key)), "the row did not take the focus");
  });

  await run("23e, Back and Forward after Refresh", async () => {
    const target = newRun();
    await page.goto(home);
    await row(target.key).click();
    await reason.waitFor();
    const manual = arm();
    await refresh.click();
    await manual.held();
    manual.release();
    await reason.waitFor();
    await page.goBack();
    await settled(() => has(row(target.key)), "Back did not focus the row");
    await refresh.click();
    await page.goForward();
    await reason.waitFor();
    await settled(() => has(title), "Forward did not focus the title");
  });

  await run("Keyboard 4, slow connection, a result between two presses of Refresh", async () => {
    const target = await approved();
    const gate = arm();
    await reason.fill("Late approval");
    await approve.focus();
    wire.paused = true;
    await page.keyboard.press("Enter");
    await gate.held();
    await settled(() => wire.queue.length > 0, "the server did not send Saving");
    const saving = wire.queue.length;
    await refresh.focus();
    await watch();
    const manual = arm();
    await page.keyboard.press("Enter");
    await manual.held();
    manual.release();
    await sleep(500);
    gate.release();
    await settled(() => rows(target.key).split("\n").length === 2, "the save did not end");
    await sleep(500);
    // The browser confirms only Saving. The panel then moves the focus to the result that it has by now.
    for (const { send } of wire.queue.splice(0, saving)) send();
    await settled(() => wire.queue.some(({ text }) => moves.test(text)), "the server moved no focus");
    const second = arm();
    await page.keyboard.press("Enter");
    await second.held();
    deliver();
    await page.getByText("Checking runs").first().waitFor();
    second.release();
    await reason.waitFor();
    await movedOnceTo(refresh, true);
    await savedBoth(target);
  });

  for (const next of ["the same screen", "the next Refresh", "the next screen"]) await run(`Keyboard 4, a press that never reached the server, ${next}`, async () => {
    const target = await approved();
    // The script hears this click and Blazor does not, as when the connection is down.
    await refresh.evaluate(button => button.dispatchEvent(new MouseEvent("click", { bubbles: false })));
    if (next === "the next Refresh") {
      const manual = arm();
      await refresh.click();
      await manual.held();
      manual.release();
      await reason.waitFor();
    } else if (next === "the next screen") {
      await page.locator("a.back").click();
      await row(target.key).click();
      await reason.waitFor();
      await settled(() => has(title), "the title did not take the focus");
    }
    await decide("Late approval");
    await settled(() => has(savedRow), "the saved row did not take the focus");
    await savedBoth(target);
  });

  /** Another approval is saved while "Run not found" is on screen, and its evidence is back before the check that follows. */
  const saveWhileGone = async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    const evidence = fs.readFileSync(target.file);
    fs.rmSync(target.file);
    await refresh.click();
    await page.getByText("Run not found").waitFor();
    fs.writeFileSync(target.file, evidence);
    const next = arm();
    gate.release();
    await next.held();
    await settled(() => rows(target.key).split("\n").length === 2, "the approval was not saved");
    await title.focus();
    await watch();
    return { target, next };
  };

  await run("18l, saved while the evidence was gone, the row", async () => {
    const { target, next } = await saveWhileGone();
    next.release();
    await movedOnceTo(savedRow);
    await savedBoth(target);
  });

  await run("18f, saved while the evidence was gone, failed check", async () => {
    const { target, next } = await saveWhileGone();
    next.release({ fail: true });
    await movedOnceTo(status);
    await savedWithoutHistory("The history was not loaded");
    await savedBoth(target);
  });

  await run("18l, saved and then gone", async () => {
    const target = await approved();
    const [gate, next] = [arm(), arm()];
    await decide("Late approval");
    await gate.held();
    gate.release();
    await next.held();
    fs.rmSync(target.folder, { recursive: true });
    next.release();
    await page.getByText("Run not found").waitFor();
    await settled(() => has(title), "the focus was lost");
    that(rows(target.key).split("\n").length === 2, "the rows");
  });

  for (const returned of [false, true]) await run(`18k${returned ? ", later visit" : ""}`, async () => {
    const target = await approved();
    const [gate, next] = [arm(), arm()];
    await decide("Late approval");
    await gate.held();
    if (returned) {
      // Opening the list and the run again would use the second gate.
      fs.rmSync(join(gates, `armed-${last}`));
      await page.locator("a.back").click();
      await row(target.key).click();
      await reason.waitFor();
      await reason.fill("My next reason");
      fs.writeFileSync(join(gates, `armed-${last}`), "");
    }
    fs.appendFileSync(code, "edited\n");
    gate.release();
    await next.held();
    // The check that follows has not ended.
    await settled(async () => /Blocked/.test(await text(badge)), "the run still looks ready");
    that(await approve.getAttribute("aria-disabled") === "true", "Approve is enabled");
    that(/no longer applies/i.test(await text(page.locator(".decision").first())), "the approval still applies");
    if (returned) that(await has(reason), "the field lost the focus");
    await approve.click({ force: true });
    await sleep(300);
    that(rows(target.key) === target.before, "Approve added a row");
    await look("The blocked run", badge, returned ? notice : page.locator("#decision-problem"));
    next.release();
    await sleep(500);
    if (returned) that(await reason.inputValue() === "My next reason", "the next reason was lost");
    that(rows(target.key) === target.before, "the rows changed");
  });

  await run("Reject, a list and a detail that nothing changed", async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late rejection", reject);
    await gate.held();
    await page.locator("a.back").click();
    await row(target.key).waitFor();
    gate.release();
    await settled(async () => /Human · Rejected/.test(await text(row(target.key))), "the row does not show the rejection");
    that(/rejected Late rejection$/.test(rows(target.key)) && rows(target.key).startsWith(target.before), "the rows");
  });

  // Last, because they damage the database for a moment.
  await run("18f, saved while the evidence was gone, failed history", async () => {
    const { target, next } = await saveWhileGone();
    await breakHistory(async () => {
      next.release();
      await movedOnceTo(status);
      await savedWithoutHistory("artifacts/decisions.db");
    });
    await savedBoth(target);
  });

  for (const focusedOn of ["title", "back", "retry", "status"]) await run(`18l, saved status already told, failed history, focus on ${focusedOn}`, async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await failRefresh();
    const next = arm();
    gate.release();
    await next.held();
    await settled(() => has(status), "the saved status did not take the focus");
    const holder = { title, back: page.locator("a.back"), retry: refresh, status }[focusedOn];
    if (focusedOn !== "status") await holder.focus();
    await watch();
    await breakHistory(async () => {
      next.release();
      await page.locator(".meta").waitFor();
      await movedOnceTo(holder, focusedOn !== "title");
      that(await text(title) !== "Unable to check run" && await text(refresh) === "Refresh", "the run did not come back");
      await savedWithoutHistory("artifacts/decisions.db");
    });
    await savedBoth(target);
  });

  for (const focusedOn of ["reason", "back"]) await run(`18l, focus on ${focusedOn}`, async () => {
    const target = await approved();
    const gate = arm();
    await decide("Late approval");
    await gate.held();
    await page.locator("a.back").click();
    await row(target.key).click();
    await reason.waitFor();
    const holder = focusedOn === "reason" ? reason : page.locator("a.back");
    await holder.focus();
    const next = arm();
    fs.appendFileSync(code, "edited\n");
    gate.release();
    await next.held();
    await breakHistory(async () => {
      next.release();
      await reason.waitFor({ state: "detached" });
      await settled(() => has(focusedOn === "reason" ? title : holder), "the focus");
      await sleep(200);
      that(await has(focusedOn === "reason" ? title : holder), "the focus did not stay");
      that(await told(), "the notice");
      await look("The notice without a history", notice);
      const main = await text(page.locator("main"));
      that(!main.includes(clone) && !/SQLite|Exception|SELECT/.test(main), "the page shows internals");
    });
    that(rows(target.key) === target.before, "the rows changed");
  });

  scenario = "console";
  that(errors.length === 0, errors.slice(0, 3).join(" | "));
  await browser.close();
}

const project = join(clone, "src/verdict-trail-web");
if (spawnSync("dotnet", ["build", project, "-v", "q"], { stdio: ["ignore", "ignore", "inherit"] }).status) throw Error("The build failed.");
const dashboard = spawn("dotnet", ["run", "--no-build", "--project", project], {
  cwd: clone, detached: true, stdio: "ignore", env: { ...process.env, PATH: `${join(gates, "bin")}:${process.env.PATH}` },
});
try {
  await until(async () => (await fetch(home).catch(() => null))?.ok, "the dashboard did not start");
  if (dashboard.exitCode !== null) throw Error("Another process already serves port 5188.");
  for (const name of only ? [only] : ["chromium", "webkit"]) {
    const [before, start] = [failures.length, Date.now()];
    await walk(name);
    console.log(`${name}: ${failures.length - before} failures in ${Math.round((Date.now() - start) / 1000)} s`);
  }
} finally {
  try { process.kill(-dashboard.pid); } catch { /* It already ended. */ }
  fs.writeFileSync(code, original);
  removeCopies();
  fs.rmSync(gates, { recursive: true });
}
// A name that changed must not look like a run that passed.
if (!scenarios) failures.push(`No scenario has "${wanted}" in its name. Upper and lower case count.`);
console.log(`${scenarios} scenarios, ${checks} checks, ${failures.length} failures.`);
if (failures.length) { console.error(failures.join("\n")); process.exit(1); }
