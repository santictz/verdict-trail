// specs/verify/nuget-tool.md, 12: the dashboard of the installed package in a real browser, for a repository that is not this one.
// It packs these sources, installs the package from its folder in a new repository in the temporary folder, verifies a suite there
// and saves an approval. The packages of the suite come from nuget.org.
//
//   PLAYWRIGHT=/path/to/node_modules/playwright/index.mjs node scripts/installed-dashboard.mjs [chromium|webkit]
//
// CHANNEL uses a browser of the system, such as msedge. PLAYWRIGHT can then be the one of playwright-core. CI does it on Windows.
import assert from "node:assert/strict";
import { execFileSync, spawn } from "node:child_process";
import * as fs from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { DatabaseSync } from "node:sqlite";
import { setTimeout as sleep } from "node:timers/promises";
import { fileURLToPath, pathToFileURL } from "node:url";

const sources = resolve(fileURLToPath(import.meta.url), "../..");
const windows = process.platform === "win32";
const playwright = await import(process.env.PLAYWRIGHT ? pathToFileURL(resolve(process.env.PLAYWRIGHT)) : "playwright");
const home = "http://127.0.0.1:5188/";
const folder = fs.realpathSync(fs.mkdtempSync(join(tmpdir(), "verdict-trail-installed-")));
const root = join(folder, "repository");
const env = { ...process.env, NUGET_PACKAGES: join(folder, "cache"), DOTNET_CLI_HOME: join(folder, "home"),
  DOTNET_ADD_GLOBAL_TOOLS_TO_PATH: "false", DOTNET_NOLOGO: "1" };
const run = (program, args, cwd = root) => execFileSync(program, args, { cwd, env, encoding: "utf8" });
const write = (path, text) => {
  fs.mkdirSync(join(root, path, ".."), { recursive: true });
  fs.writeFileSync(join(root, path), text);
};
const rule = comparison => `namespace Tickets; public static class Rule { public static bool IsAdult(int age) => 18 ${comparison} age; }\n`;

let dashboard;
let browser;
const stop = () => {
  if (!dashboard || dashboard.exitCode !== null || dashboard.signalCode !== null) return;
  if (windows) execFileSync("taskkill", ["/PID", String(dashboard.pid), "/T", "/F"]);
  else dashboard.kill("SIGTERM");
  dashboard = undefined;
};
const stopped = async () => {
  stop();
  for (let tries = 0; await fetch(home).then(() => true, () => false); tries++) {
    assert(tries < 200, "The port is still in use.");
    await sleep(50);
  }
};
try {
  run("dotnet", ["pack", "src/verdict-trail-cli", "-c", "Release", "--artifacts-path", join(folder, "build"), "-o", join(folder, "packages")], sources);
  const readme = fs.readFileSync(join(sources, "src/verdict-trail-cli/package-readme.md"), "utf8").replaceAll("\r\n", "\n");
  const example = (language, index) => [...readme.matchAll(new RegExp(`\`\`\`${language}\\n(.*?)\`\`\``, "gs"))][index][1];
  write(".gitignore", example("text", 0));
  write("specs/criteria.json", example("json", 0));
  write("specs/links.json", example("json", 1));
  write("tests/Rule.cs", rule("<="));
  write("tests/RuleTests.cs", `namespace Tickets;
public class RuleTests { [NUnit.Framework.Test] public void EighteenIsAnAdult() => NUnit.Framework.Assert.That(Rule.IsAdult(18)); }
`);
  write("tests/Tests.csproj", `<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
  <ItemGroup>
    <PackageReference Include="NUnit" Version="5.0.0" />
    <PackageReference Include="NUnit3TestAdapter" Version="6.4.0" />
    <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.13.0" />
  </ItemGroup>
</Project>
`);
  fs.writeFileSync(join(folder, "only-the-folder.config"),
    `<configuration><packageSources><clear /><add key="built" value="${join(folder, "packages")}" /></packageSources></configuration>`);
  run("git", ["init", "--quiet"]);
  run("dotnet", ["new", "tool-manifest"]);
  run("dotnet", ["tool", "install", "verdict-trail", "--prerelease", "--configfile", join(folder, "only-the-folder.config")]);
  run("git", ["add", "."]);
  run("git", ["-c", "user.name=Example", "-c", "user.email=example@example.com", "commit", "--quiet", "-m", "First"]);

  browser = await playwright[process.argv[2] ?? "chromium"].launch({ channel: process.env.CHANNEL });
  const page = await browser.newPage();
  page.setDefaultTimeout(15_000);
  const errors = [];
  const crashes = [];
  page.on("pageerror", error => { errors.push(error.message); crashes.push(error.message); });
  page.on("console", message => { if (message.type() === "error") errors.push(message.text()); });

  const start = async () => {
    dashboard = spawn("dotnet", ["verdict-trail", "dashboard"], { cwd: join(root, "tests"), env, stdio: ["ignore", "pipe", "inherit"] });
    let output = "";
    dashboard.stdout.setEncoding("utf8").on("data", text => { output += text; });
    for (let tries = 0; !output.includes(home); tries++) {
      assert(tries < 600 && dashboard.exitCode === null, `The dashboard did not start. ${output}`);
      await sleep(50);
    }
  };

  await start();
  await page.goto(home);
  await page.getByText("dotnet verdict-trail verify --criteria <path> --links <path>").waitFor();
  assert(!fs.existsSync(join(root, "artifacts")), "Looking at an empty list wrote something.");

  const id = /artifacts\/runs\/([^/]+)\//.exec(run("dotnet", ["verdict-trail", "verify", "--criteria", "specs/criteria.json", "--links", "specs/links.json"]))[1];
  await page.goto(home);
  const row = page.locator("a.run");
  await row.first().waitFor();
  assert.equal(await row.count(), 1);
  await row.click();
  await page.getByText(id).first().waitFor();
  await page.locator("#decision-reason").fill("Checked in the installed dashboard");
  await page.locator("button.approve").click();
  await page.getByRole("status").filter({ hasText: "Decision saved." }).waitFor();
  const database = new DatabaseSync(join(root, "artifacts/decisions.db"), { readOnly: true });
  assert.deepEqual(database.prepare("SELECT outcome, reason FROM decisions").all().map(saved => saved.reason), ["Checked in the installed dashboard"]);
  database.close();
  assert.equal(run("git", ["status", "--porcelain"]), "", "Git shows what the dashboard wrote.");

  write("tests/Rule.cs", rule("<"));
  await page.reload();
  await page.getByText("no longer applies").first().waitFor();

  assert.deepEqual(errors, []);

  // With the page still open, which keeps a connection. Node cannot send Ctrl+C on Windows, so its end is not checked there.
  if (windows) {
    await stopped();
    console.log("The end with Ctrl+C is not checked on Windows.");
  } else {
    const before = Date.now();
    const exit = new Promise(done => dashboard.once("exit", (code, signal) => done(code ?? signal)));
    dashboard.kill("SIGTERM");
    assert.equal(await exit, 0);
    await assert.rejects(fetch(home), "The port is still in use.");
    const took = Date.now() - before;
    assert(took < 5_000, `It took ${took} ms to end with the page open.`);
    console.log(`It ended in ${took} ms with the page open.`);
  }

  // specs/dashboard/run-review.md, "Not connected". The page is still open.
  const notice = page.getByRole("dialog", { name: "The dashboard is not connected" });
  await notice.waitFor();
  await notice.getByText("dotnet verdict-trail dashboard", { exact: true }).waitFor();
  await notice.getByText("The page connects on its own.").waitFor();
  // Blazor tries ten times without a wait first.
  await notice.getByText(/Next attempt in \d+ s\./).waitFor({ timeout: 90_000 });
  const look = () => page.evaluate(() => {
    const [notice, shell] = [document.querySelector("dialog"), document.querySelector(".shell")].map(el => getComputedStyle(el));
    return ["fontFamily", "color", "backgroundColor"].filter(name => notice[name] !== shell[name]);
  });
  assert.deepEqual(await look(), [], "The notice does not look like the page.");
  await page.evaluate(() => document.querySelector(".shell").classList.add("dark"));
  assert.deepEqual(await look(), [], "The notice does not follow the dark theme.");
  for (let press = 0; press < 3; press++) await page.keyboard.press("Escape");
  await sleep(300);
  assert(await notice.isVisible(), "Esc took the notice away.");
  await start();
  await notice.waitFor({ state: "hidden", timeout: 60_000 });
  // The dark class of above is not of this visit, and the button needs the dashboard.
  await page.locator(".shell:not(.dark)").waitFor();
  await page.locator(".btn.theme").click();
  await page.locator(".shell.dark").waitFor();

  write("tests/Rule.cs", rule("<="));
  // Blazor stopped trying, with a reason that was not sent.
  const reason = page.locator("#decision-reason");
  let asked = 0;
  page.on("dialog", async dialog => { asked++; await dialog.dismiss(); });
  await page.goto(home);
  await row.first().click();
  await reason.click();
  await reason.pressSequentially("Not sent");
  await page.locator('[data-unsent]').waitFor({ state: "attached" });
  await stopped();
  await notice.waitFor();
  await page.evaluate(() => {
    // Its own way there takes minutes.
    Blazor.defaultReconnectionHandler._currentReconnectionProcess.dispose();
    // An answer that takes a while. The browser takes the focus from a button that is disabled then.
    const { reconnect } = Blazor;
    Blazor.reconnect = async () => { await new Promise(done => setTimeout(done, 300)); return reconnect(); };
    const notice = document.querySelector("dialog");
    notice.className = "lost components-reconnect-failed";
    notice.dispatchEvent(new CustomEvent("components-reconnect-state-changed", { detail: { state: "failed" } }));
  });
  const focused = () => page.evaluate(() => document.activeElement.textContent.trim());
  assert.equal(await focused(), "Try again");
  await page.keyboard.press("Enter");
  await sleep(3_000);
  assert.equal(await focused(), "Try again", "Trying lost the focus.");
  await start();
  await page.keyboard.press("Enter");
  await notice.getByRole("button", { name: "Reload" }).waitFor();
  assert.equal(await focused(), "Reload");
  await page.evaluate(() => document.dispatchEvent(new Event("visibilitychange")));
  await sleep(500);
  assert.equal(asked, 1, "The page asked again on its own.");
  await reason.click();
  assert.equal(await reason.evaluate(field => { field.select(); return getSelection().toString() || field.value.slice(field.selectionStart, field.selectionEnd); }), "Not sent");
  assert.deepEqual(crashes, []);
  console.log("Passed. The page said that it was not connected, and came back on its own.");
} finally {
  stop();
  await browser?.close();
  fs.rmSync(folder, { recursive: true, force: true, maxRetries: 20, retryDelay: 250 });
}
