// Weak tests 1–4, 10, 11 and 14. Run after dotnet build, with network access.
import assert from "node:assert/strict";
import { execFileSync, spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import { cpSync, mkdtempSync, readFileSync, readdirSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const root = fileURLToPath(new URL("../", import.meta.url));
const cli = resolve(root, "src/verdict-trail-cli/bin/Debug/net10.0/verdict-trail.dll");
const cwd = mkdtempSync(join(tmpdir(), "weak-tests-"));
const git = (...args) => execFileSync("git", args, { cwd, encoding: "utf8" });
const read = name => readFileSync(join(cwd, name), "utf8");
const write = (name, value) => writeFileSync(join(cwd, name), value);
const hash = name => createHash("sha256").update(readFileSync(join(cwd, name))).digest("hex");
const criteria = "specs/reservations/criteria.json";
const links = "specs/reservations/links.json";
const suite = "samples/Reservations.Api.Tests/";
const api = "samples/Reservations.Api/";
const tests = suite + "ReservationAcceptanceTests.cs";

function measure(expected) {
  git("add", ".");
  git("-c", "user.name=Test", "-c", "user.email=test@example.invalid", "-c", "commit.gpgsign=false", "commit", "-qm", "sample");
  let evidence;
  if (expected === 0) {
    execFileSync("dotnet", [cli, "verify", "--criteria", criteria, "--links", links], { cwd });
    const file = "artifacts/runs/" + readdirSync(join(cwd, "artifacts/runs")).sort().at(-1) + "/evidence.json";
    evidence = { file, digest: hash(file), verdict: execFileSync("dotnet", [cli, "check", "--evidence", file], { cwd }) };
  }
  const result = spawnSync("dotnet", [cli, "weak-tests", "--criteria", criteria, "--links", links], { cwd, encoding: "utf8" });
  console.log(result.stdout);
  assert.equal(result.status, expected, result.stderr);
  assert.equal(git("status", "--porcelain"), "");
  if (evidence) {
    assert.equal(hash(evidence.file), evidence.digest);
    assert.deepEqual(execFileSync("dotnet", [cli, "check", "--evidence", evidence.file], { cwd }), evidence.verdict);
  }
  const path = result.stdout.match(/Report: (.*)report.md/)[1];
  assert.deepEqual(readdirSync(join(cwd, path)).sort(), ["build.log","observations.jsonl","report.md","restore.log","results.trx",
    "stryker-report.json","stryker.log","test-output.log","tool-restore.log","weak-tests.json"].sort());
  const record = JSON.parse(read(path + "weak-tests.json"));
  assert.equal(record.schemaVersion, 1);
  assert.equal(record.commit, git("rev-parse", "HEAD").trim());
  assert.equal(record.criteriaSha256, hash(criteria));
  assert.equal(record.linksSha256, hash(links));
  assert.equal(record.strykerReportSha256, hash(path + "stryker-report.json"));
  assert.match(read(path + "report.md"), /AC-01 misses/);
  for (const section of ["Texts are not measured", "Unnoticed:", "Out of time:", "Excluded by the code:", "Not measured:", "Not run by any criterion:", "Files not measured:"]) {
    assert.ok(result.stdout.includes(section) && read(path + "report.md").includes(section), section);
  }
  assert.equal(record.treeSha256.length, 64);
  assert.equal(record.strykerVersion, "5.2.0");
  assert.equal(record.platform, "Microsoft.Testing.Platform");
  assert.equal(record.project, api + "Reservations.Api.csproj");
  assert.ok(record.toolVersion && Date.parse(record.createdAtUtc));
  return record;
}

try {
  for (const name of ["samples", "specs/reservations", ".gitignore", "Directory.Build.props", "Directory.Packages.props", "global.json"]) {
    cpSync(join(root, name), join(cwd, name), { recursive: true, filter: p => !/[/\\](obj|bin|TestResults)$/.test(p) });
  }
  git("init", "-q");
  write("dotnet-tools.json", JSON.stringify({ version: 1, isRoot: true, tools: {
    "dotnet-stryker": { version: "5.2.0", commands: ["dotnet-stryker"] }
  }}));
  write(suite + "stryker-config.json", '{"stryker-config":{"mutate":["!**/*"]}}');
  const original = read(tests);
  const first = measure(0);
  assert.ok(first.criteria.every(c => c.result === "ok"));
  const adjacent = first.faults.find(f => f.replacement === "existing.Start <= requested.End");
  assert.equal(adjacent.place, "Unnoticed");
  assert.equal(adjacent.line, 7);
  assert.deepEqual(adjacent.runs, ["AC-01", "AC-02", "AC-05"]);
  write(tests, original.replace(/Task AdjacentBookingIsAccepted[^]*?\n    }/, body => body.replaceAll("T11:00:", "T11:05:")));
  assert.ok(measure(0).faults.some(f => f.replacement === "requested.Start <= existing.End" && f.place === "Unnoticed"));
  write(tests, original.replace(/(Task OtherEquipmentIsIndependent[^]*?await Reserve.*?;)[^]*?\n    }/, "$1\n        Assert.NotNull(response);\n    }"));
  const weak = measure(1);
  assert.deepEqual(weak.criteria.filter(c => c.result !== "ok").map(c => c.criterion), ["AC-03"]);
  assert.equal(weak.criteria[2].result, "REVIEW");
  assert.ok(weak.criteria[2].notices > 0);
  const spec = JSON.parse(read(criteria));
  spec.criteria.push({ ...spec.criteria[0], id: "AC-06" });
  write(criteria, JSON.stringify(spec));
  const map = JSON.parse(read(links));
  map.links.push({ criterionId: "AC-06", tests: ["Reservations.Api.Tests.ArchitectureTests.ApiShipsExactlyOneOverlapRule"] });
  write(links, JSON.stringify(map));
  write(api + "Generated.cs", "// <auto-generated/>\npublic class Generated { public int X => 2 + 3; }");
  const reasons = ["all","all: any text","once all","all: Removed by mutation type filter",
    "all: Removed by block already covered filter","all: Removed by mutate filter"];
  reasons.forEach((reason, i) => write(api + "Skip" + i + ".cs",
    "public class Skip" + i + " {\n// Stryker disable " + reason + "\npublic int X => 2 + 3;\n}"));
  write(api + "OnlyBlock.cs", "public class OnlyBlock {\n// Stryker disable all: Removed by block already covered filter\npublic void X() { return; }\n}");
  const extra = measure(1);
  assert.ok(extra.faults.some(f => f.file === api + "OnlyBlock.cs" && f.replacement === "{}" && f.place === "Excluded by the code"));
  assert.equal(extra.criteria[2].result, "REVIEW");
  assert.equal(extra.criteria[5].result, "not measured");
  assert.deepEqual(extra.filesNotMeasured, [api + "Generated.cs"]);
  reasons.forEach((_, i) => assert.ok(extra.faults.some(f => f.file === api + "Skip" + i + ".cs" && f.place === "Excluded by the code")));
  write(tests, original);
  const restored = measure(0);
  assert.deepEqual(restored.criteria.map(c => c.result), ["ok", "ok", "ok", "ok", "ok", "not measured"]);
} finally {
  rmSync(cwd, { recursive: true, force: true });
}
