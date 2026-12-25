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
    { tone: "fail", suite: ["× Failed", "failed"], criterion: ["× Failed", "failed"],
      verdict: ["× Review blocked", "failed"], human: ["Approval unavailable", "caution"], reason: "treats 11:00 as an overlap" },
    { tone: "pass", suite: ["✓ Passed", "passed"], criterion: ["✓ Passed", "passed"],
      verdict: ["✓ Ready for review", "passed"], human: ["Waiting for you", "caution"], reason: "ready for human review" },
    { tone: "missing", suite: ["✓ Passed", "passed"], criterion: ["! Unverified", "caution"],
      verdict: ["! Review blocked", "caution"], human: ["Approval unavailable", "caution"], reason: "Without a link to the test" },
  ];
  const run = (index) => page.locator("#runs button").nth(index);
  const checkRun = async (index, when) => {
    const { tone, reason, ...facts } = expected[index];
    check(await run(index).getAttribute("aria-pressed") === "true", when + ": wrong selector");
    check(await page.locator(".scene." + tone).count(), when + ": wrong illustration");
    // innerText leaves out the hidden alternatives.
    check((await page.locator("#reason").innerText()).includes(reason), when + ": wrong reason");
    for (const [fact, [text, role]] of Object.entries(facts)) {
      check(await page.locator("#" + fact).innerText() === text, when + ": wrong text in " + fact);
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

  for (const width of [360, 520, 640, 641, 1024, 1440]) {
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
      const fix = page.locator("#fixes button").nth(index);
      await fix.press("Enter");
      check(await fix.getAttribute("aria-pressed") === "true", "Wrong patch button at " + width);
      check(await page.locator("#file-name").innerText() === ["BookingTests.cs", "BookingPolicy.cs"][index] &&
        await page.locator("#check-result").innerText() === ["Pause for human review", "Send for independent review"][index],
        "Wrong patch " + index + " at " + width);
      below.add(await page.locator("#review").evaluate(el => el.offsetTop));
    }
    check(below.size === 1, "Changing the patch moves the page at " + width + ": " + [...below]);
    check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth),
      "Horizontal overflow at " + width);
    // A clipped capture does not overflow the page, so look at the image itself.
    check(await page.locator(".shot img").evaluate(async img => {
      img.loading = "eager";
      await img.decode();
      const [picture, frame] = [img, img.closest(".shot")].map(el => el.getBoundingClientRect());
      const narrow = innerWidth <= 600;
      return Math.abs(picture.width - frame.width) <= 1 && (!narrow || picture.height <= frame.height + 1) &&
        img.currentSrc.includes("narrow") === narrow;
    }), "The capture is cut, does not fill its frame or is the wrong one at " + width);
  }

  // Text over the painting. Compares the ink with the pixels behind it, in the three states.
  const behind = async () => {
    const boxes = await page.evaluate(() => {
      const found = [];
      // Every text with its own color, so that a new one is measured without adding it to a list.
      for (const area of document.querySelectorAll(".words, .top")) {
        const texts = document.createTreeWalker(area, NodeFilter.SHOW_TEXT, node =>
          node.data.trim() ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP);
        while (texts.nextNode()) {
          const range = document.createRange();
          range.selectNodeContents(texts.currentNode);
          const ink = getComputedStyle(texts.currentNode.parentElement).color.match(/[\d.]+/g).slice(0, 3).map(Number);
          for (const box of range.getClientRects())
            found.push(['"' + texts.currentNode.data.trim().slice(0, 30) + '"', ink, box.x, box.y, box.width, box.height]);
        }
      }
      const style = document.createElement("style");
      style.id = "no-text";
      style.textContent = ".words *, .top * { color: transparent !important; text-decoration-color: transparent !important }";
      document.head.append(style);
      return found;
    });
    const picture = (await page.screenshot({ animations: "disabled" })).toString("base64");
    return page.evaluate(async ([source, boxes]) => {
      document.querySelector("#no-text").remove();
      const image = new Image();
      image.src = "data:image/png;base64," + source;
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
      return boxes.map(([place, color, x, y, width, height]) => {
        const ink = light(color);
        const { data } = context.getImageData(x * scale, y * scale, Math.max(1, width * scale), Math.max(1, height * scale));
        const ratios = [];
        for (let i = 0; i < data.length; i += 4) ratios.push((light([data[i], data[i + 1], data[i + 2]]) + 0.05) / (ink + 0.05));
        // The darkest 2% are single strokes of the brush.
        return [place, ratios.sort((a, b) => a - b)[Math.floor(ratios.length * 0.02)]];
      });
    }, [picture, boxes]);
  };
  for (const width of [360, 901, 1024, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    for (const index of [0, 1, 2]) {
      await page.goto(root + "?run=" + index);
      await page.evaluate(() => Promise.all([...document.querySelectorAll("#scene img")].map(img => img.decode())));
      for (const [place, ratio] of await behind())
        check(ratio >= 4.5, place + " has contrast " + ratio.toFixed(2) + " in run " + index + " at " + width);
    }
    check(await page.evaluate(() => document.querySelector("h1").getBoundingClientRect().top -
      document.querySelector(".brand").getBoundingClientRect().bottom >= 8), "The title touches the header at " + width);
  }

  // Selection and focus are different marks, and both survive forced colors. WebKit does not replace colors.
  const look = target => target.evaluate(el => {
    const style = getComputedStyle(el);
    return [style.backgroundColor, style.color, style.outlineStyle, style.outlineColor, style.outlineOffset, style.borderTopWidth].join();
  });
  if (!webkit) {
    await page.emulateMedia({ forcedColors: "active" });
    for (const group of ["#runs", "#fixes"]) {
      const pressed = page.locator(group + " [aria-pressed=true]");
      const other = page.locator(group + " [aria-pressed=false]").first();
      await page.evaluate(() => document.activeElement.blur());
      const [on, off] = [await look(pressed), await look(other)];
      check(on !== off, "Forced colors hide the selection of " + group);
      for (const [button, before] of [[pressed, on], [other, off]]) {
        await page.keyboard.press("Tab");
        await button.focus();
        check(await look(button) !== before, "Forced colors hide the focus in " + group);
        check(await button.evaluate(el => parseFloat(getComputedStyle(el).borderTopWidth) > 0), "No border in " + group);
        await button.blur();
      }
    }
    const copy = page.locator("#copy");
    const before = await look(copy);
    await page.keyboard.press("Tab");
    await copy.focus();
    check(await look(copy) !== before, "Forced colors hide the focus of Copy command");
    check(await copy.evaluate(el => parseFloat(getComputedStyle(el).borderTopWidth) > 0), "No border in Copy command");
    await page.emulateMedia({ forcedColors: "none" });
  }
  await page.emulateMedia({ reducedMotion: "reduce" });
  check(await page.locator("#scene img").first().evaluate(el => parseFloat(getComputedStyle(el).transitionDuration) === 0),
    "The illustration moves with reduced motion");
  await page.emulateMedia({ reducedMotion: "no-preference" });

  const plain = await (await page.context().browser().newContext({ javaScriptEnabled: false })).newPage();
  await plain.goto(root);
  check(await plain.locator("#criterion").innerText() === "! Unverified" && await plain.locator(".scene.missing").count(),
    "Without JavaScript the page does not show Link removed");
  check(!await plain.locator("#runs, #fixes, #copy").evaluateAll(all => all.some(el => el.checkVisibility())),
    "Without JavaScript a dead control is visible");
  await plain.context().close();
  if (errors.length) throw Error(errors.join(", "));
}
