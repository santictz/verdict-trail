// Emit a self-contained Cloudflare Worker to stdout. Never walk the checkout.
import { readFileSync } from "node:fs";
const files = {};
for (const [name, type] of Object.entries({
  "index.html": "text/html",
  "verdict-trail.css": "text/css",
  "verdict-trail.js": "text/javascript",
  "verdict-trail-motion.js": "text/javascript",
  "verdict-trail-switchback.svg": "image/svg+xml",
  "verdict-trail-switchback-dark.svg": "image/svg+xml",
})) {
  files["/" + name] = [
    type,
    readFileSync(new URL("../landing/" + name, import.meta.url), "utf8"),
  ];
}

function serve(request) {
  const path = new URL(request.url).pathname;
  const file = files[path === "/" ? "/index.html" : path];
  const allowed = request.method === "GET" || request.method === "HEAD";
  const [type, body] = !allowed
    ? ["text/plain", "Method not allowed"]
    : (file ?? ["text/plain", "Not found"]);
  return new Response(request.method === "HEAD" ? null : body, {
    status: !allowed ? 405 : file ? 200 : 404,
    headers: {
      "Content-Type": type + "; charset=utf-8",
      "X-Robots-Tag": "noindex, nofollow",
      "X-Content-Type-Options": "nosniff",
      "Cache-Control": "no-cache",
      ...(!allowed && { Allow: "GET, HEAD" }),
    },
  });
}
console.log(
  "const files = " +
    JSON.stringify(files) +
    ";\nexport default {fetch: " +
    serve.toString() +
    "};",
);
