// A person climbs through the mist with a lantern, and its light uncovers the trail.
// Contract in specs/landing/page.md. What it adds is only for the eyes: the page says the same in words.
// With `steps`, the stops are the numbered steps of a process, in the places that have a name, and not results.
const walkTrail = (scene, names, steps = false) => {
  const NS = "http://www.w3.org/2000/svg";
  const POINTS =
    "1000,740 1100,690 1165,650 1195,620 1180,595 1130,578 1080,562 1020,550 985,530 960,512 935,505 900,500 850,487 800,474 760,466 720,455 700,443 650,430 610,418 600,408 640,395 690,385 740,383 790,373 830,365 880,360 940,350 985,338 1008,325 1000,314 970,306 900,299 870,290 840,275 808,262 808,254 840,246 890,238 950,222 990,210 1002,203 985,197 960,188 940,180 932,170 945,160 962,150"
      .split(" ")
      .map((point) => point.split(",").map(Number));
  const node = (name, attributes = {}, parent, text) => {
    const made = document.createElementNS(NS, name);
    for (const key in attributes) made.setAttribute(key, attributes[key]);
    if (text) made.textContent = text;
    parent?.append(made);
    return made;
  };
  // A smooth line through the painted trail.
  const line = POINTS.map((point, i) => {
    if (!i) return "M" + point;
    const [a, b, c, d] = [
      POINTS[Math.max(0, i - 2)],
      POINTS[i - 1],
      point,
      POINTS[Math.min(POINTS.length - 1, i + 1)],
    ];
    const bend = (p, q, r, sign) =>
      [0, 1].map((k) => p[k] + (sign * (r[k] - q[k])) / 6);
    return `C${bend(b, a, c, 1)} ${bend(c, b, d, -1)} ${c}`;
  }).join("");
  const still = matchMedia("(prefers-reduced-motion: reduce)");
  const svg = node(
    "svg",
    {
      class: "motion",
      viewBox: "0 0 1344 756",
      preserveAspectRatio: "xMidYMid slice",
      "aria-hidden": "true",
    },
    scene,
  );
  const route = node("path", { d: line, fill: "none" }, svg);
  const total = route.getTotalLength();
  // Asking the browser for a point is slow, so the trail is measured once.
  const GAP = 4;
  const TRAIL = Array.from({ length: Math.ceil(total / GAP) + 1 }, (_, i) =>
    route.getPointAtLength(Math.min(total, i * GAP)),
  );
  const pointAt = (at) => {
    const i = Math.max(0, Math.min(TRAIL.length - 2, Math.floor(at / GAP)));
    const part = Math.max(0, Math.min(1, at / GAP - i));
    const [a, b] = [TRAIL[i], TRAIL[i + 1]];
    return { x: a.x + (b.x - a.x) * part, y: a.y + (b.y - a.y) * part };
  };
  // How far along the trail a painted place is.
  const reach = (x, y) => {
    let best = [Infinity, 0];
    for (let at = 0; at <= total; at += 2) {
      const p = pointAt(at);
      const away = (p.x - x) ** 2 + (p.y - y) ** 2;
      if (away < best[0]) best = [away, at];
    }
    return best[1];
  };
  const STOPS = [
    [868, 488],
    [606, 411],
    [1006, 322],
    [806, 258],
    [1000, 204],
  ].map(([x, y]) => ({ x, y, at: reach(x, y) }));
  const symbol = {
    pass: "M-5 .5l3.5 3.5L5-4",
    fail: "M-4-4l8 8M4-4l-8 8",
    missing: "M0-5.5v6.5M0 4.6v.4",
  };
  // The flag is part of the painting: the same sky without it covers it until it is earned.
  const cover = (parent) => {
    const clip = node("clipPath", { id: scene.id + "-sky" }, node("defs", {}, parent));
    node("rect", { x: 958, y: 62, width: 42, height: 42 }, clip);
    return node(
      "image",
      {
        href: "verdict-trail-defect.webp",
        width: 1344,
        height: 756,
        "clip-path": `url(#${scene.id}-sky)`,
        class: "no-flag",
      },
      parent,
    );
  };
  const narrow = matchMedia("(max-width: 900px)");
  const compact = () => scene.clientWidth <= 1280;
  const PLACES = { pass: [868, 488], missing: [872, 490], fail: [1030, 528] };
  // Marks and words keep a readable size when the painting gets small. Everything that is placed by this size is placed
  // again in `resized`, below: it is measured before the first drawing and each time that the window changes.
  let zoom = 1;
  const measure = () => {
    zoom = Math.max(1, 756 / svg.getBoundingClientRect().height);
    svg.style.setProperty("--k", zoom);
  };
  measure();
  const drawMarks = () =>
    STOPS.map((stop, i) => {
      const place = node(
        "g",
        { transform: `translate(${stop.x} ${stop.y})` },
        svg,
      );
      const mark = node("g", { class: "mark" }, place);
      node("circle", { r: 13 }, mark);
      node("path", { class: "sign" }, mark);
      const name = node("g", { class: "name" }, mark);
      node("rect", { y: -11, height: 22, rx: 11 }, name);
      node("text", { y: 5 }, name);
      return { mark, stop, place };
    });
  const says = () => {
    const place = node("g", {}, svg);
    const bubble = node("g", { class: "says" }, place);
    node("path", { class: "paper" }, bubble);
    const first = node("text", { class: "first" }, bubble);
    const second = node("text", { class: "second" }, bubble);
    return (x, y, side, a, b, tone) => {
      place.setAttribute("transform", `translate(${x} ${y})`);
      first.textContent = a;
      second.textContent = b;
      bubble.dataset.tone = tone;
      const width =
        Math.max(first.getBBox().width, second.getBBox().width) + 32;
      const left = side === "right" ? 14 : -width - 14;
      for (const text of [first, second]) text.setAttribute("x", left + 16);
      first.setAttribute("y", -6);
      second.setAttribute("y", 15);
      bubble
        .querySelector(".paper")
        .setAttribute(
          "d",
          side === "left"
            ? `M${left + 10} -30H-24Q-14 -30 -14 -20V-6L-2 0L-14 6V18Q-14 28 -24 28H${left + 10}Q${left} 28 ${left} 18V-20Q${left} -30 ${left + 10} -30Z`
            : side === "up"
              ? `M${left + 10} -30H-58L-48 -39L-38 -30H-24Q-14 -30 -14 -20V18Q-14 28 -24 28H${left + 10}Q${left} 28 ${left} 18V-20Q${left} -30 ${left + 10} -30Z`
              : `M24 -30H${left + width - 10}Q${left + width} -30 ${left + width} -20V18Q${left + width} 28 ${left + width - 10} 28H24Q14 28 14 18V6L2 0L14 -6V-20Q14 -30 24 -30Z`,
        );
      bubble.classList.add("on");
    };
  };
  const drawWords = () => {
    const crossing = { fail: says(), missing: says() };
    const refuge = says();
    // What is on the painting now, to place it again when a size changes.
    const placed = new Map();
    const place = (bubble, where, ...what) => {
      placed.set(bubble, () => bubble(...where(), ...what));
      placed.get(bubble)();
    };
    const text = {
      fail: ["AC-01 failed", "Expected 201, got 409"],
      missing: ["AC-01 has no linked test", "Nothing proves it"],
    };
    return {
      again: () => placed.forEach((draw) => draw()),
      clear: () => (
        placed.clear(),
        svg
          .querySelectorAll(".says")
          .forEach((bubble) => bubble.classList.remove("on"))
      ),
      crossing: (tone) => {
        const wide = {
          fail: [1122, 532, "right"],
          missing: [975, 466, "right"],
        }[tone];
        const [x, y] = PLACES[tone];
        const under = () => [
          x + 48 * zoom,
          y + 13 * (0.25 + 0.75 * zoom) + 6 + 39 * zoom,
          "up",
        ];
        place(
          crossing[tone],
          () => (compact() ? under() : wide),
          ...text[tone],
          tone,
        );
      },
      refuge: (tone) =>
        place(
          refuge,
          () =>
            narrow.matches
              ? [938, 116, "left"]
              : compact()
                ? [1018, 138, "right"]
                : [1040, 118, "right"],
          ...(tone === "pass"
            ? [
                ...(steps
                  ? ["You decide", "With the evidence in view"]
                  : ["Ready for review", "A person decides"]),
                "pass",
              ]
            : ["Approval unavailable", "AC-01 blocks the review", "wait"]),
        ),
    };
  };
  const toneNow = () =>
    ["pass", "fail", "missing"].find((name) => scene.classList.contains(name));
  const show = (marks, index, tone) => {
    const { mark, place } = marks[index];
    if (!index) place.setAttribute("transform", `translate(${PLACES[tone]})`);
    mark.setAttribute("class", "mark on " + tone);
    mark.querySelector(".sign").setAttribute("d", symbol[tone]);
  };
  const reset = (marks, words, flag) => {
    for (const { mark } of marks) mark.setAttribute("class", "mark");
    words.clear();
    flag.classList.remove("gone");
    svg.classList.toggle("instant", still.matches);
  };
  const follow = (play) => {
    let last = scene.className;
    // Until it is in view it only waits, so that a run chosen before plays once.
    let begun = false;
    const begin = () => {
      begun = true;
      play();
    };
    const again = () => begun && play();
    new MutationObserver(() => {
      if (scene.className !== last) again();
      last = scene.className;
    }).observe(scene, { attributeFilter: ["class"] });
    still.addEventListener("change", begin);
    narrow.addEventListener("change", again);
    // It starts when most of the painting is in view, so that nobody misses it.
    fog.getContext("2d").drawImage(mist, 0, 0, 672, 378);
    if (still.matches) return begin();
    new IntersectionObserver(
      ([entry], seen) => {
        if (!entry.isIntersecting) return;
        seen.disconnect();
        if (!begun) begin();
      },
      { threshold: 0.45 },
    ).observe(scene);
  };
  const below = svg.cloneNode();
  below.classList.add("below");
  scene.insertBefore(below, svg);
  const noFlag = cover(below);
  const fog = document.createElement("canvas");
  // Mist is soft, so half the size is enough.
  fog.width = 672;
  fog.height = 378;
  fog.className = "fog";
  fog.setAttribute("aria-hidden", "true");
  scene.insertBefore(fog, svg);
  // Painted mist: broad pale strokes, denser towards the refuge. Drawn once.
  const mist = document.createElement("canvas");
  mist.width = 672;
  mist.height = 378;
  {
    const brush = mist.getContext("2d");
    brush.scale(0.5, 0.5);
    let seed = 7;
    const chance = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const base = brush.createLinearGradient(0, 0, 0, 756);
    base.addColorStop(0, "#dfe8e6cc");
    base.addColorStop(0.55, "#d9e4e2bb");
    base.addColorStop(1, "#cfdcda9c");
    brush.fillStyle = base;
    brush.fillRect(0, 0, 1344, 756);
    for (let i = 0; i < 210; i++) {
      const x = chance() * 1344;
      const y = chance() * 756;
      const wide = 90 + chance() * 190;
      const soft = brush.createRadialGradient(0, 0, 0, 0, 0, wide);
      const tint = ["255,253,246", "247,222,206", "190,210,212"][
        Math.floor(chance() * 2.6)
      ];
      soft.addColorStop(0, `rgba(${tint},${0.05 + chance() * 0.13})`);
      soft.addColorStop(0.6, `rgba(${tint},.04)`);
      soft.addColorStop(1, `rgba(${tint},0)`);
      brush.save();
      brush.translate(x, y);
      brush.rotate(-0.12 + chance() * 0.2);
      brush.scale(1, 0.2 + chance() * 0.16);
      brush.fillStyle = soft;
      brush.fillRect(-wide, -wide, wide * 2, wide * 2);
      brush.restore();
    }
  }
  // One dab: a soft round with uneven edges, always the same for the same place.
  const dab = (brush, x, y, radius) => {
    for (let i = 0; i < 6; i++) {
      const angle = i * 1.05 + x;
      const cx = x + Math.cos(angle) * radius * 0.42;
      const cy = y + Math.sin(angle) * radius * 0.3;
      const size = radius * (0.62 + 0.16 * Math.sin(i * 2.3 + y));
      const soft = brush.createRadialGradient(
        cx,
        cy,
        size * 0.55,
        cx,
        cy,
        size,
      );
      soft.addColorStop(0, "#000");
      soft.addColorStop(1, "#0000");
      brush.fillStyle = soft;
      brush.fillRect(cx - size, cy - size, size * 2, size * 2);
    }
  };
  const START = {
    pass: reach(1130, 578),
    narrow: reach(1132, 578),
    wide: reach(1195, 620),
  };
  const STOP = {
    pass: total,
    fail: reach(1098, 568),
    missing: reach(944, 507),
  };

  const marks = drawMarks();
  const nameMarks = () => {
    const spots = [
      "below",
      // In the opening, the text is on the left of this stop.
      steps && !narrow.matches ? "right" : "below",
      ...(narrow.matches
        ? ["left", "left", "left"]
        : compact()
          ? ["left", "right", "left"]
          : ["right", "right", "right"]),
    ];
    marks.forEach(({ mark }, i) => {
      const name = mark.querySelector(".name");
      const text = name.querySelector("text");
      text.textContent =
        steps || compact() ? names[i] : `AC-0${i + 1} ${names[i]}`;
      const width = text.getComputedTextLength() + 18;
      const side = {
        left: [-width / 2 - 19, 0],
        right: [width / 2 + 19, i === 3 ? 8 : 0],
        below: [i ? 0 : -32, 28],
      }[spots[i]];
      name.setAttribute("transform", `translate(${side})`);
      const plate = name.querySelector("rect");
      plate.setAttribute("x", -width / 2);
      plate.setAttribute("width", width);
    });
  };
  nameMarks();
  // What each mark means. On a narrow screen it goes under the painting, in the card.
  const key = document.createElement("ul");
  key.className = "key";
  // Like the drawing it explains, it is only for the eyes: the card says the result in words.
  key.setAttribute("aria-hidden", "true");
  for (const [tone, sign, meaning] of [
    ["wait", "", "Still in the mist"],
    ["pass", "✓", "Passed"],
    ["fail", "×", "Failed"],
    ["missing", "!", "No linked test"],
  ]) {
    const item = document.createElement("li");
    const mark = document.createElement("i");
    mark.className = tone;
    mark.textContent = sign;
    mark.setAttribute("aria-hidden", "true");
    item.append(mark, meaning);
    key.append(item);
  }
  const placeKey = () =>
    narrow.matches
      ? document.querySelector(".panel")?.prepend(key)
      : scene.append(key);
  if (!steps) {
    placeKey();
    narrow.addEventListener("change", placeKey);
  }
  const halo = node(
    "radialGradient",
    { id: scene.id + "-light" },
    node("defs", {}, svg),
  );
  for (const [offset, opacity] of [
    [0, 0.75],
    [0.25, 0.4],
    [1, 0],
  ])
    node(
      "stop",
      { offset, "stop-color": "#ffd58a", "stop-opacity": opacity },
      halo,
    );
  const light = node(
    "circle",
    { class: "light", r: 95, fill: `url(#${scene.id}-light)` },
    svg,
  );
  // The person. A side view, 100 units tall, with the feet at (0, 0) and the face to the right.
  // Knees and elbows are worked out from where the feet and hands are, so a planted foot does not slide.
  const walker = node("g", { class: "walker" }, svg);
  walker.innerHTML = `
  <ellipse class="shade" cx="-3" cy="1" rx="21" ry="4.200"/>
  <g class="turn">
    <path class="far limb" data-part="arm-far"/><circle class="skin" r="2.600" data-part="hand-far"/>
    <path class="far leg" data-part="thigh-far"/><path class="far leg shin" data-part="shin-far"/><path class="boot" data-part="foot-far"/>
    <path class="near leg" data-part="thigh-near"/><path class="near leg shin" data-part="shin-near"/><path class="boot" data-part="foot-near"/>
    <g data-part="body">
      <path class="roll" d="M-20-36q0-4.500 5-4.500h8q4 0 4 4.200t-4 4.300h-8.500q-4.500 0-4.500-4z"/>
      <path class="pack" d="M-6-37q-11 2-14.500-3q-2.500-14 1.500-25q4-6 13-3.500z"/>
      <path class="pack-light" d="M-8-66q-7-1.500-9.500 2.500q-2 6-2 12q5-3 11.500-3z"/>
      <path class="coat" d="M-6.500-36q-1.500-4 .5-1q-1.500-1-1-8q-1.500-13 1.500-25q2-5 7.500-4.500q5.500.5 7 6q2 9 1.500 17q0 9 2 18.500q-9 4-20 1.500z" transform="translate(0 6)"/>
      <path class="coat-shade" d="M-6.500-31q-2.500-20 1.500-33q1.500-3 4-3.500q-3 8-2 18q.5 12 2.500 19.500q-3 .2-6-1z"/>
      <path class="coat-light" d="M4-66q4 2.500 4.800 8q1.200 8 1 14q-3.500-3-4.800-9z"/>
      <path class="strap" d="M-3-67q6 5 4 17q-1.500 6-7 9"/>
      <path class="skin" d="M-1.500-73.500l6-.5l.5 6q-3.500 2.500-6.500 0z"/>
      <path class="scarf" d="M-3.500-70.500q4.500 3 9.500-.5l.7 4q-5 3.500-10.700.5z"/>
      <path class="skin" d="M-3-80q-.5-6.500 5-6.500q5 .3 5 5l1.400 2.700l-1.500.6q0 4.700-3.600 4.700q-5.500.2-6.300-6.500z"/>
      <path class="hair" d="M-3.800-77q-1.500-6 1.500-8.500l3.300.5q-1 4-2.300 4.500q.2 4-.7 6q-1.500-.8-1.800-2.500z"/>
      <path class="hat" d="M-10-81.500q3.500-1.700 6.500-2q.5-6.800 5.500-6.800q5 .1 5.700 6.300q3.300.2 6.300 1.700q-11 3-24 .8z"/>
      <path class="band" d="M-3.600-84.300q5.500 1.300 11.300-.2l.2 1.700q-6 1.500-11.700.3z"/>
    </g>
    <g class="lamp" data-part="lamp"><path class="ring" d="M-2.600 3.500q0-3.500 2.600-3.500t2.600 3.500"/><path class="top" d="M-4 5.500l1.500-2.500h5l1.500 2.500z"/><path class="cage" d="M-3.600 5.500h7.200l.6 8.500h-8.400z"/><path class="flame" d="M0 7q2.500 3 0 5.800q-2.500-2.800 0-5.800z"/><path class="top" d="M-4.700 14h9.400v1.800h-9.400z"/></g>
    <path class="near limb" data-part="arm-near"/><circle class="skin" r="2.700" data-part="hand-near"/>
  </g>`;
  const parts = Object.fromEntries(
    [...walker.querySelectorAll("[data-part]")].map((part) => [
      part.dataset.part,
      part,
    ]),
  );
  const turn = walker.querySelector(".turn");
  const THIGH = 22.5;
  const SHIN = 22.5;
  const STEP = 21; // half the distance a planted foot covers under the body
  const PLANTED = 0.6; // part of the cycle that each foot is on the ground
  const CYCLE = (STEP * 2) / PLANTED; // ground covered by one full cycle
  const mid = (a, b, first, second, side) => {
    const [dx, dy] = [b[0] - a[0], b[1] - a[1]];
    const far = Math.min(Math.hypot(dx, dy), first + second - 0.01);
    const along = (first ** 2 - second ** 2 + far ** 2) / (2 * far);
    const out = Math.sqrt(Math.max(0, first ** 2 - along ** 2)) * side;
    const [ux, uy] = [dx / far, dy / far];
    return [a[0] + ux * along + uy * out, a[1] + uy * along - ux * out];
  };
  const xy = (point) => point.map((value) => value.toFixed(2)).join(" ");
  const ease = (t) => t * t * (3 - 2 * t);
  const foot = (cycle) => {
    const u = ((cycle % 1) + 1) % 1;
    if (u < PLANTED) {
      const t = u / PLANTED;
      // Heel first, flat, then the heel lifts.
      const tilt =
        t < 0.18
          ? -16 * (1 - t / 0.18)
          : t > 0.72
            ? 34 * ((t - 0.72) / 0.28)
            : 0;
      return {
        x: STEP - 2 * STEP * t,
        y: t > 0.72 ? -3.4 * ((t - 0.72) / 0.28) : 0,
        tilt,
      };
    }
    const t = (u - PLANTED) / (1 - PLANTED);
    return {
      x: -STEP + 2 * STEP * ease(t),
      y: -3.4 * (1 - t) - 7 * Math.sin(Math.PI * t),
      tilt: 34 - 50 * ease(t),
    };
  };
  // walk goes from 0 (standing) to 1 (full stride).
  const pose = (cycle, walk) => {
    const hipY = -48.4 + walk * (1.1 * Math.cos(cycle * 4 * Math.PI) + 1.6);
    const hip = [0, hipY];
    for (const [side, shift, rest] of [
      ["near", 0, 4],
      ["far", 0.5, -5],
    ]) {
      const at = foot(cycle + shift);
      const ankle = [at.x * walk + rest * (1 - walk), -4 + at.y * walk];
      const knee = mid(hip, ankle, THIGH, SHIN, 1);
      parts["thigh-" + side].setAttribute("d", `M${xy(hip)}L${xy(knee)}`);
      parts["shin-" + side].setAttribute("d", `M${xy(knee)}L${xy(ankle)}`);
      parts["foot-" + side].setAttribute(
        "d",
        "M-3.600-2.500h6q1 2.500 5.400 3.600q1.500 1 1 2.900h-12.200q-1-3-.2-6.500z",
      );
      parts["foot-" + side].setAttribute(
        "transform",
        `translate(${xy(ankle)}) rotate(${(at.tilt * walk).toFixed(1)})`,
      );
    }
    const lean = 3 + 4 * walk;
    const drop = hipY + 45.5;
    parts.body.setAttribute(
      "transform",
      `translate(0 ${drop.toFixed(2)}) rotate(${lean.toFixed(1)} 0 -45)`,
    );
    const shoulder = [2.5, -62.5 + drop];
    const swing = Math.sin(cycle * 2 * Math.PI) * walk;
    // The far arm swings against the far leg. The near one holds the lantern ahead and hardly moves.
    const back = [
      shoulder[0] + 2 - swing * 13,
      -40 + drop - Math.abs(swing) * 3,
    ];
    const elbow = mid(shoulder, back, 12.5, 12, -1);
    parts["arm-far"].setAttribute(
      "d",
      `M${xy(shoulder)}L${xy(elbow)}L${xy(back)}`,
    );
    parts["hand-far"].setAttribute("transform", `translate(${xy(back)})`);
    const hand = [19 + swing * 1.2, -56 + drop - (1 - walk) * 5];
    const bend = mid(shoulder, hand, 12.5, 12, -1);
    parts["arm-near"].setAttribute(
      "d",
      `M${xy(shoulder)}L${xy(bend)}L${xy(hand)}`,
    );
    parts["hand-near"].setAttribute("transform", `translate(${xy(hand)})`);
    parts.lamp.setAttribute(
      "transform",
      `translate(${xy(hand)}) rotate(${(-swing * 7).toFixed(1)})`,
    );
    return [hand[0], hand[1] + 10];
  };
  let facing = -1;
  let shown = [0, 0, 0];
  const put = (at, cycle, walk) => {
    shown = [at, cycle, walk];
    const p = pointAt(at);
    const size = (0.28 + 0.62 * ((p.y - 150) / 590)) * (0.72 + 0.28 * zoom);
    const [x, y] = pose(cycle, walk);
    // Turning takes a moment, and never makes the figure flat.
    const wide = Math.sign(facing || 1) * Math.max(0.14, Math.abs(facing));
    turn.setAttribute("transform", `scale(${wide.toFixed(2)} 1)`);
    walker.setAttribute("transform", `translate(${p.x} ${p.y}) scale(${size})`);
    light.setAttribute(
      "transform",
      `translate(${p.x + x * size * wide} ${p.y + y * size}) scale(${size * 1.6})`,
    );
    return size;
  };
  const heading = (at) => {
    const ahead = pointAt(Math.min(total, at + 8));
    return ahead.x >= pointAt(at).x - 0.4 ? 1 : -1;
  };
  svg.prepend(light);
  const lit = node(
    "rect",
    { class: "lit", x: 1001.5, y: 133.5, width: 7.6, height: 9.4, rx: 1 },
    below,
  );
  const words = drawWords();
  if (steps) {
    svg.classList.add("steps-walk");
    marks.forEach(({ mark, place }, i) => {
      if (!names[i]) place.style.display = "none";
      else
        node("text", { class: "count", y: 5.5 }, mark).textContent = names
          .slice(0, i + 1)
          .filter(Boolean).length;
    });
  }
  const resized = () => {
    svg.classList.toggle("compact", compact());
    measure();
    nameMarks();
    words.again();
    put(...shown);
  };
  new ResizeObserver(resized).observe(svg);
  document.fonts?.ready.then(resized);
  let frame;
  const play = () => {
    cancelAnimationFrame(frame);
    const tone = toneNow();
    reset(marks, words, noFlag);
    lit.classList.remove("on");
    marks.forEach(({ mark, place }, i) => {
      if (!i) place.setAttribute("transform", `translate(${PLACES[tone]})`);
      mark.setAttribute("class", "mark wait");
      mark.querySelector(".sign").removeAttribute("d");
    });
    const finish = () => {
      if (tone === "pass") {
        fog.classList.add("done");
        noFlag.classList.add("gone");
        lit.classList.add("on");
      }
      words.refuge(tone);
    };
    fog.classList.toggle("instant", still.matches);
    below.classList.toggle("instant", still.matches);
    const brush = fog.getContext("2d");
    brush.globalCompositeOperation = "source-over";
    brush.setTransform(0.5, 0, 0, 0.5, 0, 0);
    brush.clearRect(0, 0, 1344, 756);
    fog.classList.remove("done");
    brush.drawImage(mist, 0, 0, 1344, 756);
    brush.globalCompositeOperation = "destination-out";
    const end = STOP[tone];
    let painted = 0;
    const paint = (at) => {
      for (; painted < at; painted += 26) {
        const p = pointAt(painted);
        // The light shows the obstacle, not what is behind it.
        const room = tone === "pass" ? Infinity : 105 + (end - painted) * 0.5;
        dab(brush, p.x, p.y, Math.min(room, 120 + (p.y - 150) * 0.22));
      }
    };
    if (still.matches) {
      paint(end);
      facing = heading(end - 10);
      put(end, 0, 0);
      marks.forEach((_, i) => (tone === "pass" || !i) && show(marks, i, tone));
      if (tone !== "pass") words.crossing(tone);
      return finish();
    }
    let at =
      tone === "pass" ? START.pass : narrow.matches ? START.narrow : START.wide;
    let before;
    let cycle = 0;
    let walk = 0;
    let scale = 0.7;
    facing = heading(at);
    let next = 0;
    let wait = 0;
    const tick = (now) => {
      const passed = Math.min(50, now - (before ?? now));
      before = now;
      frame = requestAnimationFrame(tick);
      if (at < end) {
        const pace = Math.min(1, 0.25 + (end - at) / 45);
        const from = at;
        at = Math.min(
          end,
          at + passed * pace * (tone === "pass" ? 0.34 * (0.4 + scale) : 0.09),
        );
        walk = Math.min(pace, walk + passed / 350);
        facing += Math.max(
          -passed / 190,
          Math.min(passed / 190, heading(at) - facing),
        );
        scale = put(at, cycle, walk);
        // The steps match the ground covered, up to a brisk pace.
        cycle += Math.min((at - from) / (CYCLE * scale), passed * 0.0027);
        paint(Math.min(end, at + 45));
        while (tone === "pass" && next < 5 && at >= marks[next].stop.at)
          show(marks, next++, "pass");
        if (at < end) return;
        if (tone !== "pass") {
          // Blocked: the walk ends here, and what is further on stays in the mist, unmarked.
          show(marks, 0, tone);
          words.crossing(tone);
          wait = 450;
          return;
        }
      }
      if (walk > 0) put(at, cycle, (walk = Math.max(0, walk - passed / 260)));
      wait -= passed;
      if (wait > 0 || walk > 0) return;
      cancelAnimationFrame(frame);
      finish();
    };
    put(at, 0, 0);
    frame = requestAnimationFrame(tick);
  };
  follow(play);
};

walkTrail(
  document.getElementById("process"),
  [
    "You agree on what it must do",
    "Your agent changes the code",
    "VerdictTrail runs the tests",
    "",
    "Each requirement gets a result",
  ],
  true,
);
walkTrail(document.getElementById("scene"), [
  "Adjacent booking",
  "Overlapping booking",
  "Other equipment",
  "Invalid interval",
  "Concurrent booking",
]);
