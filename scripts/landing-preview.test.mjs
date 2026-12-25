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
  const code = execFileSync(process.execPath, [builder], {
    maxBuffer: 16 * 1024 * 1024,
  });
  const { default: worker } = await import(
    "data:text/javascript;base64," + code.toString("base64")
  );
  for (const path of [
    "/",
    "/verdict-trail.css",
    "/verdict-trail.js",
    "/verdict-trail-mark.svg",
    "/verdict-trail-mulish.woff2",
    "/verdict-trail-young-serif.woff2",
    "/verdict-trail-fixed.webp",
    "/verdict-trail-defect.webp",
    "/verdict-trail-link-removed.webp",
    "/verdict-trail-protect.webp",
    "/verdict-trail-verify.webp",
    "/verdict-trail-review.webp",
    "/verdict-trail-dashboard.webp",
    "/verdict-trail-switchback.svg",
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
      (path.startsWith("/verdict-trail-") && !path.includes("switchback")) ||
      path.startsWith("/verdict-trail.");
    assert.equal(response.status, allowed ? 200 : 404, path);
    if (!allowed) continue;
    const file = path === "/" ? "/index.html" : path;
    const bytes = Buffer.from(await response.arrayBuffer());
    assert.deepEqual(
      bytes,
      readFileSync(new URL("../landing" + file, import.meta.url)),
      path,
    );
    if (path === "/") {
      const body = bytes.toString("utf8");
      assert.match(body, /name="robots" content="noindex/);
      assert.doesNotMatch(body, /github.com|data-design/);
    }
  }
});

test("the landing asks for nothing outside its own folder, and every file that it names is served", () => {
  const landing = new URL("../landing/", import.meta.url);
  const page = readFileSync(new URL("index.html", landing), "utf8");
  const styles = readFileSync(new URL("verdict-trail.css", landing), "utf8");
  const named = [
    ...[...page.matchAll(/(?:src|href)="([^"#][^"]*)"/g)].map((m) => m[1]),
    ...[...styles.matchAll(/url\("?([^")]+)"?\)/g)].map((m) => m[1]),
  ];
  const builder = readFileSync(
    new URL("./landing-preview.mjs", import.meta.url),
    "utf8",
  );
  assert.ok(named.length > 0);
  for (const name of named) {
    assert.match(name, /^verdict-trail[a-z.-]*[a-z0-9]+$/, name);
    assert.ok(builder.includes(`"${name}"`), name + " is not served");
  }
  assert.doesNotMatch(styles, /@import/);
});
