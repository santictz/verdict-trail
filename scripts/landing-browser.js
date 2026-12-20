// Visual regression checks for specs/landing/page.md on a local HTTP preview.
// playwright-cli open http://127.0.0.1:18743/
// playwright-cli run-code "$(cat scripts/landing-browser.js)"
async (page) => {
  const errors = [];
  const check = (ok, message) => {
    if (!ok) errors.push(message);
  };
  await page.goto(page.url().split(/[?#]/)[0] + "?run=0");
  for (const id of ["agents", "review"]) {
    await page.locator(id === "agents" ? ".primary" : ".output a").press("Enter");
    await page.waitForURL("**#" + id);
    const section = page.locator("#" + id);
    check(await section.evaluate(el => getComputedStyle(el).outlineStyle === "none"),
      id + " has a section-wide outline");
    await page.keyboard.press(page.context().browser().browserType().name() === "webkit" ? "Alt+Tab" : "Tab");
    check(await section.locator("a:focus, button:focus").count(),
      id + " lost keyboard focus");
  }
  await page.locator(".lower button").nth(1).press("Enter");
  await page.goBack();
  check(await page.locator("#story.fail").count(), "Back lost Defect");
  await page.goForward();
  check(await page.locator("#inspection.pass").count(), "Forward lost Fixed");
  for (const width of [360, 640, 641, 1024, 1440]) {
    await page.setViewportSize({ width, height: 844 });
    await page.evaluate(() => new Promise(resolve =>
      requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    for (const run of [0, 1, 2]) {
      await page.locator(".lower button").nth(run).press("Enter");
      const matches = await page.locator("#criterion").evaluate(label => {
        const marker = getComputedStyle(label.closest(".station").querySelector("i"));
        const tone = getComputedStyle(label).color;
        return marker.color === tone && marker.borderTopColor === tone;
      });
      check(matches, "Wrong node 03 color for run " + run + " at " + width);
    }
    const valid = await page.evaluate(() => {
      const center = el => {
        const r = el.getBoundingClientRect();
        return { x: r.left + r.width / 2, y: r.top + r.height / 2 };
      };
      const axis = innerWidth <= 640 ? "y" : "x";
      const nodes = [...document.querySelectorAll(".station i")].map(center);
      const gap = center(document.querySelector(".breakpoint"));
      const path = document.querySelector(".reached");
      const end = path.getPointAtLength(path.getTotalLength()).matrixTransform(path.getScreenCTM());
      return nodes[1][axis] < gap[axis] && gap[axis] < nodes[2][axis] &&
        Math.hypot(end.x - gap.x, end.y - gap.y) < 2;
    });
    check(valid, "Incorrect gap at " + width);
  }
  if (errors.length) throw Error(errors.join(", "));
}
