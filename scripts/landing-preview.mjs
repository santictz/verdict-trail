// Emit a self-contained Cloudflare Worker to stdout. Never walk the checkout.
import { readFileSync } from "node:fs";
const files = {};
for (const [name, type] of Object.entries({
  "index.html": "text/html",
  "verdict-trail.css": "text/css",
  "verdict-trail.js": "text/javascript",
  "verdict-trail-motion.css": "text/css",
  "verdict-trail-walk.js": "text/javascript",
  "verdict-trail-paint.js": "text/javascript",
  "verdict-trail-mark.svg": "image/svg+xml",
  "verdict-trail-mulish.woff2": "font/woff2",
  "verdict-trail-young-serif.woff2": "font/woff2",
  "verdict-trail-fixed.webp": "image/webp",
  "verdict-trail-defect.webp": "image/webp",
  "verdict-trail-link-removed.webp": "image/webp",
  "verdict-trail-protect.webp": "image/webp",
  "verdict-trail-verify.webp": "image/webp",
  "verdict-trail-review.webp": "image/webp",
  "verdict-trail-dashboard.webp": "image/webp",
  "verdict-trail-dashboard-narrow.webp": "image/webp",
  "verdict-trail-fonts-license.txt": "text/plain",
})) {
  files["/" + name] = [
    /^text|svg/.test(type) ? type + "; charset=utf-8" : type,
    readFileSync(new URL("../landing/" + name, import.meta.url), "base64"),
  ];
}

function serve(request) {
  const path = new URL(request.url).pathname;
  const file = files[path === "/" ? "/index.html" : path];
  const allowed = request.method === "GET" || request.method === "HEAD";
  const [type, body] =
    allowed && file
      ? [file[0], Uint8Array.from(atob(file[1]), (c) => c.charCodeAt(0))]
      : ["text/plain; charset=utf-8", allowed ? "Not found" : "Method not allowed"];
  return new Response(request.method === "HEAD" ? null : body, {
    status: !allowed ? 405 : file ? 200 : 404,
    headers: {
      "Content-Type": type,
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
