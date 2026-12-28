// specs/dashboard/run-review.md, visual checks. Open the local viewer after demo.
// playwright-cli run-code "$(cat scripts/verdict-trail-visual.js)"
async (page) => {
  const errors = [];
  const check = (ok, label) => { if (!ok) errors.push(label); };
  const rows = page.locator("a.run");
  await rows.first().waitFor();
  const widths = [360, 1024, 1440];
  // Contrast between the text of an element and what is painted behind it. Transparent text gives 1.
  const contrast = target => target.evaluate(el => {
    const parse = text => {
      const [r, g, b, a = 1] = text.match(/[\d.]+/g).map(Number);
      return [r, g, b, a];
    };
    const over = (top, under) => top.slice(0, 3).map((value, i) => value * top[3] + under[i] * (1 - top[3]));
    const layers = [];
    for (let node = el; node; node = node.parentElement) layers.unshift(parse(getComputedStyle(node).backgroundColor));
    const back = layers.reduce((under, top) => over(top, under), [255, 255, 255]);
    const light = color => color.map(value => value / 255)
      .map(value => value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4)
      .reduce((sum, value, i) => sum + value * [0.2126, 0.7152, 0.0722][i], 0);
    const [low, high] = [light(back), light(over(parse(getComputedStyle(el).color), back))].sort((a, b) => a - b);
    return (high + 0.05) / (low + 0.05);
  });
  // Chromium replaces the colors. WebKit only answers the media query, so there it checks our own rules.
  const withForcedColors = async work => {
    await page.emulateMedia({ forcedColors: "active" });
    await work();
    await page.emulateMedia({ forcedColors: "none" });
  };
  // Instrument Sans goes from 400 to 700. The browser fakes any heavier one.
  const checkType = async place => {
    const wrong = await page.evaluate(() => [...document.querySelectorAll("body *")].filter(el => {
      const { fontFamily, fontWeight } = getComputedStyle(el);
      return [...el.childNodes].some(node => node.nodeType === Node.TEXT_NODE && node.data.trim()) &&
        fontFamily.startsWith('"Instrument Sans"') && Number(fontWeight) > 700;
    }).map(el => el.textContent.trim()));
    check(wrong.length === 0, "Instrument Sans with a fake weight in " + place + ": " + wrong.join(" / "));
  };
  // The drawing of the criteria as it is painted, along the middle of each track, in both themes and with forced colors.
  const drawing = async (run, statuses) => {
    const drawn = await page.locator("svg.tracks g.track").evaluateAll(all => all.map(el => el.getAttribute("class").replace("track ", "")));
    check(drawn.join() === statuses, "The tracks of " + run + " are " + drawn);
    for (const media of [{}, { forcedColors: "active", colorScheme: "light" }, { forcedColors: "active", colorScheme: "dark" }]) {
      if (media.forcedColors && page.context().browser()?.browserType().name() === "webkit") continue;
      await page.emulateMedia({ forcedColors: "none", colorScheme: "light", ...media });
      for (const theme of ["first theme", "second theme"]) {
        await page.locator("svg.tracks").evaluate(el => el.scrollIntoView({ block: "center", behavior: "instant" }));
        const picture = (await page.screenshot({ animations: "disabled" })).toString("base64");
        const wrong = await page.evaluate(async picture => {
          const image = new Image();
          image.src = "data:image/png;base64," + picture;
          await image.decode();
          const canvas = document.createElement("canvas");
          canvas.width = image.width;
          canvas.height = image.height;
          const context = canvas.getContext("2d");
          context.drawImage(image, 0, 0);
          const scale = image.width / innerWidth;
          const light = color => color.map(value => value / 255)
            .map(value => value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4)
            .reduce((sum, value, i) => sum + value * [0.2126, 0.7152, 0.0722][i], 0);
          const ratio = (a, b) => {
            const [low, high] = [light(a), light(b)].sort((a, b) => a - b);
            return (high + 0.05) / (low + 0.05);
          };
          const drawing = document.querySelector("svg.tracks");
          const at = (path, x, y = 0) => {
            const point = path.getPointAtLength(path.getTotalLength() * x);
            const place = new DOMPoint(point.x, point.y + y).matrixTransform(path.getScreenCTM());
            return [...context.getImageData(place.x * scale, place.y * scale, 1, 1).data].slice(0, 3);
          };
          const box = drawing.getBoundingClientRect();
          // The tracks climb, so the first corner is empty.
          const page = [...context.getImageData((box.x + 3) * scale, (box.y + 3) * scale, 1, 1).data].slice(0, 3);
          const wrong = [];
          for (const [i, track] of [...drawing.querySelectorAll("g.track")].entries()) {
            const path = track.querySelector("path");
            const seen = x => ratio(at(path, x), page);
            const same = (a, b) => at(path, a).every((value, i) => Math.abs(value - at(path, b)[i]) < 12);
            const good = track.matches(".Passed") ? [0.1, 0.5, 0.95].every(x => seen(x) >= 3) && same(0.1, 0.95)
              : track.matches(".Failed") ? seen(0.1) >= 3 && seen(0.59) >= 3 && !same(0.1, 0.59) && !same(0.1, 0.8) && !same(0.59, 0.8)
              : [0.1, 0.5, 0.95].every(x => seen(x) < 1.1) &&
                Math.max(...Array.from({ length: 40 }, (_, x) => ratio(at(path, 0.1 + x / 200, -4.3), page))) >= 3;
            if (!good) wrong.push(track.getAttribute("class") + " " + (i + 1));
          }
          return wrong;
        }, picture);
        check(wrong.length === 0, "Wrong tracks in " + run + ", " + theme + ", " + JSON.stringify(media) + ": " + wrong);
        await page.locator(".theme").click();
      }
    }
    await page.emulateMedia({ forcedColors: "none", colorScheme: "light" });
  };
  await checkType("the list");
  for (const width of widths) {
    await page.setViewportSize({ width, height: 900 });
    check(await rows.evaluateAll(links => links.every(link =>
      /\d+\/\d+ passed/.test(link.innerText))), "Criteria count at " + width);
    if (width > 740) {
      const headingX = await page.locator(".row.head").getByText("Verdict").evaluate(el => el.offsetLeft);
      check(await rows.evaluateAll((links, x) =>
        links.every(link => Math.abs(link.querySelector(".badge").offsetLeft - x) <= 1),
        headingX), "Decision column at " + width);
    }
    if (width === 360) {
      check(await rows.first().evaluate(link =>
        link.querySelector("strong").getBoundingClientRect().bottom <
        link.querySelector(".badge").getBoundingClientRect().top), "Mobile run layout");
    }
  }
  // Each browser draws its own arrow and Safari its own height, so the list of reasons has to look like the search beside it.
  for (const width of widths) {
    await page.setViewportSize({ width, height: 900 });
    const wrong = await page.locator("select").evaluate(list => {
      const search = document.querySelector("input[type=search]");
      const [own, other] = [getComputedStyle(list), getComputedStyle(search)];
      const [box, field] = [list.getBoundingClientRect(), search.getBoundingClientRect()];
      const arrow = list.parentElement.querySelector(":scope > svg")?.getBoundingClientRect();
      const wrong = [];
      if (own.appearance !== "none") wrong.push("drawn by the browser");
      if (Math.abs(box.height - field.height) > 1) wrong.push(`${box.height} px tall beside ${field.height}`);
      if (own.paddingLeft !== other.paddingLeft || own.borderRadius !== other.borderRadius) wrong.push("another inner space or corners");
      if (!arrow) return [...wrong, "without an arrow of ours"];
      if (Math.abs(box.right - arrow.right - parseFloat(own.paddingLeft)) > 2) wrong.push(`arrow at ${box.right - arrow.right} px`);
      if (Math.abs((arrow.top + arrow.bottom - box.top - box.bottom) / 2) > 1) wrong.push("arrow out of the middle");
      if (box.right - parseFloat(own.paddingRight) > arrow.left) wrong.push("text under the arrow");
      return wrong;
    });
    check(wrong.length === 0, "List of reasons at " + width + ": " + wrong.join(", "));
  }
  await page.setViewportSize({ width: 360, height: 900 });
  await withForcedColors(async () => {
    const filters = page.locator(".filter");
    await filters.nth(2).press("Enter");
    await page.locator(".filter[aria-pressed=true]", { hasText: "Ready" }).waitFor();
    await page.locator("input[type=search]").focus();
    const [all, blocked, ready] = await filters.evaluateAll(items =>
      items.map(item => getComputedStyle(item).backgroundColor));
    check(all === blocked && ready !== all, "Active filter with forced colors");
    check(await contrast(filters.nth(2)) >= 4.5, "Text of the active filter with forced colors");
    await filters.nth(0).press("Enter");
    await page.locator(".filter[aria-pressed=true]", { hasText: "All" }).waitFor();
  });
  await page.setViewportSize({ width: 1440, height: 900 });
  await rows.filter({ hasText: "demo-fault:inclusive-end" }).first().press("Enter");
  await page.locator(".criterion").first().press("Enter");
  await page.locator(".compare").first().waitFor();
  const heading = page.locator("#selected-criterion:focus");
  await heading.waitFor();
  await checkType("a run");
  check(await heading.evaluate(el => el.matches(":focus") &&
    getComputedStyle(el).outlineStyle === "none" &&
    getComputedStyle(el).boxShadow !== "none"), "Heading focus cue");
  const selected = page.locator(".criterion[aria-current]");
  const other = page.locator(".criterion:not([aria-current])").first();
  const look = target => target.evaluate(el => {
    const { backgroundColor, boxShadow } = getComputedStyle(el);
    return { backgroundColor, boxShadow };
  });
  for (const theme of ["first theme", "second theme"]) {
    // Any row under the pointer is tinted, so the mark is checked away from it.
    await page.mouse.move(0, 0);
    const [own, plain] = [await look(selected), await look(other)];
    check(own.backgroundColor !== plain.backgroundColor && own.boxShadow !== "none" && plain.boxShadow === "none",
      "Selected criterion without hover, " + theme);
    await selected.hover();
    check((await look(selected)).boxShadow === own.boxShadow, "Selected criterion on hover, " + theme);
    check(await contrast(selected.locator(".badge span")) >= 4.5, "Status of the selected criterion on hover, " + theme);
    await page.locator(".theme").click();
  }
  // Each status has its own color, in both themes. The explanation of a run that failed has the one of Failed.
  for (const theme of ["first theme", "second theme"]) {
    const colors = await page.locator(".summary").evaluate(summary => {
      const canvas = document.createElement("canvas").getContext("2d", { willReadFrequently: true });
      const family = color => {
        canvas.fillStyle = color;
        canvas.fillRect(0, 0, 1, 1);
        const [r, g, b] = canvas.getImageData(0, 0, 1, 1).data;
        const [high, low] = [Math.max(r, g, b), Math.min(r, g, b)];
        if (high - low < 30) return "neutral";
        if (high === b) return "blue";
        if (high === g) return "green";
        return (g - b) / (high - low) > 0.4 ? "amber" : "red";
      };
      const paint = (classes, part = "color") => {
        const probe = summary.appendChild(document.createElement("span"));
        probe.className = classes;
        const color = getComputedStyle(probe)[part];
        probe.remove();
        return family(color);
      };
      const own = summary.querySelector(".badge");
      return [own.matches(".blocked") && family(getComputedStyle(own).backgroundColor), family(getComputedStyle(document.querySelector(".causes")).color),
        paint("badge ok quiet"), paint("badge bad", "backgroundColor"), paint("badge warn"), paint("badge warn blocked", "backgroundColor")].join();
    });
    check(colors === "neutral,red,blue,red,amber,neutral", "The colors of the statuses are " + colors + ", " + theme);
    for (const badge of [".summary .badge span", ".criterion .badge.bad span", ".causes"])
      check(await contrast(page.locator(badge).first()) >= 4.5, "Contrast of " + badge + ", " + theme);
    await page.locator(".theme").click();
  }
  await drawing("a run that failed", "Failed,Passed,Passed,Passed,Passed");
  for (const width of widths) {
    await page.setViewportSize({ width, height: 900 });
    const result = await page.locator(".compare").first().evaluate(panel => {
      const [left, right] = panel.children;
      const stacked = () => right.getBoundingClientRect().top >= left.getBoundingClientRect().bottom;
      const shortPair = !stacked();
      // Stress the rendered layout only. Never modify saved evidence.
      const value = right.querySelector("code");
      const saved = value.textContent;
      try {
        value.textContent = "x".repeat(120);
        return shortPair && stacked() && panel.scrollWidth <= panel.clientWidth;
      } finally {
        value.textContent = saved;
      }
    });
    check(result, "Comparison layout at " + width);
  }
  await page.setViewportSize({ width: 360, height: 700 });
  const jump = page.locator('.jump[data-place=criterion][data-jump=criteria]');
  await jump.press("Enter");
  await page.waitForURL(/#criteria$/);
  await page.locator("#criteria:focus").waitFor();
  await withForcedColors(async () => {
    const bar = target => target.evaluate(el => {
      const { borderLeftStyle, borderLeftWidth } = getComputedStyle(el);
      return borderLeftStyle === "none" ? 0 : parseFloat(borderLeftWidth);
    });
    check(await bar(selected) >= 3 && await bar(other) === 0, "Selected criterion with forced colors");
  });
  // Safari reaches links with Option + Tab.
  const webkit = page.context().browser()?.browserType().name() === "webkit";
  await page.keyboard.press(webkit ? "Alt+Tab" : "Tab");
  check(await page.locator(".criterion").first().evaluate(el => el.matches(":focus")), "Tab after jump");
  await page.goBack();
  await page.waitForURL(url => !url.hash);
  await page.locator(".jump:focus").waitFor({timeout: 2000});
  check(await page.locator(".jump:focus").evaluate(el => {
    const rect = el.getBoundingClientRect();
    return rect.top >= 0 && rect.bottom <= innerHeight;
  }), "Visible focus after Back");
  await page.goBack();
  await page.locator(".summary h1:focus").waitFor({timeout: 2000});
  await page.locator(".jumps a", { hasText: "Compare" }).press("Enter");
  await page.locator(".choice").first().waitFor();
  await checkType("the comparison choice");
  await page.locator(".choice").first().press("Enter");
  await page.locator(".summaries").waitFor();
  await checkType("a comparison");
  await page.goto(new URL("/", page.url()).href);
  await rows.filter({ hasText: "links-missing-ac01" }).first().press("Enter");
  await page.locator("svg.tracks").waitFor();
  await drawing("a run with an unlinked criterion", "Unverified,Passed,Passed,Passed,Passed");
  if (errors.length) throw Error(errors.join(", "));
}
