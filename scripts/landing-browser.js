// Visual regression checks for specs/landing/page.md on a local HTTP preview.
// playwright-cli open http://127.0.0.1:18743/
// playwright-cli run-code "$(cat scripts/landing-browser.js)"
async (page) => {
  const errors = [];
  const check = (ok, message) => {
    if (!ok) errors.push(message);
  };
  const root = page.url().split(/[?#]/)[0];
  const webkit = page.context().browser().browserType().name() === "webkit";
  const colors = { passed: "rgb(12, 104, 71)", failed: "rgb(163, 34, 58)", caution: "rgb(128, 80, 10)" };
  const expected = [
    { tone: "fail", suite: "failed", criterion: "failed", verdict: "failed", human: "caution" },
    { tone: "pass", suite: "passed", criterion: "passed", verdict: "passed", human: "caution" },
    { tone: "missing", suite: "passed", criterion: "caution", verdict: "caution", human: "caution" },
  ];
  const run = (index) => page.locator("#runs button").nth(index);
  const checkRun = async (index, when) => {
    const { tone, ...facts } = expected[index];
    check(await run(index).getAttribute("aria-pressed") === "true", when + ": wrong selector");
    check(await page.locator(".scene." + tone).count(), when + ": wrong illustration");
    for (const [fact, role] of Object.entries(facts)) {
      const color = await page.locator("#" + fact).evaluate(el => getComputedStyle(el).color);
      check(color === colors[role], when + ": " + fact + " is " + color);
    }
  };

  await page.goto(root + "?run=0");
  for (const id of ["agents", "review", "start"]) {
    await page.locator(`nav a[href="#${id}"]`).press("Enter");
    await page.waitForURL("**#" + id);
    const section = page.locator("#" + id);
    check(await section.evaluate(el => getComputedStyle(el).outlineStyle === "none"),
      id + " has a section-wide outline");
    // The dashboard section has no controls of its own.
    if (id === "review") continue;
    await page.keyboard.press(webkit ? "Alt+Tab" : "Tab");
    check(await section.locator("a:focus, button:focus").count(), id + " lost keyboard focus");
  }

  await page.goto(root + "?run=0");
  await page.locator('nav a[href="#agents"]').press("Enter");
  await page.waitForURL("**#agents");
  await run(1).press("Enter");
  await page.goBack();
  await checkRun(0, "Back");
  await page.goForward();
  await checkRun(1, "Forward");
  await page.goto(root + "?run=9");
  await checkRun(2, "An invalid run");

  for (const width of [360, 640, 641, 1024, 1440]) {
    await page.setViewportSize({ width, height: 844 });
    const tops = new Set();
    for (const index of [0, 1, 2]) {
      await run(index).press("Enter");
      await checkRun(index, "Run " + index + " at " + width);
      tops.add(await page.locator("#agents").evaluate(el => el.offsetTop));
    }
    check(tops.size === 1, "Changing the run moves the page at " + width + ": " + [...tops]);
    const below = new Set();
    for (const index of [0, 1]) {
      await page.locator("#fixes button").nth(index).press("Enter");
      below.add(await page.locator("#review").evaluate(el => el.offsetTop));
    }
    check(below.size === 1, "Changing the patch moves the page at " + width + ": " + [...below]);
    check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth),
      "Horizontal overflow at " + width);
  }
  if (errors.length) throw Error(errors.join(", "));
}
