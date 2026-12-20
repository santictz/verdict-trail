// Preview boundary in specs/landing/page.md. Run with node --test scripts/landing-preview.test.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";

test("public preview is noindex and serves only the standalone landing", async () => {
  const builder = fileURLToPath(
    new URL("./landing-preview.mjs", import.meta.url),
  );
  const code = execFileSync(process.execPath, [builder]);
  const { default: worker } = await import(
    "data:text/javascript;base64," + code.toString("base64")
  );
  for (const path of [
    "/",
    "/verdict-trail.css",
    "/verdict-trail.js",
    "/verdict-trail-motion.js",
    "/verdict-trail-switchback.svg",
    "/verdict-trail-switchback-dark.svg",
    "/runs",
    "/.git/config",
    "/artifacts/report.json",
    "/README.md",
    "/constructor",
  ]) {
    const response = await worker.fetch(
      new Request("https://example.org" + path),
    );
    assert.match(response.headers.get("X-Robots-Tag"), /noindex/);
    const allowed =
      path === "/" ||
      path.startsWith("/verdict-trail-") ||
      path.startsWith("/verdict-trail.");
    assert.equal(response.status, allowed ? 200 : 404, path);
    if (!allowed) continue;
    const file = path === "/" ? "/index.html" : path;
    const body = await response.text();
    assert.equal(
      body,
      readFileSync(new URL("../landing" + file, import.meta.url), "utf8"),
    );
    if (path === "/") {
      assert.match(body, /name="robots" content="noindex/);
      assert.doesNotMatch(body, /github.com|data-design/);
    }
  }
});
