// Preview boundary in specs/landing/page.md. Run with node --test scripts/landing-preview.test.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { existsSync, readdirSync, readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { fileURLToPath } from "node:url";

const types = {
  html: "text/html; charset=utf-8",
  css: "text/css; charset=utf-8",
  js: "text/javascript; charset=utf-8",
  svg: "image/svg+xml; charset=utf-8",
  txt: "text/plain; charset=utf-8",
  webp: "image/webp",
  woff2: "font/woff2",
};
async function preview() {
  const builder = fileURLToPath(
    new URL("./landing-preview.mjs", import.meta.url),
  );
  const code = execFileSync(process.execPath, [builder], {
    maxBuffer: 16 * 1024 * 1024,
  });
  const { default: worker } = await import(
    "data:text/javascript;base64," + code.toString("base64")
  );
  return (path) => worker.fetch(new Request("https://example.org" + path));
}

test("public preview is noindex and serves only the standalone landing", async () => {
  const get = await preview();
  for (const path of [
    "/",
    "/verdict-trail.css",
    "/verdict-trail.js",
    "/verdict-trail-motion.css",
    "/verdict-trail-walk.js",
    "/verdict-trail-paint.js",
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
    "/verdict-trail-dashboard-narrow.webp",
    "/verdict-trail-fonts-license.txt",
    "/verdict-trail-switchback.svg",
    "/runs",
    "/.git/config",
    "/artifacts/report.json",
    "/README.md",
    "/constructor",
  ]) {
    const response = await get(path);
    assert.match(response.headers.get("X-Robots-Tag"), /noindex/);
    const allowed =
      path === "/" ||
      (path.startsWith("/verdict-trail-") && !path.includes("switchback")) ||
      path.startsWith("/verdict-trail.");
    assert.equal(response.status, allowed ? 200 : 404, path);
    if (!allowed) continue;
    const file = path === "/" ? "/index.html" : path;
    assert.equal(
      response.headers.get("Content-Type"),
      types[file.split(".").pop()],
      path,
    );
    const bytes = Buffer.from(await response.arrayBuffer());
    assert.deepEqual(
      bytes,
      readFileSync(new URL("../landing" + file, import.meta.url)),
      path,
    );
    if (path === "/") {
      const body = bytes.toString("utf8");
      assert.match(body, /name="robots" content="noindex/);
      assert.doesNotMatch(body, /data-design/);
      const outside = [...body.matchAll(/(?:https?:)?\/\/[^"\s<]+/g)].map((m) => m[0]);
      assert.deepEqual([...new Set(outside)], ["https://github.com/santictz/verdict-trail"]);
    }
  }
});

test("the landing asks for nothing outside its own folder, and every file that it names is served", async () => {
  const landing = new URL("../landing/", import.meta.url);
  const page = readFileSync(new URL("index.html", landing), "utf8");
  // Every style sheet and script of the folder, so that a new one is checked without adding it to a list.
  const all = (extension) =>
    readdirSync(landing)
      .filter((name) => name.endsWith(extension))
      .map((name) => readFileSync(new URL(name, landing), "utf8"))
      .join("\n");
  const styles = all(".css");
  // The name of the SVG language looks like an address, but nothing is asked for there.
  const script = all(".js").replaceAll("http://www.w3.org/2000/svg", "");
  const named = [
    // The preview test above says which link outside is allowed.
    ...[...page.matchAll(/(?:src|srcset)="([^"#][^"]*)"/g)].map((m) => m[1]),
    ...[...page.matchAll(/href="((?!https:)[^"#][^"]*)"/g)].map((m) => m[1]),
    ...[...styles.matchAll(/url\("?([^")]+)"?\)/g)].map((m) => m[1]),
    ...[...script.matchAll(/"(verdict-trail[^"]*)"/g)].map((m) => m[1]),
  ];
  const get = await preview();
  assert.ok(named.length > 0);
  for (const name of named) {
    assert.match(name, /^verdict-trail[a-z.-]*[a-z0-9]+$/, name);
    assert.equal((await get("/" + name)).status, 200, name + " is not served");
  }
  assert.doesNotMatch(styles, /@import/);
  assert.doesNotMatch(script, /https?:|\bfetch\(|\bimport\b/);
  // The Open Font License travels with the fonts.
  const license = await (await get("/verdict-trail-fonts-license.txt")).text();
  for (const font of named.filter((name) => name.endsWith(".woff2"))) {
    assert.ok(license.includes(font), font + " has no license");
  }
});

test("every element of the landing is closed where it was opened", () => {
  const page = readFileSync(new URL("../landing/index.html", import.meta.url), "utf8");
  const alone = /^(?:meta|link|img|source|br|hr|input)$/;
  const open = [];
  for (const [tag, end, name] of page.replace(/<!--[^]*?-->/g, "").matchAll(/<(\/?)([a-z][a-z0-9-]*)(?:"[^"]*"|[^">])*>/g)) {
    if (alone.test(name) || tag.endsWith("/>")) continue;
    if (!end) open.push(name);
    else assert.equal(open.pop(), name, tag + " closes something else");
  }
  assert.deepEqual(open, []);
});

test("the commands of the landing are those of the README and run in a clone", () => {
  const read = (path) => readFileSync(new URL("../" + path, import.meta.url), "utf8");
  const plain = (text) => text.replace(/\\\n/g, " ").replace(/[ \t]+/g, " ");
  const readme = plain(read("README.md"));
  const commands = plain(read("landing/index.html")).match(/dotnet run [^\n<]+/g);
  assert.equal(commands.length, 2);
  for (const command of commands) {
    assert.ok(readme.split("\n").includes(command.trim()), command + " is not in the README");
    for (const [path] of command.matchAll(/[a-z-]+\/[^ ]+/g)) assert.ok(existsSync(new URL("../" + path, import.meta.url)), path + " does not exist");
  }
});
