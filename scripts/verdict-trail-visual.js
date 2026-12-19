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
      const headingX = await page.locator(".runHead").getByText("Decision").evaluate(el => el.offsetLeft);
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
  const heading = page.locator(".detail h2:focus");
  await heading.waitFor();
  check(await heading.evaluate(el => el.matches(":focus") &&
    getComputedStyle(el).outlineStyle === "none" &&
    getComputedStyle(el).boxShadow !== "none"), "Heading focus cue");
  const selected = page.locator(".criterion[aria-current]");
  await selected.hover();
  check(await selected.evaluate(link =>
    getComputedStyle(link).borderLeftColor === getComputedStyle(link.querySelector(".badge")).color),
    "Selected criterion changed color on hover");
  check(await page.locator(".summary .badge").evaluate(badge =>
    getComputedStyle(badge).color === getComputedStyle(document.querySelector(".reason")).color),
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
  if (errors.length) throw Error(errors.join(", "));
}
