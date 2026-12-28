// Checks of the identifiers, the claim and the last picture of specs/landing/page.md, on a local HTTP preview. It takes one or two minutes.
// playwright-cli open http://127.0.0.1:18743/
// playwright-cli run-code "$(cat scripts/landing-identifiers.js)"
async (page) => {
  const errors = [];
  const check = (ok, message) => {
    if (!ok) errors.push(message);
  };
  page.on("pageerror", error => errors.push("The page throws " + error.message));
  const root = page.url().split(/[?#]/)[0];
  const all = "AC-01,AC-02,AC-03,AC-04,AC-05";

  // The pictures that do not move: each identifier is whole, in view, and on a blue track of its own.
  const pictures = () => page.evaluate(async () => {
    const found = {};
    for (const [name, place] of [["opening", ".art"], ["last picture", ".start"], ["still tracks", ".journey:not(.live)"]]) {
      const area = document.querySelector(place);
      const image = area?.querySelector("img");
      if (!image) continue;
      image.loading = "eager";
      await image.decode();
      const box = image.getBoundingClientRect();
      const style = getComputedStyle(image);
      const canvas = document.createElement("canvas");
      canvas.width = box.width;
      canvas.height = box.height;
      const context = canvas.getContext("2d", { willReadFrequently: true });
      // The same place that object-fit gives it.
      const fit = Math.max(box.width / image.naturalWidth, box.height / image.naturalHeight);
      const [w, h] = style.objectFit === "cover" ? [image.naturalWidth * fit, image.naturalHeight * fit] : [box.width, box.height];
      const [px, py] = style.objectPosition.split(" ").map(value => parseFloat(value) / 100);
      context.drawImage(image, (box.width - w) * px, (box.height - h) * py, w, h);
      const blue = (x, y) => {
        const [r, , b, a] = context.getImageData(x - box.left, y - box.top, 1, 1).data;
        return a > 200 && b - r > 40;
      };
      const frame = (area.closest(".hero") ?? area).getBoundingClientRect();
      const labels = [...area.querySelectorAll("svg.ids")].flatMap(svg => {
        const texts = svg.querySelector("use") ? [...document.querySelectorAll("#ids .id")] : [...svg.querySelectorAll(".id")];
        const matrix = svg.getScreenCTM();
        return texts.map(text => {
          const size = text.getBBox();
          const at = (x, y) => new DOMPoint(size.x + size.width * x, size.y + size.height * y).matrixTransform(text.transform.baseVal.consolidate().matrix).matrixTransform(matrix);
          const corners = [[0, 0.2], [1, 0.2], [0, 0.8], [1, 0.8]].map(corner => at(...corner));
          const center = at(0.5, 0.5);
          return { text: text.textContent, white: getComputedStyle(text).fill === "rgb(255, 255, 255)", hidden: svg.getAttribute("aria-hidden") === "true",
            whole: corners.every(({ x, y }) => x >= 0 && x <= innerWidth && y >= frame.top && y <= frame.bottom),
            on: [0, 0.25, 0.5, 0.75, 1].every(x => { const { x: left, y } = at(x, 0.5); return blue(left, y); }), x: center.x, y: center.y };
        });
      });
      // Between two of them there is the gap of the two tracks.
      const apart = labels.slice(1).every((to, i) => Array.from({ length: 60 }, (_, n) => (n + 1) / 61)
        .some(part => !blue(labels[i].x + (to.x - labels[i].x) * part, labels[i].y + (to.y - labels[i].y) * part)));
      const copy = [];
      if (place !== ".art") for (const el of area.querySelectorAll("h2, h3, .lede, .cmd, .note, li p")) {
        const range = document.createRange();
        range.selectNodeContents(el);
        for (const line of el.matches(".cmd") ? [el.getBoundingClientRect()] : range.getClientRects())
          for (let x = line.left; x <= line.right; x += 4) for (let y = line.top - 8; y <= line.bottom + 8; y += 4)
            if (x >= box.left && x < box.right && y >= box.top && y < box.bottom && blue(x, y)) copy.push(el.textContent.trim().slice(0, 20));
      }
      found[name] = { labels, apart, copy: [...new Set(copy)], width: box.width, left: box.left, right: box.right, cut: Math.max(0, box.bottom - frame.bottom) };
    }
    return found;
  });
  const still = async (when, names) => {
    const found = await pictures();
    for (const name of names) {
      const { labels, apart, copy } = found[name];
      check(labels.map(({ text }) => text).join() === all, "The " + name + " has the identifiers " + labels.map(({ text }) => text) + when);
      for (const { text, ...facts } of labels) for (const fact of ["white", "hidden", "whole", "on"]) check(facts[fact], text + " of the " + name + " is not " + fact + when);
      check(apart, "Two identifiers of the " + name + " share a track" + when);
      check(!copy.length, "A track touches " + copy + when);
    }
    return found;
  };
  // The pixels of each identifier, because a style of the page can stop at the edge of an SVG "use" in one browser and not in another.
  const ink = async (target, place, when) => {
    const area = target.locator(place + " svg.ids");
    await target.locator(place + " img").evaluate(async image => { image.loading = "eager"; await image.decode(); });
    // The one in the middle goes to the middle of the window.
    await area.evaluate(svg => {
      const text = (svg.querySelector("use") ? document.querySelector("#ids") : svg).querySelectorAll(".id")[2];
      const { x, y } = text.getBBox();
      scrollBy({ top: new DOMPoint(x, y).matrixTransform(svg.getScreenCTM().multiply(text.transform.baseVal.consolidate().matrix)).y - innerHeight / 2, behavior: "instant" });
    });
    await target.waitForTimeout(100);
    const boxes = await area.evaluate(svg => [...(svg.querySelector("use") ? document.querySelectorAll("#ids .id") : svg.querySelectorAll(".id"))].map(text => {
      const { x, y, width, height } = text.getBBox();
      const matrix = svg.getScreenCTM().multiply(text.transform.baseVal.consolidate().matrix);
      const points = [];
      for (let i = 0; i <= 90; i++) for (let j = 0; j <= 24; j++) {
        const at = new DOMPoint(x + width * i / 90, y + height * (0.25 + j / 48)).matrixTransform(matrix);
        points.push([at.x, at.y]);
      }
      return points;
    }));
    // A page without JavaScript cannot read a picture, so this one does it.
    const source = (await target.screenshot({ animations: "disabled" })).toString("base64");
    const seen = await page.evaluate(async ([source, boxes]) => {
      const image = new Image();
      image.src = "data:image/png;base64," + source;
      await image.decode();
      const canvas = document.createElement("canvas");
      [canvas.width, canvas.height] = [image.width, image.height];
      const context = canvas.getContext("2d");
      context.drawImage(image, 0, 0);
      const { data } = context.getImageData(0, 0, image.width, image.height);
      return boxes.map(points => points.filter(([x, y]) => {
        const at = (Math.round(y) * image.width + Math.round(x)) * 4;
        return Math.min(data[at], data[at + 1], data[at + 2]) > 235;
      }).length / points.length);
    }, [source, boxes]);
    check(seen.length === 5 && seen.every(part => part > 0.06), "The identifiers of " + place + " are not white" + when + ": " + seen.map(part => part.toFixed(2)));
  };
  await page.goto(root);
  check(await page.locator("header .brand img").getAttribute("src") === "verdict-trail-mark-cut.svg", "The mark of the header has no cut");
  check(await page.locator("footer .brand img").getAttribute("src") === "verdict-trail-mark-cut-dark.svg", "The mark of the footer has no cut");
  for (const [width, height] of [[360, 844], [390, 844], ...[700, 701, 768, 1000, 1001, 1024, 1180, 1181, 1345, 1346, 1440, 1599, 1600, 1920, 3440].map(width => [width, 900]),
    [1346, 640], [1366, 768], [1440, 800], [1512, 820], [1536, 864], [1599, 700], [1440, 1200]]) {
    await page.setViewportSize({ width, height });
    const { opening, "last picture": last } = await still(" at " + width + " × " + height, ["opening", "last picture"]);
    check(last.left <= 0 && last.right >= width, "The last picture leaves an edge without tracks at " + width);
    if (width > 1345) check(Math.abs(last.width - opening.width) < 2 && last.cut <= opening.cut + 2, "The last picture has another scale at " + width + " × " + height + ": " + [last.width, opening.width, last.cut, opening.cut]);
    check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), "Horizontal overflow at " + width);
  }
  await page.emulateMedia({ reducedMotion: "reduce" });
  for (const width of [390, 1000, 1001, 1024, 1180, 1181, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    await page.goto(root);
    await still(" with reduced motion at " + width, ["still tracks"]);
    for (const place of [".art", ".journey", ".start"]) await ink(page, place, " with reduced motion at " + width);
  }
  const plain = await (await page.context().browser().newContext({ javaScriptEnabled: false, viewport: { width: 1440, height: 900 } })).newPage();
  await plain.goto(root);
  for (const width of [390, 1440]) {
    await plain.setViewportSize({ width, height: 900 });
    for (const place of [".art", ".journey", ".start"]) await ink(plain, place, " without JavaScript at " + width);
  }
  await plain.context().close();
  await page.emulateMedia({ reducedMotion: "no-preference" });
  // Wide and low, where the tracks do not move.
  await page.setViewportSize({ width: 1440, height: 450 });
  await page.goto(root);
  await ink(page, ".journey", " in a low window");

  // The tracks that move. What the canvas writes is noted, with its place, and the pixels say what is seen.
  const watch = () => {
    const { clearRect, drawImage, fillText } = CanvasRenderingContext2D.prototype;
    window.written = [];
    CanvasRenderingContext2D.prototype.clearRect = function (...box) {
      window.written = [];
      window.note = null;
      return clearRect.apply(this, box);
    };
    CanvasRenderingContext2D.prototype.drawImage = function (image, ...place) {
      if (this.canvas.isConnected) window.picture = place;
      return drawImage.call(this, image, ...place);
    };
    const { roundRect } = CanvasRenderingContext2D.prototype;
    CanvasRenderingContext2D.prototype.roundRect = function (x, y, width, height, ...rest) {
      const { e, f } = this.getTransform();
      window.note = { left: e + x, top: f + y, right: e + x + width, bottom: f + y + height, alpha: this.globalAlpha };
      return roundRect.call(this, x, y, width, height, ...rest);
    };
    CanvasRenderingContext2D.prototype.fillText = function (text, x, y) {
      const matrix = this.getTransform();
      const half = this.measureText(text).width / 2;
      const high = parseFloat(/([\d.]+)px/.exec(this.font)[1]) * 0.36;
      const corners = [[-half, -high], [half, -high], [-half, high], [half, high]].map(([x, y]) => matrix.transformPoint({ x, y })).map(({ x, y }) => [x, y]);
      window.written.push({ text, ink: this.fillStyle, alpha: this.globalAlpha, x: matrix.e, y: matrix.f, corners });
      return fillText.call(this, text, x, y);
    };
  };
  await page.addInitScript(watch);
  for (const [width, height] of [[1440, 900], [390, 844]]) {
    const at = " at " + width;
    await page.setViewportSize({ width, height });
    await page.goto(root);
    await page.waitForSelector(".journey.live");
    await page.evaluate(async () => {
      const source = await (await fetch("verdict-trail-tracks.js")).text();
      window.tracks = JSON.parse(source.match(/const TRACKS = (\[[^]*?\]),?\n  \];/)[1] + "]");
      window.stops = Number(source.match(/const STOP = ([\d.]+)/)[1]);
    });
    const seen = [];
    for (let i = 0; i <= 50; i++) {
      await page.evaluate(part => {
        const box = document.querySelector(".journey").getBoundingClientRect();
        scrollTo({ top: box.top + scrollY + part * (box.height - innerHeight), behavior: "instant" });
      }, i / 50);
      // The drawing follows the scroll. The first time it also waits for its pictures, its fonts and the label.
      if (!i) await page.waitForTimeout(1200);
      await page.evaluate(async () => {
        let before = "";
        for (let same = 0; same < 4;) {
          await new Promise(requestAnimationFrame);
          const now = JSON.stringify(window.written);
          same = now === before ? same + 1 : 0;
          before = now;
        }
      });
      if (i === 50) await page.waitForTimeout(400);
      seen.push(await page.evaluate(() => {
        const canvas = document.querySelector(".journey canvas");
        const { data } = canvas.getContext("2d").getImageData(0, 0, canvas.width, canvas.height);
        const [left, top, w, h] = window.picture;
        const color = (x, y) => {
          const n = (Math.floor(top + y * h) * canvas.width + Math.floor(left + x * w)) * 4;
          return left + x * w >= 0 && left + x * w < canvas.width && top + y * h >= 0 && top + y * h < canvas.height ? [data[n], data[n + 1], data[n + 2]] : null;
        };
        // The middle of a track between two of its places, point by point.
        const middle = (track, from, to) => {
          const points = [];
          window.tracks[track].slice(1).forEach((next, i) => {
            const before = window.tracks[track][i];
            for (let n = 0; n < 24; n++) {
              const [t, ax, ay, bx, by] = before.map((value, k) => value + (next[k] - value) * n / 24);
              const rgb = t > from && t < to && color((ax + bx) / 2, (ay + by) / 2);
              if (rgb) points.push(rgb);
            }
          });
          return points;
        };
        const share = (points, test) => points.filter(test).length / Math.max(1, points.length);
        const dashed = ([r, , b]) => r < 165 && b - r > 25 && b - r <= 70;
        const blue = ([r, , b]) => b - r > 70;
        const stop = document.querySelector(".journey .stop");
        return {
          written: window.written, width: canvas.width, height: canvas.height,
          claim: [0, 1, 2, 3, 4].map(track => share(middle(track, window.stops + 0.004, 0.9), dashed)),
          hit: share(middle(0, window.stops - 0.012, window.stops - 0.004), blue) > 0.5,
          stop: Number(getComputedStyle(stop).opacity), on: stop.classList.contains("on"),
          low: document.querySelector(".journey ol").getBoundingClientRect().bottom * canvas.height / canvas.clientHeight,
          white: [0, 1].map(track => share(middle(track, 0.455, 0.515), ([r, g, b]) => Math.min(r, g, b) > 225)),
        };
      }));
    }
    const names = (one, ink) => one.written.filter(({ text, ink: color, alpha }) => /^AC/.test(text) && color === ink && alpha > 0.99);
    const [dark, white] = ["#43526d", "#ffffff"];
    check(names(seen[0], dark).length < 5, "The identifiers do not appear one after another" + at);
    check(seen.slice(9).every(one => [dark, white].every(ink => names(one, ink).map(({ text }) => text).sort().join() === all)), "An identifier goes away" + at);
    check(seen.slice(9).every(one => names(one, dark).every((name, i) => {
      const over = names(one, white)[i];
      return over && Math.hypot(name.x - over.x, name.y - over.y) < 0.01;
    })),
      "The white identifiers are not where the dark ones are" + at);
    check(seen.slice(9).every(one => names(one, dark).every(({ x, y }) => x > 0 && x < one.width && y > 0 && y < one.height)), "An identifier leaves the window" + at);
    check(seen[50].white.every(part => part > 0.05), "The white identifiers are not seen on the blue tracks" + at + ": " + seen[50].white);
    const done = seen.map(one => one.written.find(({ text }) => text === "“Done.”"));
    check(done.every((note, i) => Boolean(note && note.alpha > 0.01) === (i > 10 && i < 26)) && done[18]?.alpha > 0.9, "The note of the agent is not there exactly for its claim" + at + ": " + done.map(note => note ? note.alpha.toFixed(1) : "-"));
    check(seen.every((one, i) => !done[i] || done[i].x > 0 && done[i].x < one.width && done[i].y < one.height && (width > 700 || done[i].y > one.low)), "The note of the agent is over the steps or out of the window" + at);
    // The dashed line of AC-01 beyond the place of the block: nothing, then whole until the hit, then less and less, and nothing before the label.
    const claim = seen.map(one => one.claim[0]);
    const hit = seen.findIndex(one => one.hit);
    const says = at + ": " + claim.map(part => part.toFixed(2)) + ", hit in " + hit;
    check(claim.slice(0, 11).every(part => part < 0.03), "There is a claim before the agent speaks" + says);
    check(hit > 20 && claim.slice(20, hit).every(part => part > 0.48), "The claim of AC-01 goes back before its blue gets to the block" + says);
    const back = claim.slice(hit);
    check(back.every((part, i) => !i || part <= back[i - 1] + 0.04) && back.filter(part => part > 0.04 && part < claim[hit - 1] - 0.04).length >= 2, "The claim of AC-01 does not go back little by little" + says);
    check(seen.every((one, i) => !one.on || claim[i] < 0.03) && seen[50].stop === 1, "Something is left of the claim of AC-01 with the label of the block" + says);
    const others = seen[hit + 4].claim;
    check(Math.max(...others.slice(1)) > others[0] + 0.15, "The other claims go back too" + at + ": " + others);
  }
  // Every window where they move, also at the limits: no identifier is cut, and neither the note nor the steps are over a track.
  // Four pages at once, because each window waits for the drawing.
  const windows = [[360, 640], [701, 640], [735, 640], [736, 640], [740, 640], [844, 640], [959, 640], [960, 640], [1024, 768], [1180, 820], [1280, 800], [1366, 768], [1440, 900],
    [1600, 640], [1920, 640], [1920, 1080], [2200, 640], [2560, 640], [2560, 1024], [3440, 860], [3440, 1440]];
  const look = async (target, width, height) => {
    await target.setViewportSize({ width, height });
    await target.goto(root);
    await target.waitForSelector(".journey.live");
    await target.waitForFunction(() => window.written.length);
    const wrong = await target.evaluate(async () => {
      const source = await (await fetch("verdict-trail-tracks.js")).text();
      const tracks = JSON.parse(source.match(/const TRACKS = (\[[^]*?\]),?\n  \];/)[1] + "]");
      const journey = document.querySelector(".journey");
      const canvas = journey.querySelector("canvas");
      const found = new Map();
      const add = (name, by, part) => { if (by > (found.get(name)?.[0] ?? 1)) found.set(name, [Math.round(by), part]); };
      // The height of one side of a track at a place of the window.
      const edge = (points, x) => {
        const i = Math.max(1, points.findIndex(([at]) => at >= x));
        const [a, b] = [points[i - 1], points[i]];
        return a[1] + (b[1] - a[1]) * (x - a[0]) / (b[0] - a[0]);
      };
      for (const part of [0.18, 0.22, 0.26, 0.3, 0.36, 0.39, 0.42, 0.46, 0.5, 0.6, 0.7, 0.8, 0.86, 1]) {
        const box = journey.getBoundingClientRect();
        scrollTo({ top: box.top + scrollY + part * (box.height - innerHeight), behavior: "instant" });
        // Until the drawing is still.
        let before = "";
        for (let same = 0; same < 4;) {
          await new Promise(requestAnimationFrame);
          const now = JSON.stringify(window.picture);
          same = now === before ? same + 1 : 0;
          before = now;
        }
        const scale = canvas.width / canvas.clientWidth;
        const [left, top, w, h] = window.picture;
        const side = (track, n) => tracks[track].map(point => [left + point[n] * w, top + point[n + 1] * h]);
        const [upper, lower] = [side(4, 3), side(0, 1)];
        if (left > 1 || left + w < canvas.width - 1 || top + h < canvas.height - 1) add("the picture leaves an edge without it", 9, part);
        for (const { text, corners } of window.written) if (/^AC/.test(text)) for (const [x, y] of corners)
          add(text + " is cut", Math.max(-x, x - canvas.width, -y, y - canvas.height) + 1, part);
        const steps = [];
        for (const el of journey.querySelectorAll("h2, li h3, li.on p")) {
          const range = document.createRange();
          range.selectNodeContents(el);
          for (const line of range.getClientRects()) if (line.height) steps.push([line.left, line.top, line.right, line.bottom].map(value => value * scale));
        }
        for (const [, , right, bottom] of steps) add("a step is over a track", (bottom - edge(upper, right)) / scale, part);
        const note = window.note;
        if (note && note.alpha > 0.02) {
          add("the note is cut", Math.max(-note.left, -note.top, note.right - canvas.width, note.bottom - canvas.height), part);
          add("the note is over a track", Math.min(edge(lower, note.left) - note.top, note.bottom - edge(upper, note.right)), part);
          for (const [x, y, right, bottom] of steps) add("the note is over a step", Math.min(right - note.left, note.right - x, bottom - note.top, note.bottom - y), part);
        }
      }
      return [...found].map(([name, [by, part]]) => name + " by " + by + " px at " + part);
    });
    check(!wrong.length, "At " + width + " × " + height + ": " + wrong.join(", "));
  };
  const apart = await page.context().browser().newContext();
  await Promise.all([0, 1, 2, 3].map(async () => {
    const target = await apart.newPage();
    await target.addInitScript(watch);
    while (windows.length) await look(target, ...windows.shift());
  }));
  await apart.close();
  if (errors.length) throw Error(errors.join("\n"));
  return "The identifiers, the claim and the last picture agree with the contract.";
}
