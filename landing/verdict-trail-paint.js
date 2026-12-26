// Further down, each step is a pencil drawing that the brush colours as the page scrolls.
// What is painted stays painted. Without JavaScript, on paper or with reduced motion, it is simply the painting.
const W = 576;
const H = 432;
const ROWS = 5;
const SLOPE = 46;
{
  const still = matchMedia("(prefers-reduced-motion: reduce)");
  const easel = (img) => {
    const canvas = document.createElement("canvas");
    canvas.width = W;
    canvas.height = H;
    canvas.setAttribute("aria-hidden", "true");
    const pen = canvas.getContext("2d", { willReadFrequently: true });
    pen.drawImage(img, 0, 0, W, H);
    const image = pen.getImageData(0, 0, W, H);
    const { data } = image;
    const grey = new Float32Array(W * H);
    for (let i = 0; i < grey.length; i++)
      grey[i] =
        0.3 * data[i * 4] + 0.59 * data[i * 4 + 1] + 0.11 * data[i * 4 + 2];
    // A pencil line is where the painting is darker than what surrounds it.
    const blur = (from, step, size, lines, jump) => {
      const to = new Float32Array(from.length);
      const R = 5;
      for (let line = 0; line < lines; line++) {
        const at = (i) =>
          line * jump + Math.max(0, Math.min(size - 1, i)) * step;
        let sum = 0;
        for (let i = -R; i <= R; i++) sum += from[at(i)];
        for (let i = 0; i < size; i++) {
          to[at(i)] = sum / (2 * R + 1);
          sum += from[at(i + R + 1)] - from[at(i - R)];
        }
      }
      return to;
    };
    const around = blur(blur(grey, 1, W, H, W), W, H, W, 1);
    for (let i = 0; i < grey.length; i++) {
      const line = Math.max(0, 1 - grey[i] / (around[i] + 1) - 0.015) * 2.1;
      const wash = (1 - grey[i] / 255) * 0.2;
      const dark = Math.min(0.8, line + wash);
      data[i * 4] = 247 - dark * 190;
      data[i * 4 + 1] = 244 - dark * 172;
      data[i * 4 + 2] = 234 - dark * 168;
      data[i * 4 + 3] = 255;
    }
    pen.putImageData(image, 0, 0);
    pen.globalCompositeOperation = "destination-out";

    // The brush: bristles across its width, each with its own pressure, ahead or behind the others.
    let seed = 11;
    const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    const band = (H + SLOPE) / ROWS;
    const bristles = Array.from({ length: 46 }, (_, i) => {
      const across = i / 45 - 0.5;
      const edge = Math.abs(across) * 2;
      return {
        across: across * band * 1.5,
        lag: random() * 34 + edge * edge * 60,
        wide: 3 + random() * 4,
        press: edge > 0.75 ? 0.35 + random() * 0.4 : 0.75 + random() * 0.25,
      };
    });
    const run = W + 190;
    let done = 0;
    const paint = (share) => {
      const from = done * ROWS;
      const to = share * ROWS;
      for (let row = Math.floor(from); row < Math.min(ROWS, to); row++) {
        const start = Math.max(0, from - row) * run;
        const stop = Math.min(1, to - row) * run;
        const right = row % 2 === 0;
        for (const { across, lag, wide, press } of bristles) {
          const a = start - lag - 40;
          const b = stop - lag - 40;
          const x = (d) => (right ? d : W - d);
          const y = (d) =>
            (row + 0.5) * band -
            (SLOPE * x(d)) / W +
            across +
            5 * Math.sin(d / 75 + row);
          pen.globalAlpha = press;
          pen.lineWidth = wide;
          pen.beginPath();
          pen.moveTo(x(a), y(a));
          for (let d = a + 24; d < b; d += 24) pen.lineTo(x(d), y(d));
          pen.lineTo(x(b), y(b));
          pen.stroke();
        }
      }
      done = share;
      if (share === 1) canvas.classList.add("done");
    };
    const frame = document.createElement("span");
    frame.className = "easel";
    img.before(frame);
    frame.append(img, canvas);

    let moving = 0;
    let before;
    // From the moment a quarter of it shows until it is whole and near the middle of the window.
    const goal = () => {
      const { top, height } = frame.getBoundingClientRect();
      const first = innerHeight - height * 0.25;
      const last = Math.max(innerHeight * 0.12, (innerHeight - height) * 0.45);
      return Math.max(
        0,
        Math.min(1, (first - top) / Math.max(120, first - last)),
      );
    };
    const tick = (now) => {
      const passed = Math.min(50, now - (before ?? now - 16));
      before = now;
      const left = goal() - done;
      if (left <= 0) return void (moving = 0);
      const share =
        left < 0.002
          ? done + left
          : done + left * (1 - Math.exp(-passed / 110));
      paint(share);
      moving = share < 1 ? requestAnimationFrame(tick) : 0;
    };
    const look = () => {
      if (done === 1)
        return (
          removeEventListener("scroll", look),
          removeEventListener("resize", look)
        );
      if (still.matches) return paint(1);
      if (moving || goal() <= done) return;
      before = undefined;
      moving = requestAnimationFrame(tick);
    };
    addEventListener("scroll", look, { passive: true });
    addEventListener("resize", look);
    still.addEventListener("change", look);
    look();
  };
  // Each sketch is drawn shortly before its turn, so opening the page costs nothing more.
  // It measures the distance itself: inside a frame of another site, an observer ignores its margin.
  const waiting = new Set(document.querySelectorAll(".steps img"));
  const prepare = () => {
    for (const img of waiting) {
      if (img.getBoundingClientRect().top > innerHeight + 1500) continue;
      waiting.delete(img);
      img.loading = "eager";
      img
        .decode()
        .then(() => {
          // Colour that somebody is already looking at is not taken away.
          if (!still.matches && img.getBoundingClientRect().top >= innerHeight)
            easel(img);
        })
        .catch(() => {}); // Opened as a file, the browser does not let a page read its pictures: they stay painted.
    }
    if (!waiting.size) removeEventListener("scroll", prepare);
  };
  addEventListener("scroll", prepare, { passive: true });
  prepare();
}
