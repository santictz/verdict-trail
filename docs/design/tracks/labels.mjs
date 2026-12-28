// Writes the identifiers of the pictures that do not move, as SVG text for landing/index.html: node labels.mjs
// It repeats the spine, the profile and the camera of scene.py, because the middle of a track is the middle of what is seen of it:
// its rounded side towards the camera also counts, and not only its upper face.
import { fileURLToPath } from "node:url";

// CAM of scene.py: the place of the camera, its target and its lens.
export const CAMERAS = { opening: [1.2, -17.8, 10.4, 1.1, 0, 4.9452, 36], last: [-1.2, -19, 10.5, -0.6, 0, 4.6, 36] };
const [WIDTH, HEIGHT] = [1600, 900];
// The height of the capitals and the digits of Geist Mono, and half the width of an identifier, for a size of 1.
const CAPITALS = 0.71;
const HALF = 1.5;

const add = (a, b, by = 1) => a.map((value, i) => value + b[i] * by);
const dot = (a, b) => a.reduce((sum, value, i) => sum + value * b[i], 0);
const unit = (a) => a.map((value) => value / Math.hypot(...a));
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const between = (a, b, part) => a + (b - a) * part;

// Each place of the spine: how far along, the point, and the directions across the tracks and out of their upper face.
const spine = (() => {
  const P = [[-13, -7, 0], [-8, -5.2, 0], [-3.2, -3, 0.15], [0.6, -0.2, 0.9], [3.4, 2.6, 2.4], [6.6, 4.2, 3.9], [11, 4.6, 4.6], [17, 4.4, 4.8]];
  const mirror = (a, b) => a.map((value, i) => 2 * value - b[i]);
  const Q = [mirror(P[0], P[1]), ...P, mirror(P.at(-1), P.at(-2))];
  const raw = [];
  for (let i = 1; i < Q.length - 2; i++) for (let n = 0; n < 60; n++) {
    const t = n / 60;
    const [a, b, c, d] = Q.slice(i - 1, i + 3);
    raw.push(a.map((_, k) => 0.5 * (2 * b[k] + (c[k] - a[k]) * t + (2 * a[k] - 5 * b[k] + 4 * c[k] - d[k]) * t ** 2 + (3 * b[k] - a[k] - 3 * c[k] + d[k]) * t ** 3)));
  }
  raw.push(P.at(-1));
  const end = raw.length - 1;
  const at = (i) => (i < 0 ? mirror(raw[0], raw[-i]) : i > end ? mirror(raw[end], raw[2 * end - i]) : raw[i]);
  const weights = Array.from({ length: 141 }, (_, i) => Math.exp(-0.5 * ((i - 70) / 28) ** 2));
  const total = weights.reduce((a, b) => a + b);
  const points = raw.map((_, i) => weights.reduce((sum, weight, n) => add(sum, at(i + n - 70), weight / total), [0, 0, 1.7]));
  const far = [0];
  for (let i = 1; i <= end; i++) far.push(far[i - 1] + Math.hypot(...add(points[i], points[i - 1], -1)));
  const banks = [[0, -6], [0.25, -14], [0.5, -26], [0.7, -34], [1, -30]];
  return points.map((point, i) => {
    const along = far[i] / far[end];
    const next = Math.max(1, banks.findIndex(([place]) => place >= along));
    const [[from, low], [to, high]] = [banks[next - 1], banks[next]];
    const bank = between(low, high, (along - from) / (to - from)) * Math.PI / 180;
    const way = unit(add(points[Math.min(end, i + 1)], points[Math.max(0, i - 1)], -1));
    const side = unit(cross(way, [0, 0, 1]));
    const up = cross(side, way);
    const turned = (a, b, sign) => a.map((value, k) => value * Math.cos(bank) + sign * b[k] * Math.sin(bank));
    return { along, point, side: turned(side, up, 1), up: turned(up, side, -1) };
  });
})();

// Where a camera sees a place of a track: across it, from its middle, and out of the spine.
function view([x, y, z, ...rest]) {
  const [forward, lens] = [unit(add(rest.slice(0, 3), [x, y, z], -1)), rest[3]];
  const right = unit(cross(forward, [0, 0, 1]));
  const above = cross(right, forward);
  return ({ point, side, up }, track, across, out) => {
    const from = add(add(add(point, side, (2 - track) * 1.06 + across), up, out), [x, y, z], -1);
    const scale = lens / 36 * WIDTH / dot(from, forward);
    return [WIDTH / 2 + dot(from, right) * scale, HEIGHT / 2 - dot(from, above) * scale];
  };
}

// The edges that scene.py writes with EDGES, which landing/verdict-trail-tracks.js has.
export const edges = (camera) => [0, 1, 2, 3, 4].map((track) => spine.filter(({ along }, i) => i % 3 === 0 && along >= 0.02 && along <= 0.99)
  .map((place) => [place.along, ...[0.53, -0.53].flatMap((across) => view(camera)(place, track, across, 0.3)).map((value, i) => value / (i % 2 ? HEIGHT : WIDTH))]));

// The profile of a track, as "band" in scene.py: 0.86 wide and 0.2 high, with round sides, and its middle 0.2 out of the spine.
const profile = [[0.33, -90], [-0.33, 90]].flatMap(([across, from]) => Array.from({ length: 12 }, (_, i) => (from + i * 180 / 11) * Math.PI / 180)
  .map((angle) => [across + 0.1 * Math.cos(angle), 0.2 + 0.1 * Math.sin(angle)]));

export function labels(camera) {
  const see = view(camera);
  return [0, 1, 2, 3, 4].map((track) => {
    const along = 0.49 + track * 0.009;
    const next = spine.findIndex((place) => place.along > along);
    const place = (across, out) => {
      const [a, b] = [spine[next - 1], spine[next]].map((one) => see(one, track, across, out));
      return a.map((value, i) => between(value, b[i], (along - spine[next - 1].along) / (spine[next].along - spine[next - 1].along)));
    };
    const size = Math.hypot(...add(place(0.53, 0.3), place(-0.53, 0.3), -1)) * 0.46;
    const near = spine.filter((one) => Math.abs(one.along - along) < 0.12);
    const lines = profile.map(([across, out]) => near.map((one) => see(one, track, across, out)));
    let [center, turn] = [place(0, 0.2), -40 * Math.PI / 180];
    // The middle between the two edges that are seen, along the word. The word goes to the line that is closest to it, and it is measured again from there.
    for (let round = 0; round < 6; round++) {
      const way = [Math.cos(turn), Math.sin(turn)];
      const down = [-way[1], way[0]];
      const seen = lines.map((line) => line.map((point) => add(point, center, -1)).map((point) => [dot(point, way), dot(point, down)]));
      const middles = Array.from({ length: 31 }, (_, i) => (i / 15 - 1) * HALF * size).map((x) => {
        const sides = seen.map((line) => {
          const i = line.findIndex(([at]) => at > x);
          const [a, b] = [line[i - 1], line[i]];
          return between(a[1], b[1], (x - a[0]) / (b[0] - a[0]));
        });
        return [x, (Math.min(...sides) + Math.max(...sides)) / 2];
      });
      center = add(center, down, middles.reduce((sum, [, y]) => sum + y, 0) / middles.length);
      turn += Math.atan(middles.reduce((sum, [x, y]) => sum + x * y, 0) / middles.reduce((sum, [x]) => sum + x * x, 0));
    }
    // The text starts from its baseline, because browsers do not agree on the middle of a line of SVG text.
    const [x, y] = add(center, [-Math.sin(turn), Math.cos(turn)], size * CAPITALS / 2);
    const write = (name, below) => `<text${name} transform="translate(${x.toFixed(1)} ${(y + below).toFixed(1)}) rotate(${(turn * 180 / Math.PI).toFixed(1)})">AC-0${track + 1}</text>`;
    // A shadow without blur, as the one of the canvas.
    return `<g font-size="${size.toFixed(1)}">${write("", size * 0.035 / 0.46)}${write(' class="id"', 0)}</g>`;
  });
}

if (process.argv[1] === fileURLToPath(import.meta.url)) for (const [name, camera] of Object.entries(CAMERAS)) console.log([name, ...labels(camera)].join("\n"));
