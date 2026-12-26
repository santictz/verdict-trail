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
      verdict: ["× Review blocked", "failed"], human: ["Approval unavailable", "caution"], reason: "A valid booking was turned away. The other four requirements passed" },
    { tone: "pass", suite: ["✓ Passed", "passed"], criterion: ["✓ Passed", "passed"],
      verdict: ["✓ Ready for review", "passed"], human: ["Waiting for you", "caution"], reason: "all five requirements are proven" },
    { tone: "missing", suite: ["✓ Passed", "passed"], criterion: ["! Unverified", "caution"],
      verdict: ["! Review blocked", "caution"], human: ["Approval unavailable", "caution"], reason: "none is linked to this requirement. The other four are proven" },
  ];
  const run = (index) => page.locator("#runs button").nth(index);
  const checkRun = async (index, when) => {
    const { tone, reason, ...facts } = expected[index];
    check(await run(index).getAttribute("aria-pressed") === "true", when + ": wrong selector");
    check(await page.locator("#scene." + tone).count(), when + ": wrong illustration");
    check(await page.locator(".result > span").evaluateAll(all => all.filter(el => el.checkVisibility({ visibilityProperty: true })).map(el => el.className).join()) ===
      "when-" + tone, when + ": the drawing of the bookings says something else");
    // innerText leaves out the hidden alternatives.
    check((await page.locator("#reason").innerText()).includes(reason), when + ": wrong reason");
    for (const [fact, [text, role]] of Object.entries(facts)) {
      check(await page.locator("#" + fact).innerText() === text, when + ": wrong text in " + fact);
      const color = await page.locator("#" + fact).evaluate(el => getComputedStyle(el).color);
      check(color === colors[role], when + ": " + fact + " is " + color);
    }
  };

  // What it is, what it catches and how an agent uses it come before the example, and its background before any result.
  check(await page.evaluate(() => {
    const places = ["#process", "#what .results", ".cases", "#agents", "#example .case", "#runs", "#scene", "#criterion", "#change", "#review", "#start"]
      .map(place => document.querySelector(place));
    return places.every((place, i) => place && (!i || places[i - 1].compareDocumentPosition(place) & Node.DOCUMENT_POSITION_FOLLOWING));
  }), "The page is not in the order of the contract");
  if (errors.length) throw Error(errors.join(", "));
  const about = await page.locator(".hero .words, #what").allInnerTexts().then(all => all.join(" "));
  for (const words of ["coding agent", "requirements", "command-line tool", "No AI decides", ".NET 10 SDK", "xUnit v3 on Microsoft.Testing.Platform"])
    check(about.includes(words), "The start of the page does not say " + words);
  const background = await page.locator(".case").innerText();
  for (const words of ["10:00 to 11:00", "11:00 to 12:00", "should accept it", "AC-01", "The bug", "409", "201"])
    check(background.includes(words), "The background of the example does not say " + words);
  const instructions = await page.locator("#agents .file").allInnerTexts().then(all => all.join(" "));
  for (const words of ["dotnet run --project src/verdict-trail-cli", "Exit code 0", "Exit code 1", "Exit code 2 or 3", "Stop after two attempts"])
    check(instructions.includes(words), "The instructions do not say " + words);

  check((await page.locator("#agents").innerText()).includes("only in the VerdictTrail repository"),
    "The page does not say where guard, attempt and review-packet run");

  await page.goto(root + "?run=0");
  for (const id of ["what", "agents", "example", "start"]) {
    await page.locator(`nav a[href="#${id}"]`).press("Enter");
    await page.waitForURL("**#" + id);
    const section = page.locator("#" + id);
    check(await section.evaluate(el => getComputedStyle(el).outlineStyle === "none"),
      id + " has a section-wide outline");
    // This section has no controls of its own.
    if (id === "what") continue;
    await page.keyboard.press(webkit ? "Alt+Tab" : "Tab");
    check(await section.locator("a:focus, button:focus, pre:focus").count(), id + " lost keyboard focus");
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
  await checkRun(0, "An invalid run");

  for (const width of [360, 520, 640, 641, 1024, 1440]) {
    await page.setViewportSize({ width, height: 844 });
    const tops = new Set();
    for (const index of [0, 1, 2]) {
      await run(index).press("Enter");
      await checkRun(index, "Run " + index + " at " + width);
      tops.add(await page.locator("#change").evaluate(el => el.offsetTop));
    }
    check(tops.size === 1, "Changing the run moves the page at " + width + ": " + [...tops]);
    const below = new Set();
    for (const index of [0, 1]) {
      const fix = page.locator("#fixes button").nth(index);
      await fix.press("Enter");
      check(await fix.getAttribute("aria-pressed") === "true", "Wrong patch button at " + width);
      check(await page.locator("#file-name").innerText() === ["BookingTests.cs", "BookingPolicy.cs"][index] &&
        await page.locator("#check-result").innerText() === ["The bug is still there", "The bug is fixed"][index],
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

  // The walk through the mist, on the page as it rests and also while it moves.
  const AC = ["fail", "pass", "missing"];
  const signs = { fail: "Expected 201, got 409", missing: "Nothing proves it" };
  const walk = () => page.evaluate(() => ({
    marks: [...document.querySelectorAll("#scene .mark")].map(el => el.getAttribute("class").replace("mark ", "")),
    says: [...document.querySelectorAll("#scene .says.on")].map(el => el.textContent).join(" | "),
    at: document.querySelector("#scene .walker")?.getAttribute("transform").match(/[\d.]+/g).slice(0, 2).map(Number),
    flag: !!document.querySelector("#scene .no-flag.gone"),
    lit: !!document.querySelector("#scene .lit.on"),
  }));
  const checkRest = async (index, when) => {
    const { marks, says, flag, lit } = await walk();
    const passed = index === 1;
    const wanted = passed ? Array(5).fill("on pass") : ["on " + AC[index], ...Array(4).fill("wait")];
    check(marks.join() === wanted.join(), when + ": the marks are " + marks);
    check(says.includes(passed ? "Ready for review" : "Approval unavailable") && says.includes(passed ? "A person decides" : signs[AC[index]]),
      when + ": the bubbles say " + says);
    check(flag === passed && lit === passed, when + ": wrong flag or window");
  };
  const rested = async when => {
    await page.locator("#scene").evaluate(el => el.scrollIntoView({ block: "center", behavior: "instant" }));
    await page.waitForFunction(() => document.querySelectorAll("#scene .says.on").length ===
      (document.querySelector("#scene.pass") ? 1 : 2), null, { timeout: 15000 }).catch(() => check(false, when + ": the walk does not end"));
  };
  const stops = [];
  for (const width of [360, 1440]) {
    await page.setViewportSize({ width, height: 844 });
    await page.emulateMedia({ reducedMotion: "reduce" });
    for (const index of [0, 1, 2]) {
      await page.goto(root + "?run=" + index);
      await checkRest(index, "Reduced motion, run " + index + " at " + width);
      check(await page.evaluate(() => document.querySelector("#scene").getAnimations({ subtree: true }).length === 0),
        "Something moves with reduced motion in run " + index);
      stops[index] = (await walk()).at ?? [0, Infinity];
    }
    await page.emulateMedia({ reducedMotion: "no-preference" });
    for (const index of [0, 1, 2]) {
      await page.goto(root + "?run=" + index);
      // Every frame of a blocked run: no mark but the one of AC-01, and the person never beyond the obstacle.
      await page.evaluate(() => {
        window.seen = { y: Infinity, marks: new Set() };
        const look = () => {
          const y = Number(document.querySelector("#scene .walker")?.getAttribute("transform")?.match(/[\d.]+/g)?.[1]);
          if (y < seen.y) seen.y = y;
          document.querySelectorAll("#scene .mark.on").forEach(el => seen.marks.add(el.getAttribute("class")));
          requestAnimationFrame(look);
        };
        look();
      });
      await rested("Run " + index + " at " + width);
      await checkRest(index, "After the walk, run " + index + " at " + width);
      if (index === 1) continue;
      const seen = await page.evaluate(() => ({ y: window.seen.y, marks: [...window.seen.marks] }));
      // The trail only goes up, so its height tells how far the person got.
      check(seen.y >= stops[index][1] - 0.5, "Run " + index + ": the person goes past the obstacle, to " + seen.y);
      check(seen.marks.every(mark => mark === "mark on " + AC[index]), "Run " + index + " shows " + seen.marks);
    }
    for (const index of [0, 1, 2, 1, 0, 2, 0, 1, 2]) {
      await run(index).press("Enter");
      await page.waitForTimeout(90);
    }
    await rested("After changing quickly");
    await checkRest(2, "After changing quickly at " + width);
    check(await page.locator(".key li").count() === 4 && await page.locator(".key").isVisible(), "No key at " + width);
  }
  // The walk of the opening: it says how a change gets to a person, and nothing that looks like a result.
  await page.setViewportSize({ width: 1440, height: 844 });
  await page.goto(root);
  await page.waitForFunction(() => document.querySelector("#process .says.on"), null, { timeout: 15000 })
    .catch(() => check(false, "The walk of the opening does not end"));
  const told = await page.evaluate(() => [...document.querySelectorAll("#process text")]
    .filter(el => el.checkVisibility({ visibilityProperty: true })).map(el => el.textContent));
  for (const words of ["You agree on what it must do", "Your agent changes the code", "VerdictTrail runs the tests", "Each requirement gets a result", "You decide"])
    check(told.includes(words), "The opening does not say " + words);
  check(told.join().match(/\b[1-4]\b/g)?.sort().join() === "1,2,3,4", "The stops of the opening have the numbers " + told);
  check(await page.locator("#process .sign").evaluateAll(all => !all.some(el => el.checkVisibility())) && !await page.locator("#process .key").count(),
    "The opening shows marks of a result");
  // The example waits until it is in view, also when a run is chosen or the window changes before, and then it plays once.
  const person = () => page.locator("#scene .walker").getAttribute("transform");
  for (const width of [360, 1280]) {
    await page.setViewportSize({ width, height: 720 });
    await page.goto(root);
    // Just below the lower edge, the buttons are in view and the painting is not.
    await page.evaluate(() => scrollTo({ top: document.querySelector("#scene").getBoundingClientRect().top + scrollY - innerHeight + 40, behavior: "instant" }));
    await page.waitForTimeout(100);
    const start = await person();
    await run(1).click();
    await page.setViewportSize({ width: width === 360 ? 1000 : 800, height: 720 });
    await page.setViewportSize({ width, height: 720 });
    await page.waitForTimeout(700);
    check(await person() === start && !await page.locator("#scene .says.on, #scene .mark.on").count(),
      "The example starts before it is in view at " + width);
    await rested("Chosen before it is in view at " + width);
    await checkRest(1, "Chosen before it is in view at " + width);
  }
  await page.setViewportSize({ width: 1440, height: 844 });
  // Where the words are, at rest: each inside the window and its own plate, and none over a mark. In every run and layout,
  // when the page opens, after changing the run and after changing the size of the window.
  const misplaced = () => page.evaluate(async () => {
    const everything = [];
    for (const place of ["#process", "#example"]) {
    await document.fonts.ready;
    await new Promise(done => requestAnimationFrame(() => requestAnimationFrame(done)));
    const box = el => el.getBoundingClientRect();
    const shown = selector => [...document.querySelectorAll(place + " " + selector)].filter(el => el.checkVisibility({ visibilityProperty: true }) && box(el).width);
    const inside = (a, b, slack) => a.left >= b.left - slack && a.right <= b.right + slack;
    // What leaves the painting is cut there, before the edge of the window.
    const whole = (el, scene = el.closest(".scene")) => !scene ? inside(box(el), { left: 0, right: innerWidth }, 0)
      : inside(box(el), box(scene), 0) && box(el).top >= box(scene).top && box(el).bottom <= box(scene).bottom;
    const over = (a, b) => a.left < b.right - 1 && b.left < a.right - 1 && a.top < b.bottom - 1 && b.top < a.bottom - 1;
    const circles = [...document.querySelectorAll(place + " .mark circle")].filter(el => el.checkVisibility()).map(box);
    const plates = [...shown(".says.on .paper"), ...shown(".mark .name rect")];
    const found = [];
    const key = document.querySelector(place + " .key") && box(document.querySelector(place + " .key"));
    if (key && !whole(document.querySelector(place + " .key"))) found.push("the key is cut");
    if (key && [...circles, ...plates.map(box)].some(other => over(other, key))) found.push("the key covers a mark or other words");
    for (const plate of plates) {
      const words = [...plate.parentElement.querySelectorAll("text")];
      const name = words[0].textContent;
      if (!whole(plate)) found.push(name + " is cut");
      if (!words.every(text => inside(box(text), box(plate), 1))) found.push(name + " does not fit its plate");
      if (circles.some(circle => over(circle, box(plate)))) found.push(name + " covers a mark");
      if (plates.some(other => other !== plate && over(box(other), box(plate)))) found.push(name + " covers other words");
    }
    if (shown(".mark .name").length + shown(".says.on").length < (place === "#process" ? 5 : 6)) found.push("a name is missing");
    everything.push(...found.map(text => place + ": " + text));
    }
    return everything;
  });
  await page.emulateMedia({ reducedMotion: "reduce" });
  for (const width of [360, 600, 900, 901, 1024, 1100, 1101, 1180, 1280, 1281, 1440, 1920]) {
    await page.setViewportSize({ width, height: 844 });
    for (const index of [0, 1, 2]) {
      await page.goto(root + "?run=" + index);
      const report = async (when) => {
        const found = await misplaced();
        check(!found.length, "Run " + index + " " + when + " " + width + ": " + found.join(" and "));
      };
      await report("opened at");
      await page.setViewportSize({ width: width === 360 ? 820 : width - 60, height: 844 });
      await report("made " + (width === 360 ? "wider" : "narrower") + " from");
      await page.setViewportSize({ width, height: 844 });
      await run((index + 1) % 3).press("Enter");
      await report("changed to the next one at");
    }
  }
  await page.emulateMedia({ reducedMotion: "no-preference" });
  check(await page.locator(".motion, .fog, .key").evaluateAll(all => all.length > 0 && all.every(el => el.closest("[aria-hidden=true]"))),
    "The drawing is not hidden from assistive technology");

  // The pictures painted by the scroll.
  const easels = (where = page) => where.evaluate(() => [...document.querySelectorAll(".steps canvas")].map(el => {
    const { data } = el.getContext("2d").getImageData(0, 0, el.width, el.height);
    let left = 0;
    for (let i = 3; i < data.length; i += 4) left += data[i];
    return el.classList.contains("done") ? 0 : left / data.length / 63.75;
  }));
  for (const width of [360, 1440]) {
    await page.setViewportSize({ width, height: 844 });
    await page.goto(root);
    const height = await page.evaluate(() => document.documentElement.scrollHeight);
    let part = false;
    const last = [1, 1, 1];
    for (let y = 0; y < height; y += 120) {
      await page.evaluate(top => scrollTo({ top, behavior: "instant" }), y);
      await page.waitForTimeout(40);
      (await easels()).forEach((left, i) => {
        check(left <= last[i] + 0.001, "Picture " + i + " loses paint at " + width);
        part ||= left > 0.2 && left < 0.8;
        last[i] = left;
      });
    }
    await page.waitForTimeout(800);
    check(part, "The scroll does not paint the pictures at " + width);
    check((await easels()).join() === "0,0,0", "A picture is not finished at " + width + ": " + await easels());
    await page.evaluate(() => scrollTo({ top: 0, behavior: "instant" }));
    await page.waitForTimeout(200);
    check((await easels()).join() === "0,0,0", "Scrolling back removes the paint at " + width);
    check(await page.evaluate(() => document.documentElement.scrollHeight) === height, "Painting changes the height at " + width);
  }
  // A strip of the first picture is in view when the page opens, so nothing may cover it.
  await page.setViewportSize({ width: 1440, height: 844 });
  await page.goto(root);
  const above = await page.evaluate(() => document.querySelector(".steps img").getBoundingClientRect().top + scrollY);
  const lower = await (await page.context().browser().newContext()).newPage();
  await lower.setViewportSize({ width: 1440, height: 844 });
  await lower.addInitScript(top => addEventListener("DOMContentLoaded", () => scrollTo({ top, behavior: "instant" })), above - 844 + 60);
  await lower.goto(root);
  await lower.waitForTimeout(900);
  check(await lower.evaluate(() => { const { top } = document.querySelector(".steps img").getBoundingClientRect(); return top < innerHeight && top > innerHeight * 0.85; }),
    "The first picture is not at the lower edge");
  check(await lower.locator(".steps li:first-child canvas").count() === 0, "A picture in view turns back into a drawing");
  await lower.context().close();
  // Inside a page of another site, where an observer ignores its margin.
  const outer = await (await page.context().browser().newContext({ viewport: { width: 390, height: 844 } })).newPage();
  await outer.setContent(`<body style="margin:0"><iframe src="${root}" style="border:0;width:100vw;height:100vh"></iframe>`);
  const inner = await (await outer.waitForSelector("iframe")).contentFrame();
  await inner.waitForSelector(".steps", { state: "attached" });
  await inner.waitForLoadState();
  for (let y = 0, end = await inner.evaluate(() => document.querySelector(".steps").getBoundingClientRect().bottom); y < end; y += 200) {
    await inner.evaluate(top => scrollTo({ top, behavior: "instant" }), y);
    await outer.waitForTimeout(40);
  }
  await outer.waitForTimeout(800);
  check((await easels(inner)).join() === "0,0,0", "Inside another page, the paint left to put is " + await easels(inner));
  await outer.context().close();
  await page.emulateMedia({ reducedMotion: "reduce" });
  await page.goto(root);
  await page.evaluate(() => document.querySelector(".steps").scrollIntoView({ behavior: "instant" }));
  await page.waitForTimeout(500);
  check(await page.locator(".steps canvas").count() === 0, "Reduced motion shows a drawing");

  // Text over the painting, with the walk at rest. Compares the ink with the pixels behind it.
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
        for (let i = 0; i < data.length; i += 4) {
          const [dark, pale] = [light([data[i], data[i + 1], data[i + 2]]), ink].sort((a, b) => a - b);
          ratios.push((pale + 0.05) / (dark + 0.05));
        }
        // The worst 2% are single strokes of the brush.
        return [place, ratios.sort((a, b) => a - b)[Math.floor(ratios.length * 0.02)]];
      });
    }, [picture, boxes]);
  };
  for (const width of [360, 901, 1024, 1280, 1281, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    await page.goto(root);
    await page.evaluate(() => document.querySelector("#process img").decode());
    for (const [place, ratio] of await behind())
      check(ratio >= 4.5, place + " has contrast " + ratio.toFixed(2) + " at " + width);
    check(await page.evaluate(() => document.querySelector("h1").getBoundingClientRect().top -
      document.querySelector(".brand").getBoundingClientRect().bottom >= 8), "The title touches the header at " + width);
  }

  await page.emulateMedia({ reducedMotion: "no-preference" });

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
    // Without its fill, a button or a link that looks like one needs a border.
    for (const [name, border] of await page.locator("button, .button").evaluateAll(all =>
      all.map(el => [el.textContent.trim(), parseFloat(getComputedStyle(el).borderTopWidth)])))
      check(border > 0, "No border in " + name);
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
  check(await plain.locator("#criterion").innerText() === "× Failed" && await plain.locator("#scene.fail").count(),
    "Without JavaScript the page does not show With the bug");
  check(!await plain.locator("#runs, #fixes, #copy").evaluateAll(all => all.some(el => el.checkVisibility())),
    "Without JavaScript a dead control is visible");
  await plain.context().close();
  if (errors.length) throw Error(errors.join(", "));
}
