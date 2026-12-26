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
  check(await page.locator(".summary .badge").evaluate(badge =>
    ["ok", "warn", "bad"].every(tone => badge.classList.contains(tone) === document.querySelector(".causes").classList.contains(tone))),
    "Current decision and explanation disagree");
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
  if (errors.length) throw Error(errors.join(", "));
}
