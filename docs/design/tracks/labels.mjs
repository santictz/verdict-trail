// Writes the identifiers of a picture that does not move, as SVG text for landing/index.html.
// node labels.mjs                 The opening, from the edges in landing/verdict-trail-tracks.js.
// node labels.mjs EDGES.json      Another camera, from the file that scene.py writes with EDGES. The last picture has the default CAM.
import { readFileSync } from "node:fs";

const read = (path) => readFileSync(path, "utf8");
const tracks = process.argv[2]
  ? JSON.parse(read(process.argv[2]))
  : JSON.parse(/const TRACKS = (\[[^]*?\]),?\n  \];/.exec(read(new URL("../../../landing/verdict-trail-tracks.js", import.meta.url)))[1] + "]");
const [width, height] = [1600, 900];

// The middle of a track and its width there, as in the script of the landing.
function middle(points, along) {
  const next = points.findIndex(([at]) => at > along);
  const [before, after] = [points[next - 1], points[next]];
  const part = (along - before[0]) / (after[0] - before[0]);
  const [, ax, ay, bx, by] = before.map((value, i) => value + (after[i] - value) * part);
  return [(ax + bx) / 2 * width, (ay + by) / 2 * height, Math.hypot((ax - bx) * width, (ay - by) * height)];
}
tracks.forEach((points, track) => {
  const along = 0.49 + track * 0.009;
  const [x, y, wide] = middle(points, along);
  const [nextX, nextY] = middle(points, along + 0.006);
  const turn = (Math.atan2(nextY - y, nextX - x) * 180 / Math.PI).toFixed(1);
  const write = (name, down) => `<text${name} transform="translate(${x.toFixed(1)} ${(y + down).toFixed(1)}) rotate(${turn})">AC-0${track + 1}</text>`;
  // A shadow without blur, as the one of the canvas.
  console.log(`<g font-size="${(wide * 0.46).toFixed(1)}">${write("", wide * 0.035)}${write(' class="id"', 0)}</g>`);
});
