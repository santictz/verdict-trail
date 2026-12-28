// Preview boundary in specs/landing/page.md. Run with node --test scripts/landing-preview.test.mjs.
import test from "node:test";
import assert from "node:assert/strict";
import { existsSync, readdirSync, readFileSync } from "node:fs";
import { execFileSync } from "node:child_process";
import { createHash } from "node:crypto";
import { fileURLToPath } from "node:url";
import { CAMERAS, edges, labels } from "../docs/design/tracks/labels.mjs";

const types = {
  ico: "image/x-icon",
  jpg: "image/jpeg",
  html: "text/html; charset=utf-8",
  css: "text/css; charset=utf-8",
  js: "text/javascript; charset=utf-8",
  svg: "image/svg+xml; charset=utf-8",
  txt: "text/plain; charset=utf-8",
  webp: "image/webp",
  woff2: "font/woff2",
};
// The picture for shared links, by the name that the page gives it.
const [, shared] = /property="og:image" content="https:\/\/[^/]+\/([^"]+)"/.exec(readFileSync(new URL("../landing/index.html", import.meta.url), "utf8"));
// The addresses that it had before. Cards made then still ask for them.
const earlier = ["verdict-trail-share.jpg", "verdict-trail-share-66c9183e.jpg"];
async function preview(...options) {
  const builder = fileURLToPath(
    new URL("./landing-preview.mjs", import.meta.url),
  );
  const code = execFileSync(process.execPath, [builder, ...options], {
    maxBuffer: 16 * 1024 * 1024,
  });
  const { default: worker } = await import(
    "data:text/javascript;base64," + code.toString("base64")
  );
  return (address, method = "GET") => worker.fetch(new Request(new URL(address, "https://example.org"), { method }));
}

test("public preview is noindex and serves only the standalone landing", async () => {
  const get = await preview();
  for (const path of [
    "/",
    "/verdict-trail.css",
    "/verdict-trail.js",
    "/verdict-trail-tracks.js",
    "/verdict-trail-mark.svg",
    "/verdict-trail-favicon-40719cc1.ico",
    "/verdict-trail-sans.woff2",
    "/verdict-trail-mono.woff2",
    "/verdict-trail-blocked.webp",
    "/verdict-trail-empty.webp",
    "/verdict-trail-run.webp",
    "/verdict-trail-ready.webp",
    "/verdict-trail-mark-cut.svg",
    "/verdict-trail-mark-cut-dark.svg",
    ...earlier.map((name) => "/" + name),
    "/" + shared,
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
    const source = earlier.includes(path.slice(1)) ? "/" + shared : file;
    assert.ok(bytes.equals(readFileSync(new URL("../landing" + source, import.meta.url))), path + " is not its file");
    if (path === "/") {
      const body = bytes.toString("utf8");
      // The header decides. A tag in the page would also close the address that is open to search engines.
      assert.doesNotMatch(body, /<meta[^>]*\b(?:robots|googlebot|bingbot)\b/i);
      assert.doesNotMatch(body, /data-design/);
      const outside = [...body.matchAll(/(?:https?:)?\/\/[^"\s<]+/g)].map((m) => m[0]);
      const repository = "https://github.com/santictz/verdict-trail";
      const final = "https://verdict-trail.santiagocortez.com.ar/";
      assert.deepEqual([...new Set(outside)], [final, final + shared].concat(["", "/blob/main/docs/user-guide.md", "#readme", "/issues", "/blob/main/LICENSE"].map((part) => repository + part),
        "https://santiagocortez.com.ar/"));
    }
  }
});

test("only the final address can be listed by search engines, and only when it is asked for", async () => {
  const host = "verdict-trail.santiagocortez.com.ar";
  const final = "https://" + host + "/";
  const addresses = [
    final,
    ...["?", "?run=1", "?utm_source=x", "index.html", "verdict-trail.css", "verdict-trail-ready.webp", "runs", "/"].map((rest) => final + rest),
    "http://" + host + "/",
    "https://" + host + ":8443/",
    ...["verdict-trail-demo.example.workers.dev", "santiagocortez.com.ar", "www." + host, host + ".example.org", "x" + host].map((other) => "https://" + other + "/"),
  ];
  for (const options of [[], ["--index"]]) {
    const get = await preview(...options);
    for (const address of addresses) {
      for (const method of ["GET", "HEAD", "POST"]) {
        const listed = options.length === 1 && address === final && method !== "POST";
        const { headers } = await get(address, method);
        assert.equal(headers.get("X-Robots-Tag"), listed ? null : "noindex, nofollow", [method, address, ...options].join(" "));
      }
    }
  }
});

test("an option that the Worker does not know is an error", async () => {
  for (const options of [["--indxe"], ["--index=true"], ["--index", "--other"]]) {
    await assert.rejects(preview(...options), /Unknown option/, options.join(" "));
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
    ...[...page.matchAll(/src="([^"#][^"]*)"/g)].map((m) => m[1]),
    ...[...page.matchAll(/srcset="([^"]*)"/g)].flatMap((m) => m[1].split(",").map((one) => one.trim().split(" ")[0])),
    ...[...page.matchAll(/href="((?!https:)[^"#][^"]*)"/g)].map((m) => m[1]),
    ...[...styles.matchAll(/url\("?([^")]+)"?\)/g)].map((m) => m[1]),
    ...[...script.matchAll(/"(verdict-trail[^"]*)"/g)].map((m) => m[1]),
  ];
  const get = await preview();
  assert.ok(named.length > 0);
  for (const name of named) {
    assert.match(name, /^verdict-trail[a-z0-9.-]*[a-z0-9]$/, name);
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

// The width and the height of a JPEG.
function size(bytes) {
  let at = 2;
  while (![0xffc0, 0xffc1, 0xffc2].includes(bytes.readUInt16BE(at))) at += 2 + bytes.readUInt16BE(at + 2);
  return [bytes.readUInt16BE(at + 7), bytes.readUInt16BE(at + 5)];
}

test("a shared link shows the title, the text and the picture of the final page", async () => {
  const page = readFileSync(new URL("../landing/index.html", import.meta.url), "utf8");
  const tags = [...page.matchAll(/<meta (?:property="(?=og:)|name="(?=twitter:))([^"]+)" content="([^"]+)">/g)].map(([, name, value]) => [name, value]);
  const { "og:image:alt": alternative, ...card } = Object.fromEntries(tags);
  assert.equal(new Set(tags.map(([name]) => name)).size, tags.length, "A tag is repeated");
  const final = "https://verdict-trail.santiagocortez.com.ar/";
  assert.deepEqual(card, {
    "og:type": "website",
    "og:site_name": "VerdictTrail",
    "og:title": /<title>([^<]+)<\/title>/.exec(page)[1],
    "og:description": /<meta name="description" content="([^"]+)">/.exec(page)[1],
    "og:url": final,
    "og:image": final + shared,
    "og:image:width": "1200",
    "og:image:height": "630",
    "twitter:card": "summary_large_image",
  });
  assert.ok(alternative);
  // The size that the tags give is the one of the file: the first SOF segment of a JPEG has it.
  const bytes = Buffer.from(await (await (await preview("--index"))(card["og:image"])).arrayBuffer());
  assert.equal(bytes.readUInt16BE(0), 0xffd8, shared + " is not a JPEG");
  assert.deepEqual(size(bytes), [1200, 630]);
  // Other sites keep the picture by its address, so a new one has a new name.
  const hash = (content) => createHash("sha256").update(content).digest("hex");
  assert.equal(shared, "verdict-trail-share-" + hash(bytes).slice(0, 8) + ".jpg");
  // Only other sites ask for it: no other tag, style sheet or script names it.
  const landing = new URL("../landing/", import.meta.url);
  const names = readdirSync(landing).filter((name) => /\.(?:html|css|js|svg)$/.test(name))
    .flatMap((name) => Array(readFileSync(new URL(name, landing), "utf8").split("verdict-trail-share").length - 1).fill(name));
  assert.deepEqual(names, ["index.html"]);
});

test("the earlier addresses of the picture give the current one, which the Worker has only once", async () => {
  assert.ok(!earlier.includes(shared), "The current address is not an earlier one");
  for (const options of [[], ["--index"]]) {
    const get = await preview(...options);
    for (const name of earlier) for (const method of ["GET", "HEAD", "POST"]) {
      const [before, current] = await Promise.all([name, shared].map((path) => get("/" + path, method)));
      assert.equal(before.status, method === "POST" ? 405 : 200, name);
      assert.equal(before.status, current.status);
      assert.deepEqual([...before.headers], [...current.headers]);
      const [one, other] = await Promise.all([before, current].map(async (answer) => Buffer.from(await answer.arrayBuffer())));
      // Not deepEqual, which takes minutes to describe two pictures that differ.
      assert.ok(one.equals(other), name + " does not give the current picture");
      if (method === "GET") assert.ok(one.equals(readFileSync(new URL("../landing/" + shared, import.meta.url))));
    }
  }
  const code = execFileSync(process.execPath, [fileURLToPath(new URL("./landing-preview.mjs", import.meta.url))], { maxBuffer: 16 * 1024 * 1024 }).toString();
  assert.equal(code.split(readFileSync(new URL("../landing/" + shared, import.meta.url), "base64")).length - 1, 1);
  assert.deepEqual(readdirSync(new URL("../landing/", import.meta.url)).filter((name) => name.includes("share")), [shared]);
});

test("the picture of the README and the one for shared links are drawn from the current opening", () => {
  const read = (path) => readFileSync(new URL("../" + path, import.meta.url));
  const hash = (...parts) => parts.reduce((all, part) => all.update(part), createHash("sha256")).digest("hex");
  // A capture cannot be compared with a page. When the opening changes, run scripts/landing-share.js and write the hashes here.
  const drawn = {
    opening: "89666ee4fd2dc89fda83ef9d2f2d185f6b2ae902bafac4f6f3d448fe9a84d003",
    readme: "2905b652d0f2e38ae3f9001dc2d9c72856d1202f0e04027a836c780880bad263",
    card: "df62d72f60caf84e2f4be0e0b5bbd053b67de72bc0b8f6c754a4f2112cd6907f",
  };
  const page = text("landing/index.html");
  const opening = [/<h1>.*<\/h1>/, /<g id="ids">[^]*?\n    <\/g>/].map((part) => part.exec(page)[0]);
  assert.equal(hash(...opening, ...["mark-cut.svg", "blocked.webp", "run.webp"].map((name) => read("landing/verdict-trail-" + name))), drawn.opening);
  assert.equal(hash(read("docs/design/verdict-trail-readme.jpg")), drawn.readme);
  assert.deepEqual(size(read("docs/design/verdict-trail-readme.jpg")), [1920, 660]);
  assert.equal(hash(read("landing/" + shared)), drawn.card);
});

// The iPhone of Santiago did not follow this property, and every letter was at the upper edge of its track.
test("the identifiers of the still pictures do not need a baseline that some browsers ignore", () => {
  for (const name of readdirSync(new URL("../landing/", import.meta.url)).filter((name) => /\.(?:html|css|svg)$/.test(name)))
    assert.doesNotMatch(text("landing/" + name), /(?:dominant|alignment)-baseline|baseline-shift/, name);
});

test("the identifiers of the still pictures are where the scene puts them", () => {
  const page = text("landing/index.html");
  const groups = (svg) => [...svg.matchAll(/<g font-size=.*<\/g>/g)].map(([group]) => group);
  const [opening, , last] = [...page.matchAll(/<svg class="ids"[^]*?<\/svg>/g)].map(([svg]) => groups(svg));
  // node docs/design/tracks/labels.mjs writes them. Do not move them by hand.
  assert.deepEqual(opening, labels(CAMERAS.opening));
  assert.deepEqual(last, labels(CAMERAS.last));
  // The script that writes them repeats the geometry of scene.py. The edges that Blender wrote for the tracks that move say that it is the same.
  const tracks = JSON.parse(/const TRACKS = (\[[^]*?\]),?\n  \];/.exec(text("landing/verdict-trail-tracks.js"))[1] + "]");
  const own = edges(CAMERAS.opening);
  assert.equal(tracks.length, own.length);
  tracks.forEach((points, track) => {
    assert.ok(points.length > 40);
    for (const point of points) {
      const same = own[track].find(([along]) => Math.abs(along - point[0]) < 0.0002);
      assert.ok(same && point.every((value, i) => Math.abs(value - same[i]) < 0.001), "AC-0" + (track + 1) + " at " + point[0]);
    }
  });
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

const text = (path) => readFileSync(new URL("../" + path, import.meta.url), "utf8").replaceAll("\r\n", "\n");

test("the demo of the landing is the one of the README, and the command for the agent is the one of the guide", () => {
  const plain = (path) => text(path).replace(/\\\n/g, " ").replace(/[ \t]+/g, " ");
  const page = plain("landing/index.html");
  const commands = (pattern) => [...page.matchAll(pattern)].map(([command]) => command.trim());
  const demo = commands(/dotnet run [^\n<]+/g);
  assert.equal(demo.length, 1);
  assert.ok(plain("README.md").split("\n").includes(demo[0]), demo[0] + " is not in the README");
  for (const [path] of demo[0].matchAll(/[a-z-]+\/[^ ]+/g)) assert.ok(existsSync(new URL("../" + path, import.meta.url)), path + " does not exist");
  const agent = commands(/dotnet verdict-trail [^\n<]+/g);
  assert.equal(agent.length, 1);
  assert.ok(plain("docs/user-guide.md").split("\n").includes(agent[0]), agent[0] + " is not in the guide");
});

// NuGet tool 11 of specs/verify/nuget-tool.md.
test("the README, the guide and the landing install the published package as its readme does", () => {
  const [install] = /^dotnet new tool-manifest\ndotnet tool install [^\n]+$/m.exec(text("src/verdict-trail-cli/package-readme.md"));
  for (const path of ["README.md", "docs/user-guide.md", "landing/index.html"]) {
    const page = text(path).replace(/<\/?span[^>]*>/g, "");
    // Nothing may follow them in the line, such as another source or version.
    assert.ok(["\n", "<"].some((end) => page.includes(install + end)), path + " does not have the commands of the readme of the package");
    assert.doesNotMatch(page, /^ *verdict-trail [a-z]/m, path + " runs the local tool without dotnet");
    assert.equal(page.match(/dotnet tool install verdict-trail/g).length, 1, path + " installs it in more than one way");
    assert.doesNotMatch(page, /no package|not (?:published|on nuget\.org)|verdict-trail-package|-local\.\d/i, path);
  }
  assert.match(text("README.md"), /\[!\[NuGet\]\([^)]+\)\]\(https:\/\/www\.nuget\.org\/packages\/verdict-trail\)/);
});

test("the icon of the tab is the current mark, at an address that changes with the drawing", () => {
  const read = (path) => readFileSync(new URL("../" + path, import.meta.url));
  const hash = (path) => createHash("sha256").update(read(path)).digest("hex");
  const icons = (path) => [...read(path).toString().matchAll(/<link\b[^>]*\brel="[^"]*\bicon\b[^>]*>/g)].map(([tag]) => /\bhref="(@Assets\["[^"]+"\]|[^"]+)"/.exec(tag)[1]);
  // An .ico file cannot be compared with an SVG one. When the mark changes, draw the icon again and write both hashes here.
  const drawn = {
    mark: "6e31903f14baf992a773b42470e63bc6d9acb4a530008784d22a5722fdce9cbc",
    icon: "40719cc14a75a3a9dd492cdd2200664221099515dbb80301d935c4a76065dd12",
  };
  // Browsers keep an icon by its address. The name on the landing has the start of the hash, and @Assets adds one in the dashboard.
  const name = "verdict-trail-favicon-" + drawn.icon.slice(0, 8) + ".ico";
  assert.deepEqual(icons("landing/index.html"), [name]);
  assert.deepEqual(icons("src/verdict-trail-web/Components/App.razor"), ['@Assets["favicon.ico"]', '@Assets["verdict-trail-mark.svg"]']);
  for (const mark of ["docs/design", "landing", "src/verdict-trail-web/wwwroot"]) assert.equal(hash(mark + "/verdict-trail-mark.svg"), drawn.mark, mark);
  for (const icon of ["landing/" + name, "src/verdict-trail-web/wwwroot/favicon.ico"]) {
    assert.equal(hash(icon), drawn.icon, icon);
    const bytes = read(icon);
    const sizes = Array.from({ length: bytes.readUInt16LE(4) }, (_, i) => bytes[6 + 16 * i]);
    assert.deepEqual(sizes, [16, 32, 48], icon);
  }
});

test("the mark with the cut is the mark, with one more line", () => {
  const paths = (path) => [...text(path).matchAll(/<path d="([^"]+)" stroke="([^"]+)"( stroke-width="2")?\/>/g)].map(([, line, color, thin]) => [line, color, Boolean(thin)]);
  for (const [name, cut] of [["", "#FFFFFF"], ["-dark", "#0B1220"]]) {
    const mark = paths("docs/design/verdict-trail-mark" + name + ".svg");
    assert.equal(mark.length, 4);
    assert.deepEqual(paths("landing/verdict-trail-mark-cut" + name + ".svg"), [...mark, ["M8 6L13 34", cut, true]]);
  }
});
