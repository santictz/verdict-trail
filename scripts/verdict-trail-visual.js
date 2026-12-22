// specs/dashboard/run-review.md, visual checks. Open the local viewer after demo.
// playwright-cli run-code "$(cat scripts/verdict-trail-visual.js)"
async (page) => {
  const errors = [];
  const check = (ok, label) => { if (!ok) errors.push(label); };
  const rows = page.locator("a.run");
  await rows.first().waitFor();
  const widths = [360, 1024, 1440];
  for (const width of widths) {
    await page.setViewportSize({ width, height: 900 });
    check(await rows.evaluateAll(links => links.every(link =>
      /\d+\/\d+ passed/.test(link.innerText))), "Criteria count at " + width);
    if (width > 740) {
      const headingX = await page.locator(".row.head").getByText("Tool verdict").evaluate(el => el.offsetLeft);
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
  await rows.filter({ hasText: "demo-fault:inclusive-end" }).first().press("Enter");
  await page.locator(".criterion").first().press("Enter");
  await page.locator(".compare").first().waitFor();
  const heading = page.locator("#selected-criterion:focus");
  await heading.waitFor();
  check(await heading.evaluate(el => el.matches(":focus") &&
    getComputedStyle(el).outlineStyle === "none" &&
    getComputedStyle(el).boxShadow !== "none"), "Heading focus cue");
  const selected = page.locator(".criterion[aria-current]");
  await selected.hover();
  check(await selected.evaluate(link => {
    const [own, other] = [link, document.querySelector(".criterion:not([aria-current])")].map(el => getComputedStyle(el).backgroundColor);
    return own !== other;
  }), "Selected criterion looks like the others on hover");
  check(await page.locator(".summary .badge").evaluate(badge =>
    getComputedStyle(badge).color === getComputedStyle(document.querySelector(".causes")).color),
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
  if (errors.length) throw Error(errors.join(", "));
}
