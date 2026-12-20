// The highlight can only travel along the portion of the trail that was reached.
const track = document.querySelector(".track");
const story = document.querySelector("#story");
const rails = track.querySelector(".rails");
const markers = Array.from(track.querySelectorAll(".station i"));
const motion = matchMedia("(prefers-reduced-motion: no-preference)");
const narrow = matchMedia("(max-width: 640px)");
const full = rails
  .querySelector("#trunk")
  .getAttribute("d")
  .replace(" M610 69", "L600 76L610 69");
const segments = {
  pass: full,
  fail: full.slice(0, full.indexOf("H510")),
  missing: full.slice(0, full.indexOf("L610")),
};
const overlay = document.createElementNS(rails.namespaceURI, "svg");
overlay.classList.add("travel");
overlay.setAttribute("aria-hidden", "true");
overlay.setAttribute("preserveAspectRatio", "none");
rails.append(overlay);
const sign = document.createElement("span");
sign.className = "breakpoint";
sign.setAttribute("aria-hidden", "true");
track.append(sign);
const draw = (d, name) => {
  const path = document.createElementNS(rails.namespaceURI, "path");
  path.setAttribute("d", d);
  path.setAttribute("class", name);
  overlay.append(path);
  return path;
};
function showTrail() {
  const state = story.className;
  const mobile = narrow.matches;
  const target = state === "pass" ? markers[3] : markers[1];
  const anchor = track.getBoundingClientRect();
  const centers = markers.map((node) => {
    const rect = node.getBoundingClientRect();
    return rect.y + rect.height / 2 - anchor.y;
  });
  const gap = (centers[1] + centers[2]) / 2;
  const y = state === "missing" ? gap : centers[state === "pass" ? 3 : 1];
  const height = mobile ? anchor.height : 180;
  const width = mobile ? anchor.width : 1200;
  const dimensions = "0 0 " + width + " " + height;
  rails.setAttribute("viewBox", dimensions);
  overlay.setAttribute("viewBox", dimensions);
  overlay.setAttribute("width", width);
  overlay.setAttribute("height", height);
  overlay.replaceChildren();
  if (mobile) draw("M19 " + centers[0] + "V" + centers[3], "base-rail");
  const path = mobile ? "M19 " + centers[0] + "V" + y : segments[state];
  draw(path, "reached");
  const beam = draw(path, "runner");
  const length = beam.getTotalLength();
  if (state === "missing") {
    const end = beam.getPointAtLength(length).matrixTransform(beam.getScreenCTM());
    sign.style.left = end.x - anchor.left + "px";
    sign.style.top = end.y - anchor.top + "px";
  }
  const tail = mobile ? 14 : 32;
  beam.setAttribute("stroke-dasharray", tail + " " + (length + tail * 2));
  const stop = state === "missing" ? sign : target;
  for (const node of [...markers, sign]) {
    node.getAnimations().forEach((animation) => animation.cancel());
  }
  if (!motion.matches) return;
  const duration = state === "pass" ? 4400 : 3200;
  const hit =
    state === "pass" ? (mobile ? 0.84 : 0.74) : state === "fail" ? 0.49 : 0.38;
  const end = state === "pass" ? 0.86 : hit;
  beam.animate(
    [
      { strokeDashoffset: tail, opacity: 1, offset: 0 },
      { strokeDashoffset: -length, opacity: 1, offset: end },
      { strokeDashoffset: -length, opacity: 0, offset: 1 },
    ],
    { duration, iterations: Infinity },
  );
  const color = {
    fail: "255,106,95",
    pass: "101,227,194",
    missing: "250,196,117",
  }[state];
  const ring = (radius, alpha) =>
    "0 0 0 " +
    radius +
    "px rgba(" +
    color +
    "," +
    alpha +
    "), 0 0 22px rgba(" +
    color +
    ",0.36)";
  stop.animate(
    [
      { boxShadow: ring(0, 0), offset: 0 },
      { boxShadow: ring(0, 0), offset: hit - 0.035 },
      { boxShadow: ring(4, 0.8), offset: hit },
      { boxShadow: ring(mobile ? 15 : 23, 0), offset: Math.min(1, hit + 0.16) },
      { boxShadow: ring(0, 0), offset: 1 },
    ],
    { duration, iterations: Infinity },
  );
}
new ResizeObserver(showTrail).observe(track);
new MutationObserver(showTrail).observe(story, {
  attributes: true,
  attributeFilter: ["class"],
});
motion.addEventListener("change", showTrail);
narrow.addEventListener("change", showTrail);
showTrail();
