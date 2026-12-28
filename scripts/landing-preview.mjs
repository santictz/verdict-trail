// Emit a self-contained Cloudflare Worker to stdout. Never walk the checkout.
// With --index, search engines can list the final address. Without it, nothing can be listed.
import { readFileSync } from "node:fs";
const options = process.argv.slice(2).join(" ");
if (options && options !== "--index") throw new Error("Unknown option: " + options);
const listed = options ? "https://verdict-trail.santiagocortez.com.ar/" : null;
const files = {};
for (const [name, type] of Object.entries({
  "index.html": "text/html",
  "verdict-trail.css": "text/css",
  "verdict-trail.js": "text/javascript",
  "verdict-trail-tracks.js": "text/javascript",
  "verdict-trail-mark.svg": "image/svg+xml",
  "verdict-trail-mark-cut.svg": "image/svg+xml",
  "verdict-trail-mark-cut-dark.svg": "image/svg+xml",
  "verdict-trail-favicon-40719cc1.ico": "image/x-icon",
  "verdict-trail-sans.woff2": "font/woff2",
  "verdict-trail-mono.woff2": "font/woff2",
  "verdict-trail-blocked.webp": "image/webp",
  "verdict-trail-empty.webp": "image/webp",
  "verdict-trail-run.webp": "image/webp",
  "verdict-trail-ready.webp": "image/webp",
  "verdict-trail-share-df62d72f.jpg": "image/jpeg",
  "verdict-trail-fonts-license.txt": "text/plain",
})) {
  files["/" + name] = [
    /^text|svg/.test(type) ? type + "; charset=utf-8" : type,
    readFileSync(new URL("../landing/" + name, import.meta.url), "base64"),
  ];
}
// Another name of a file, without a second copy. Cards made before ask for the earlier addresses of the picture.
const card = Object.keys(files).find((name) => name.startsWith("/verdict-trail-share-"));
const names = {
  "/": "/index.html",
  "/verdict-trail-share.jpg": card,
  "/verdict-trail-share-66c9183e.jpg": card,
};

function serve(request) {
  const path = new URL(request.url).pathname;
  const file = files[Object.hasOwn(names, path) ? names[path] : path];
  const allowed = request.method === "GET" || request.method === "HEAD";
  const [type, body] =
    allowed && file
      ? [file[0], Uint8Array.from(atob(file[1]), (c) => c.charCodeAt(0))]
      : ["text/plain; charset=utf-8", allowed ? "Not found" : "Method not allowed"];
  return new Response(request.method === "HEAD" ? null : body, {
    status: !allowed ? 405 : file ? 200 : 404,
    headers: {
      "Content-Type": type,
      ...(!(allowed && request.url === listed) && { "X-Robots-Tag": "noindex, nofollow" }),
      "X-Content-Type-Options": "nosniff",
      "Cache-Control": "no-cache",
      ...(!allowed && { Allow: "GET, HEAD" }),
    },
  });
}
console.log(
  "const files = " +
    JSON.stringify(files) +
    ";\nconst names = " +
    JSON.stringify(names) +
    ";\nconst listed = " +
    JSON.stringify(listed) +
    ";\nexport default {fetch: " +
    serve.toString() +
    "};",
);
