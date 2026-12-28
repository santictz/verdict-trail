// Checks that the letters of the identifiers are in the middle of their tracks in the pictures that do not move, as specs/landing/page.md asks.
// It compares pixels, the white of each letter and the two edges that are seen of its track, on a local HTTP preview. It takes less than a minute.
// playwright-cli open http://127.0.0.1:18743/
// playwright-cli run-code "$(cat scripts/landing-centering.js)"
async (page) => {
  const root = page.url().split(/[?#]/)[0];
  const errors = [];
  const report = [];
  const browser = page.context().browser();
  // How far a letter may be from the middle, as a part of the width of its track, or in pixels of the capture where that is less than two.
  const LIMIT = 0.02;
  const PIXELS = 2;
  const measure = async (target, place, baseline) => {
    await target.locator(place + " img").evaluate(async image => { image.loading = "eager"; await image.decode(); });
    const texts = await target.evaluate(async ([place, baseline]) => {
      await document.fonts.load('600 20px "Geist Mono"');
      for (const text of document.querySelectorAll("svg.ids text")) {
        // The property wins over the style of the page, so "auto" is a browser that does not know another value.
        if (baseline) text.style.dominantBaseline = baseline;
        // Only the letters, in black, without their shadow.
        text.style.fill = "#000";
        text.style.visibility = text.matches(".id") ? "visible" : "hidden";
      }
      const svg = document.querySelector(place + " svg.ids");
      const names = [...(svg.querySelector("use") ? document.querySelector("#ids") : svg).querySelectorAll(".id")];
      const frames = () => names.map(text => {
        const { a, b, e, f } = svg.getScreenCTM().multiply(text.transform.baseVal.consolidate().matrix);
        return { text: text.textContent, x: e, y: f, turn: Math.atan2(b, a), size: parseFloat(getComputedStyle(text).fontSize) * Math.hypot(a, b) };
      });
      scrollBy({ top: frames()[2].y - innerHeight / 2, behavior: "instant" });
      return frames();
    }, [place, baseline]);
    // A large picture can be painted late. The first capture makes the browser paint it, and only the second one counts.
    const capture = async () => {
      await target.screenshot({ animations: "disabled" });
      await target.evaluate(() => new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done))));
      return (await target.screenshot({ animations: "disabled", scale: "device" })).toString("base64");
    };
    const inked = await capture();
    await target.evaluate(() => { for (const svg of document.querySelectorAll("svg.ids")) svg.style.display = "none"; });
    const bare = await capture();
    return page.evaluate(async ([bare, inked, texts, wide]) => {
      const load = async source => {
        const image = new Image();
        image.src = "data:image/png;base64," + source;
        await image.decode();
        return image;
      };
      const [without, withInk] = [await load(bare), await load(inked)];
      const scale = without.width / wide;
      const middle = values => values.sort((a, b) => a - b)[values.length >> 1];
      return texts.map(({ text, x, y, turn, size }) => {
        // The capture, turned so that the word is level and the start of its baseline is in the middle.
        const [half, high] = [Math.round(size * 1.8 * scale), Math.round(size * 2.4 * scale)];
        const turned = image => {
          const canvas = document.createElement("canvas");
          [canvas.width, canvas.height] = [2 * half, 2 * high];
          const context = canvas.getContext("2d", { willReadFrequently: true });
          context.translate(half, high);
          context.rotate(-turn);
          context.translate(-x * scale, -y * scale);
          context.drawImage(image, 0, 0);
          return context.getImageData(0, 0, 2 * half, 2 * high).data;
        };
        const [track, letters] = [turned(without), turned(withInk)];
        const at = (column, row) => (row * 2 * half + column) * 4;
        // The page and the gap between two tracks are almost grey. The light along an edge is narrower than a gap.
        const grey = (column, row) => track[at(column, row) + 2] - track[at(column, row)] < 17;
        const gap = Math.round(size * 0.14 * scale);
        // From the middle of the letters, wherever they are.
        const start = Math.round(high - size * 0.3 * scale);
        const edge = (column, way) => {
          for (let row = start, seen = 0; row >= 0 && row < 2 * high; row += way) {
            seen = grey(column, row) ? seen + 1 : 0;
            if (seen === gap) return way < 0 ? row + gap : row - gap + 1;
          }
          return NaN;
        };
        // Not the hyphen, which has no height to compare.
        return { text, letters: [0, 1, 3, 4].map(letter => {
          const from = Math.round(half + (letter - 2.5) * size * 0.6 * scale);
          const columns = Array.from({ length: Math.round(size * 0.6 * scale) }, (_, i) => from + i);
          const [above, below] = [-1, 1].map(way => middle(columns.map(column => edge(column, way)).filter(row => !Number.isNaN(row))));
          let [top, bottom] = [Infinity, -Infinity];
          for (const column of columns) for (let row = above; row < below; row++) if (track[at(column, row) + 2] - letters[at(column, row) + 2] > 110) {
            top = Math.min(top, row);
            bottom = Math.max(bottom, row + 1);
          }
          return { off: (top + bottom - above - below) / 2, track: below - above, ink: (bottom - top) / (size * scale) };
        }) };
      });
    }, [bare, inked, texts, target.viewportSize().width]);
  };
  const phone = browser.browserType().name() === "firefox" ? {} : { isMobile: true, hasTouch: true };
  const sizes = [
    ["a phone of 402 px", { viewport: { width: 402, height: 778 }, deviceScaleFactor: 3, ...phone }],
    ["1024 px", { viewport: { width: 1024, height: 900 }, deviceScaleFactor: 2 }],
    ["1600 px", { viewport: { width: 1600, height: 900 }, deviceScaleFactor: 2 }],
  ];
  // Each size and place has its own page, and they do not wait for each other.
  await Promise.all(sizes.flatMap(size => [null, "auto"].map(baseline => [...size, baseline])).map(async ([name, options, baseline]) => {
    // With reduced motion the section of the tracks is also a picture.
    const context = await browser.newContext({ ...options, reducedMotion: "reduce" });
    for (const place of [".art", ".journey", ".start"]) {
      const target = await context.newPage();
      await target.goto(root);
      const when = place + " on " + name + (baseline ? " without dominant-baseline" : "");
      const found = await measure(target, place, baseline);
      await target.close();
      if (found.length !== 5) errors.push(when + " has " + found.length + " identifiers");
      let most = 0;
      for (const { text, letters } of found) {
        const parts = letters.map(({ off, track }) => off / track);
        most = Math.max(most, ...parts.map(Math.abs));
        // Whole letters: one that is over the edge would be measured only in part.
        const right = letters.every(({ off, track, ink }) => Math.abs(off) <= Math.max(PIXELS, track * LIMIT) && ink > 0.6 && ink < 0.85);
        if (!right) errors.push(text + " of " + when + " is not in the middle of its track: " + parts.map(part => (part * 100).toFixed(1) + "%"));
      }
      report.push(when + ": " + (most * 100).toFixed(1) + "% at most");
    }
    await context.close();
  }));
  if (errors.length) throw Error(errors.join("\n"));
  return "The letters are in the middle of their tracks.\n" + report.join("\n");
}
