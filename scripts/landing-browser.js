// Visual regression checks for specs/landing/page.md on a local HTTP preview.
// playwright-cli open http://127.0.0.1:18743/
// playwright-cli run-code "$(cat scripts/landing-browser.js)"
async (page) => {
  const errors = [];
  const check = (ok, message) => {
    if (!ok) errors.push(message);
  };
  page.on("pageerror", error => errors.push("The page throws " + error.message));
  const root = page.url().split(/[?#]/)[0];
  const webkit = page.context().browser().browserType().name() === "webkit";
  const shown = (id) => page.locator(`#${id} > .shown`).innerText();
  const expected = [
    { tone: "fail", verdict: "Review blocked", status: "Failed", observed: "409 slot taken", human: "You cannot approve a blocked run.", reason: "The other four requirements passed" },
    { tone: "pass", verdict: "Ready for review", status: "Passed", observed: "201 booking created", human: "Everything is proven. Approving it is still up to you.", reason: "all five requirements are proven" },
    { tone: "none", verdict: "Review blocked", status: "Unverified", observed: "Nothing no test is linked", human: "You cannot approve a blocked run.", reason: "none is linked to this requirement" },
  ];
  const run = (index) => page.locator("#runs button").nth(index);
  const checkRun = async (index, when) => {
    const { tone, reason, ...facts } = expected[index];
    check(await run(index).getAttribute("aria-pressed") === "true" && await page.locator("#runs [aria-pressed=true]").count() === 1,
      when + ": wrong selector");
    for (const [fact, text] of Object.entries(facts)) check((await shown(fact)).replace(/\s+/g, " ").trim() === text, when + ": wrong text in " + fact);
    check((await shown("reason")).includes(reason), when + ": wrong reason");
    check(await page.locator("#status > .shown").evaluate((el, tone) => el.classList.contains(tone), tone), when + ": wrong sign");
    // The track says the same as the words: whole, stopped at a block, or only an outline.
    const [part, block, outline] = await page.locator("#ac1 .lane").evaluate(el => [
      el.querySelector("i").getBoundingClientRect().width / Math.max(1, el.getBoundingClientRect().width),
      getComputedStyle(el.querySelector("b")).display !== "none", getComputedStyle(el).borderTopStyle === "dashed"]);
    check(await page.locator("#ac1 .lane").isVisible() && block === (tone === "fail") && outline === (tone === "none") &&
      (tone === "pass" ? part > 0.98 : tone === "none" ? part < 0.02 : part > 0.4 && part < 0.6), when + ": wrong track " + [part, block, outline]);
  };

  // What it is, how it works and what it catches come before the example, and its background before any result.
  check(await page.evaluate(() => {
    const places = [".pitch", ".what .results", ".what .rules", "#how", ".catches", "#example .story", "#runs", "#app", ".diffs", "#agents", ".limits", "#start", "footer"]
      .map(place => document.querySelector(place));
    return places.every((place, i) => place && (!i || places[i - 1].compareDocumentPosition(place) & Node.DOCUMENT_POSITION_FOLLOWING));
  }), "The page is not in the order of the contract");
  if (errors.length) throw Error(errors.join(", "));
  const says = async (place, all) => {
    const text = (await page.locator(place).allTextContents()).join(" ");
    for (const words of all) check(text.includes(words), place + " does not say " + words);
  };
  await says(".pitch, .what", ["coding agent", "requirement", "command-line tool", "No AI decides", "One gap blocks", ".NET 10 SDK", "xUnit, NUnit, MSTest or TUnit"]);
  await says("#how", ["You agree on what it must do", "Your agent says it is done", "VerdictTrail runs the tests", "You decide"]);
  await says("#example .story", ["10:00 to 11:00", "11:00 to 12:00", "should accept it", "AC-01", "The bug", "409", "201"]);
  await says("#agents", ["AGENTS.md", "dotnet verdict-trail verify", "Exit code 0", "Exit code 1", "Exit code 2 or 3", "Stop after two attempts",
    "First, install the package", "also run in your repository", "runs only in the VerdictTrail one", "weak-tests", "which faults your tests miss"]);
  await says("#start", ["Install it in your repository", "dotnet tool install verdict-trail --prerelease", "user guide", "git clone", "3/3 scenarios"]);
  await says(".results", ["No test is linked", "did not run", "leaves out a case"]);
  const lines = await page.locator(".diffs pre").allTextContents();
  check(lines.join("\n") === ["BookingTests.cs", "- Assert.Equal(201, status);", "+ Assert.Equal(409, status);",
    "BookingPolicy.cs", "- return start <= existingEnd;", "+ return start < existingEnd;"].join("\n"), "The two changes are not the ones of the example: " + lines);
  check(await page.locator(".journey canvas[aria-hidden=true], .journey .stop[aria-hidden=true]").count() === 2, "The drawing is not hidden from assistive technology");
  check(await page.locator("header .repo svg, footer .repo svg").count() === 2, "The GitHub mark is not in the header and the footer");
  check(await page.locator("a[href^=http]").evaluateAll(all => all.every(el => /^https:\/\/github\.com\/santictz\/verdict-trail([#/]|$)/.test(el.href) || el.href === "https://santiagocortez.com.ar/" && el.closest(".by"))),
    "A link leaves for another site");

  // The sign of the dashboard. A run is blocked with an exclamation mark, and not a cross, when nothing failed.
  check(await page.locator(".catches .st").evaluateAll(all => all.map(el => el.className.replace("st ", "")).join()) === "fail,none,none block,none block",
    "A case has a sign that the dashboard does not give it");

  await page.goto(root + "?run=0");
  for (const id of ["how", "example", "agents", "start"]) {
    await page.locator(`${id === "start" ? ".pitch" : "header nav"} a[href="#${id}"]`).press("Enter");
    await page.waitForURL("**#" + id);
    const section = page.locator("#" + id);
    check(await section.evaluate(el => getComputedStyle(el).outlineStyle === "none"), id + " has a section-wide outline");
    // This section has no controls of its own.
    if (id === "how") continue;
    await page.keyboard.press(webkit ? "Alt+Tab" : "Tab");
    check(await section.locator("a:focus, button:focus, pre:focus").count(), id + " lost keyboard focus");
  }

  await page.goto(root + "?run=0");
  await run(1).press("Enter");
  await page.locator('header nav a[href="#agents"]').press("Enter");
  await page.waitForURL("**run=1#agents");
  await run(2).press("Enter");
  await page.goBack();
  await checkRun(1, "Back");
  await page.goForward();
  await checkRun(2, "Forward");
  await page.goto(root + "?run=9");
  await checkRun(0, "An invalid run");

  for (const width of [360, 520, 700, 701, 768, 1000, 1001, 1024, 1180, 1345, 1440, 1920]) {
    await page.setViewportSize({ width, height: 844 });
    const tops = new Set();
    for (const index of [0, 1, 2]) {
      await run(index).press("Enter");
      await checkRun(index, "Run " + index + " at " + width);
      tops.add(await page.locator(".green").evaluate(el => el.offsetTop));
    }
    // The track and the words change together: at once and in each of the next frames.
    const frames = await page.evaluate(async () => {
      const seen = [];
      const buttons = [...document.querySelectorAll("#runs button")];
      const lane = document.querySelector("#ac1 .lane");
      // WebKit refuses more than 100 changes of the address in ten seconds. The address is checked above.
      history.replaceState = () => {};
      for (const [from, to] of [[1, 2], [1, 0], [2, 1], [0, 1], [0, 2], [2, 0]]) {
        buttons[from].click();
        await new Promise(done => setTimeout(done, 30));
        buttons[to].click();
        for (let frame = 0; frame < 5; frame++) {
          const part = lane.querySelector("i").getBoundingClientRect().width / lane.getBoundingClientRect().width;
          const status = document.querySelector("#status > .shown").textContent;
          if (!(status === "Passed" ? part > 0.98 : status === "Unverified" ? part < 0.02 : part > 0.4 && part < 0.6))
            seen.push(status + " with " + part.toFixed(2) + " in the frame " + frame);
          await new Promise(requestAnimationFrame);
        }
      }
      delete history.replaceState;
      return seen;
    });
    check(!frames.length, "The track is late at " + width + ": " + frames);
    check(tops.size === 1, "Changing the run moves the page at " + width + ": " + [...tops]);
    check(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), "Horizontal overflow at " + width);
    // No section is followed by an empty screen: between two of them there are at most 200 px without content.
    const gaps = await page.evaluate(() => [...document.querySelectorAll("main > section:not(.journey, .start)")].map(section => {
      const { top, bottom } = section.getBoundingClientRect();
      const inside = [...section.querySelectorAll("h2, p, li, pre, table, .app, .limits")].map(el => el.getBoundingClientRect());
      return [section.className, Math.min(...inside.map(box => box.top)) - top, bottom - Math.max(...inside.map(box => box.bottom))];
    }));
    for (const [name, above, below] of gaps)
      check(above <= 120 && below <= 120, name + " leaves " + Math.round(above) + " and " + Math.round(below) + " px empty at " + width);
  }

  // Each status has its own color in its word and its sign. Red and green also tell the removed line from the added one.
  const palette = await page.evaluate(() => {
    const family = color => {
      const [r, g, b] = color.match(/[\d.]+/g).map(Number);
      const [high, low] = [Math.max(r, g, b), Math.min(r, g, b)];
      if (high - low < 30) return "neutral";
      if (high === b) return "blue";
      if (high === g) return "green";
      return (g - b) / (high - low) > 0.4 ? "amber" : "red";
    };
    const wrong = [];
    for (const el of document.querySelectorAll(".catches .st, .app .st, .stop")) {
      const word = el.textContent.split(" ").at(-1).toLowerCase();
      const wanted = { passed: "blue", failed: "red", unverified: "amber", blocked: "neutral" }[word];
      const sign = getComputedStyle(el, "::before");
      const painted = word === "unverified" ? sign.borderTopColor : sign.backgroundColor;
      if (family(painted) !== wanted || family(getComputedStyle(el).color) !== wanted) wrong.push(el.textContent + " is " + family(getComputedStyle(el).color) + " with a sign in " + family(painted));
    }
    for (const [place, wanted] of [["del", "red"], ["ins", "green"]])
      for (const el of document.querySelectorAll(".diffs " + place))
        if (family(getComputedStyle(el).color) !== wanted) wrong.push(el.textContent + " is " + family(getComputedStyle(el).color));
    return wrong;
  });
  check(!palette.length, "Wrong colors: " + palette.join("; "));

  // Text over a picture or a tinted surface. Compares the ink with the pixels behind it.
  const behind = async (areas) => {
    const boxes = await page.evaluate(areas => {
      const found = [];
      // Every text with its own color, so that a new one is measured without adding it to a list.
      for (const area of document.querySelectorAll(areas)) {
        const texts = document.createTreeWalker(area, NodeFilter.SHOW_TEXT, node =>
          node.data.trim() ? NodeFilter.FILTER_ACCEPT : NodeFilter.FILTER_SKIP);
        while (texts.nextNode()) {
          if (!texts.currentNode.parentElement.checkVisibility({ visibilityProperty: true, opacityProperty: true })) continue;
          const range = document.createRange();
          range.selectNodeContents(texts.currentNode);
          const ink = getComputedStyle(texts.currentNode.parentElement).color.match(/[\d.]+/g).slice(0, 3).map(Number);
          // Long lines of code go on beyond their box, which scrolls.
          const frame = texts.currentNode.parentElement.closest("pre")?.getBoundingClientRect() ?? { left: 0, right: innerWidth };
          for (const line of range.getClientRects()) {
            const left = Math.max(line.left, frame.left);
            const box = new DOMRect(left, line.y, Math.max(0, Math.min(line.right, frame.right) - left), line.height);
            if (box.width && box.top >= 0 && box.bottom <= innerHeight) found.push(['"' + texts.currentNode.data.trim().slice(0, 30) + '"', ink, box.x, box.y, box.width, box.height]);
          }
        }
      }
      const style = document.createElement("style");
      style.id = "no-text";
      style.textContent = "body * { color: transparent !important; text-decoration-color: transparent !important }";
      document.head.append(style);
      return found;
    }, areas);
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
        // The worst 2% are the edge of the letters that the picture keeps.
        return [place, ratios.sort((a, b) => a - b)[Math.floor(ratios.length * 0.02)]];
      });
    }, [picture, boxes]);
  };

  // The tracks that fill with the scroll. Counts the colored part of the drawing: blue is what is proven.
  const settle = () => page.waitForFunction(() => {
    if (window.moved) {
      window.moved = false;
      window.before = null;
      return false;
    }
    const canvas = document.querySelector(".journey canvas");
    const now = canvas.toDataURL("image/webp", 0.1);
    const same = window.before === now;
    window.before = now;
    return same;
  }, null, { polling: 120, timeout: 10000 });
  // Where the picture was last drawn, to look at places of it while it moves.
  await page.addInitScript(() => {
    const draw = CanvasRenderingContext2D.prototype.drawImage;
    CanvasRenderingContext2D.prototype.drawImage = function (image, ...place) {
      if (this.canvas.isConnected) window.picture = place;
      return draw.call(this, image, ...place);
    };
  });
  const drawn = () => page.evaluate(() => {
    const canvas = document.querySelector(".journey canvas");
    const { data } = canvas.getContext("2d").getImageData(0, 0, canvas.width, canvas.height);
    // All of AC-01 beyond its block, with points across it and closer to each other than any mark that can be seen.
    const [left, top, width, height] = window.picture;
    const past = (window.beyond ?? []).map(([x, y]) => [left + x * width, top + y * height])
      .filter(([x, y]) => x > 0 && y > 0 && x < canvas.width && y < canvas.height).map(([x, y]) => {
        const at = (Math.floor(y) * canvas.width + Math.floor(x)) * 4;
        // The dashed line of the claim is grey, and it can be there.
        return data[at + 2] - data[at] > 70;
      });
    let blue = 0;
    let black = 0;
    for (let i = 0; i < data.length; i += 16) {
      const [r, g, b] = [data[i], data[i + 1], data[i + 2]];
      if (b - r > 70) blue++;
      if (data[i + 3] && Math.max(r, g, b) < 90) black++;
    }
    // The place of the black block on AC-01, which the note of the agent never covers.
    const place = window.blockAt && [left + window.blockAt[0] * width, top + window.blockAt[1] * height];
    const at = place && place[0] > 0 && place[0] < canvas.width && place[1] > 0 && place[1] < canvas.height && (Math.floor(place[1]) * canvas.width + Math.floor(place[0])) * 4;
    const block = Boolean(at) && Math.max(data[at], data[at + 1], data[at + 2]) < 90;
    return { block, blue: blue / (data.length / 16), black: black / (data.length / 16), past };
  });
  const place = async (part) => {
    await page.evaluate(part => {
      const box = document.querySelector(".journey").getBoundingClientRect();
      window.moved = true;
      scrollTo({ top: box.top + scrollY + part * (box.height - innerHeight), behavior: "instant" });
    }, part);
    await settle();
    return { ...await drawn(), step: await page.locator(".journey li").evaluateAll(all => all.map(el => el.classList.contains("on")).join()) };
  };
  for (const [width, height] of [[360, 780], [1440, 900]]) {
    await page.setViewportSize({ width, height });
    await page.goto(root);
    await page.waitForSelector(".journey.live");
    // The edges of the track, from the script that draws them.
    const points = await page.evaluate(async () => {
      const source = await (await fetch("verdict-trail-tracks.js")).text();
      const track = JSON.parse(source.match(/const TRACKS = \[\s*(\[\[.*\]\]),\n/)[1]);
      const block = Number(source.match(/const BLOCK = ([\d.]+)/)[1]);
      const stop = Number(source.match(/const STOP = ([\d.]+)/)[1]);
      const [, ax, ay, bx, by] = track.find(([along]) => along > (stop + block) / 2);
      window.blockAt = [(ax + bx) / 2, (ay + by) / 2];
      window.beyond = [];
      track.slice(1).forEach((to, i) => {
        for (let step = 0; step < 12; step++) {
          const [along, ax, ay, bx, by] = track[i].map((value, n) => value + (to[n] - value) * step / 12);
          if (along > block + 0.02) for (const side of [0.15, 0.3, 0.5, 0.7, 0.85]) window.beyond.push([ax + (bx - ax) * side, ay + (by - ay) * side]);
        }
      });
      return window.beyond.length;
    });
    check(points > 500, "Only " + points + " points of AC-01 are watched");
    const seen = [];
    for (let i = 0; i <= 50; i++) seen.push(await place(i / 50));
    const at = " at " + width;
    // The marked step decides which samples are early. The scroll rounds to whole pixels, so the one at the limit can be in either step.
    const early = seen.filter(({ step }) => /^true|^false,true/.test(step));
    // The words of the note of the agent are almost black too, so in its step the block is looked for in its place.
    check(early.length >= 20 && seen[50].block && early.every(({ blue, black, block, step }) => blue < 0.001 && !block && (black < 0.001 || step.startsWith("false,true"))),
      "A track fills before VerdictTrail runs the tests" + at + ": " + early.map(({ blue }) => blue.toFixed(4)));
    check(seen[50].past.length && !seen.some(({ past }) => past.includes(true)),
      "AC-01 is proven beyond its block" + at + ", in the steps " + seen.flatMap(({ past }, i) => past.includes(true) ? [i] : []));
    check(seen[50].blue > 0.08 && seen[50].black > 0.0008, "The tracks do not end full with a black block" + at + ": " + JSON.stringify(seen[50]));
    check(new Set(seen.map(({ step }) => step)).size === 4 && seen.every(({ step }) => step.match(/true/g).length === 1),
      "The four steps are not marked one at a time" + at);
    check(await page.locator(".journey .stop").evaluate(el => el.checkVisibility({ opacityProperty: true }) &&
      el.getBoundingClientRect().right <= innerWidth), "The label of the block is not in view" + at);
    // The movement takes the third step, neither less nor more: a scroll that changes nothing looks broken.
    check(seen[42].blue - seen[36].blue > 0.001 && seen[23].blue > 0.002, "The tracks start late or end early" + at + ": " + [23, 36, 42].map(i => seen[i].blue.toFixed(4)));
    const jump = Math.max(...seen.slice(1).map(({ blue }, i) => Math.abs(blue - seen[i].blue)));
    check(jump < seen[50].blue / 6, "The drawing jumps " + jump.toFixed(3) + at);
    // Text is measured over the tracks as they move too.
    for (const part of [0, 0.3, 0.45, 0.6, 0.75, 1]) {
      await place(part);
      await page.waitForTimeout(350);
      for (const [name, ratio] of await behind(".journey")) check(ratio >= 4.5, name + " has contrast " + ratio.toFixed(2) + " with the scroll at " + part + at);
    }
    check((await place(0.3)).blue < 0.001, "Scrolling back keeps the tracks full" + at);
  }
  // At the end the four other tracks are blue beyond the point where AC-01 stops, and AC-01 is grey there.
  const beyond = await (async () => {
    await place(1);
    return page.evaluate(() => {
      const canvas = document.querySelector(".journey canvas");
      const fit = Math.max(canvas.width / 2880, canvas.height / 1620);
      const [w, h] = [2880 * fit, 1620 * fit];
      return [[0.866, 0.437], [0.845, 0.373], [0.825, 0.312], [0.806, 0.255], [0.789, 0.202]].map(([x, y]) => {
        const [r, , b] = canvas.getContext("2d").getImageData((canvas.width - w) / 2 + x * w, canvas.height - h + y * h, 1, 1).data;
        return b - r > 40;
      });
    });
  })();
  check(beyond.join() === "false,true,true,true,true", "Beyond the block the tracks are proven: " + beyond);

  // Without movement, or without a picture, the section is the last picture and every text.
  // A lazy picture loads when it is in view. It is asked again and again, because decode() can wait forever.
  const loaded = async picture => {
    await picture.evaluate(el => el.scrollIntoView({ block: "center", behavior: "instant" }));
    for (let i = 0; i < 50; i++) {
      if (await picture.evaluate(el => el.checkVisibility() && el.complete && el.naturalWidth > 0)) return true;
      await page.waitForTimeout(100);
    }
    return false;
  };
  const still = async (target, when) => {
    check(!await target.locator(".journey.live").count() && await loaded(target.locator(".journey img")) &&
      !await target.locator(".journey canvas").isVisible(), when + " does not show the picture");
    check(await target.locator(".journey li p").evaluateAll(all => all.length === 4 && all.every(el => el.offsetHeight > 15 && getComputedStyle(el).opacity === "1")),
      when + " hides the text of a step");
    check(await target.locator(".journey").evaluate(el => el.offsetHeight <= Math.max(innerHeight, 900, innerWidth * 0.41)), when + " keeps the long scroll");
  };
  // Turned on between two frames of the movement.
  for (let i = 0; i < 6; i++) {
    await page.emulateMedia({ reducedMotion: "no-preference" });
    await page.waitForSelector(".journey.live");
    await page.evaluate(part => {
      const box = document.querySelector(".journey").getBoundingClientRect();
      scrollTo({ top: box.top + scrollY + part * (box.height - innerHeight), behavior: "instant" });
    }, i % 2 ? 0.2 : 0.9);
    await page.waitForTimeout(40);
    await page.emulateMedia({ reducedMotion: "reduce" });
    await page.waitForTimeout(60);
  }
  await page.waitForTimeout(300);
  await still(page, "Reduced motion with the page open");
  await page.goto(root);
  await still(page, "Reduced motion");
  check(await page.evaluate(() => [...document.querySelectorAll("*")].every(el => getComputedStyle(el).transitionDuration.split(", ").every(time => parseFloat(time) === 0))),
    "Reduced motion keeps a transition");
  await page.emulateMedia({ reducedMotion: "no-preference" });
  await page.route("**/verdict-trail-empty.webp", route => route.abort());
  await page.goto(root);
  await page.waitForTimeout(500);
  await still(page, "A missing picture");
  await page.unroute("**/verdict-trail-empty.webp");
  await page.route("**/verdict-trail-run.webp", route => route.abort());
  for (const reducedMotion of ["no-preference", "reduce"]) {
    await page.emulateMedia({ reducedMotion });
    await page.goto(root);
    await page.locator(".journey").evaluate(el => el.scrollIntoView({ behavior: "instant" }));
    await page.waitForTimeout(500);
    check(await page.locator(".journey").evaluate(el => !el.matches(".live") && !el.querySelector("img").checkVisibility() && el.offsetHeight < 700 &&
      [...el.querySelectorAll("li p")].filter(text => text.offsetHeight > 15).length === 4), "Without the last picture, the steps are not alone, " + reducedMotion);
  }
  await page.unroute("**/verdict-trail-run.webp");
  await page.emulateMedia({ reducedMotion: "no-preference" });

  // The text stays off the tracks in low and wide windows, where they do not move, and at the limit of the ones where they do.
  for (const [width, height, moves] of [[844, 390, false], [360, 560, false], [600, 600, false], [1440, 450, false], [2560, 639, false], [3440, 859, false],
    [360, 640, true], [600, 640, true], [701, 640, true], [740, 640, true], [844, 640, true], [1600, 640, true], [2560, 640, true], [2560, 1024, true], [3440, 860, true], [3440, 1305, true]]) {
    await page.setViewportSize({ width, height });
    await page.goto(root);
    await page.waitForTimeout(300);
    const at = " at " + width + " × " + height;
    check(await page.locator(".journey.live").count() === Number(moves), "The tracks " + (moves ? "do not move" : "move") + at);
    if (!moves) await still(page, "A low window");
    for (const part of moves ? [0, 0.38, 0.5, 0.68, 0.76, 1] : ["h2", "li:nth-child(1)", "li:nth-child(2)", "li:nth-child(3)", "li:nth-child(4)"]) {
      if (moves) await place(part);
      else await page.locator(".journey " + part).evaluate(el => el.scrollIntoView({ block: "center", behavior: "instant" }));
      await page.waitForTimeout(moves ? 350 : 50);
      const texts = await behind(".journey");
      check(texts.length, "No text of the steps is in view" + at);
      for (const [name, ratio] of texts) check(ratio >= 4.5, name + " has contrast " + ratio.toFixed(2) + at + ", " + part);
    }
  }
  // A new size or preference in the middle of the section leaves the reader in the same step, and coming back too.
  const reading = () => page.evaluate(() => {
    const journey = document.querySelector(".journey");
    const middle = innerHeight / 2;
    const { top, bottom } = journey.getBoundingClientRect();
    if (top > middle || bottom < middle) return "outside";
    const steps = [...journey.querySelectorAll("li")];
    if (journey.matches(".live")) return steps.findIndex(el => el.matches(".on"));
    const far = steps.map(el => el.getBoundingClientRect()).map(box => Math.abs(box.top + box.height / 2 - middle));
    return far.indexOf(Math.min(...far));
  });
  for (const [from, to] of [[[3440, 860], [3440, 859]], [[2560, 640], [2560, 639]], [[390, 844], [844, 390]], [[1440, 900], [1000, 700]], [[1440, 900], [720, 450]], [[1280, 800], [800, 1280]], [[1440, 900], "reduce"]]) {
    const change = async size => {
      if (Array.isArray(size)) await page.setViewportSize({ width: size[0], height: size[1] });
      else await page.emulateMedia({ reducedMotion: size });
      await page.waitForTimeout(400);
    };
    await change("no-preference");
    await change(from);
    await page.goto(root);
    await page.waitForSelector(".journey.live");
    // The link of the header leaves the section a fraction of a pixel below the top. The last places are the edges and just outside them.
    for (const [step, part] of [[0, 0.06], [1, 0.3], [2, 0.64], [2, 0.78], [3, 0.95], [0, "link"], [0, -0.2], [3, 1], [3, 1.2]]) {
      if (part === "link") {
        await page.evaluate(() => {
          window.moved = true;
          document.documentElement.style.scrollBehavior = "auto";
          document.querySelector(".bar a[href='#how']").click();
        });
        await settle();
      } else await place(part);
      const seen = [await reading()];
      await change(to);
      seen.push(await reading());
      await change(Array.isArray(to) ? from : "no-preference");
      seen.push(await reading());
      check(seen.every(value => value === step), "From " + from + " to " + to + " and back, the step " + step + " at " + part + " becomes " + seen);
    }
    // Below the section, the text in view stays.
    if (from[0] !== to[0]) continue;
    const below = () => page.locator(".catches h2").evaluate(el => Math.round(el.getBoundingClientRect().top));
    await page.locator(".catches h2").evaluate(el => el.scrollIntoView({ behavior: "instant" }));
    await page.waitForTimeout(100);
    const top = await below();
    await change(to);
    check(Math.abs(await below() - top) <= 5, "The text below the tracks moves " + (await below() - top) + " px from " + from + " to " + to);
  }
  await page.emulateMedia({ reducedMotion: "no-preference" });
  await page.setViewportSize({ width: 1440, height: 900 });
  // Firefox restores the place before the script runs, when the section is still low. Here the script waits for that.
  for (const [step, part] of [[0, 0.06], [1, 0.3], [2, 0.64], [3, 0.95]]) {
    await page.goto(root);
    await page.waitForSelector(".journey.live");
    await place(part);
    const left = await page.evaluate(() => scrollY);
    await page.goto(root + "?other=1");
    const script = "**/verdict-trail-tracks.js";
    await page.route(script, async route => {
      await page.evaluate(top => {
        history.scrollRestoration = "manual";
        scrollTo({ top, behavior: "instant" });
      }, left);
      await route.continue();
    });
    await page.goBack();
    await page.waitForSelector(".journey.live");
    await page.waitForTimeout(400);
    await page.unroute(script);
    const seen = await reading();
    check(seen === step, "Going back to the step " + step + " shows " + seen + ", " + Math.round(await page.evaluate(() => scrollY) - left) + " px away");
  }

  await page.emulateMedia({ reducedMotion: "reduce" });
  for (const width of [360, 768, 1024, 1280, 1440, 1920]) {
    await page.setViewportSize({ width, height: 900 });
    await page.goto(root);
    await page.evaluate(() => Promise.all([...document.images].map(image => { image.loading = "eager"; return image.decode(); })));
    for (const areas of [".bar, .pitch, .tag", ".what", ".journey", ".catches", ".story, #runs, .app", ".green", ".agents > ol", ".enforce, .limits", ".start .wrap", "footer .wrap"]) {
      await page.evaluate(areas => document.querySelector(areas).scrollIntoView({ block: "start", behavior: "instant" }), areas);
      for (const [place, ratio] of await behind(areas))
        check(ratio >= 4.5, place + " has contrast " + ratio.toFixed(2) + " at " + width);
    }
  }
  // The mark of the focus against what is around it, on every control.
  const rings = async (when) => {
    await page.keyboard.press(webkit ? "Alt+Tab" : "Tab");
    for (const control of await page.locator("a, button, [tabindex='0']").all()) {
      if (!await control.isVisible()) continue;
      await control.focus();
      const [name, color, x, y, width, height, offset] = await control.evaluate(el => {
        const box = el.getBoundingClientRect();
        const style = getComputedStyle(el);
        return [el.textContent.trim().slice(0, 30), style.outlineStyle === "none" ? "" : style.outlineColor, box.x, box.y, box.width, box.height, parseFloat(style.outlineOffset)];
      });
      const clip = { x: Math.max(0, Math.floor(x) - 8), y: Math.max(0, Math.floor(y) - 8), width: width + 16, height: Math.min(height + 16, 600) };
      const source = (await page.screenshot({ clip, animations: "disabled" })).toString("base64");
      const ratio = color && await page.evaluate(async ([source, color, left, top, away]) => {
        const image = new Image();
        image.src = "data:image/png;base64," + source;
        await image.decode();
        const canvas = document.createElement("canvas");
        canvas.width = image.width;
        canvas.height = image.height;
        const context = canvas.getContext("2d");
        context.drawImage(image, 0, 0);
        const light = color => color.map(value => value / 255)
          .map(value => value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4)
          .reduce((sum, value, i) => sum + value * [0.2126, 0.7152, 0.0722][i], 0);
        const ink = light(color.match(/[\d.]+/g).slice(0, 3).map(Number));
        // A row and a column in the gap between the edge of the control and its outline, which can be inside.
        const row = context.getImageData(left + 8, top + away, Math.max(1, image.width - left - 24), 1).data;
        const column = context.getImageData(left + away, top + 8, 1, Math.max(1, image.height - top - 24)).data;
        const ratios = [];
        for (const data of [row, column]) for (let i = 0; i < data.length; i += 4) {
          const [dark, pale] = [light([data[i], data[i + 1], data[i + 2]]), ink].sort((a, b) => a - b);
          ratios.push((pale + 0.05) / (dark + 0.05));
        }
        return ratios.sort((a, b) => a - b)[Math.floor(ratios.length * 0.05)];
      }, [source, color, Math.round(x - clip.x), Math.round(y - clip.y), offset < 0 ? 2 : -2]);
      check(ratio >= 3, "The focus of " + name + " has contrast " + (ratio || 0).toFixed(2) + when);
    }
  };
  for (const width of [360, 1440]) {
    await page.setViewportSize({ width, height: 900 });
    await page.goto(root);
    await rings(" at " + width);
    if (width > 700) continue;
    const small = await page.locator("a:not(.skip), button").evaluateAll(all => all.filter(el => el.checkVisibility() && el.getBoundingClientRect().height < 44)
      .map(el => el.textContent.trim() + " " + Math.round(el.getBoundingClientRect().height)));
    check(!small.length, "Less than 44 px to touch on a phone: " + small);
  }
  await page.emulateMedia({ reducedMotion: "no-preference" });

  // Selection and focus are different marks, and both survive forced colors. WebKit does not replace colors.
  const look = target => target.evaluate(el => {
    const style = getComputedStyle(el);
    return [style.backgroundColor, style.color, style.outlineStyle, style.outlineColor, style.outlineOffset, style.borderTopWidth].join();
  });
  if (!webkit) {
    await page.emulateMedia({ forcedColors: "active" });
    for (const group of ["#runs"]) {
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
    for (const [name, border] of await page.locator("button, .btn").evaluateAll(all =>
      all.map(el => [el.textContent.trim(), parseFloat(getComputedStyle(el).borderTopWidth)])))
      check(border > 0, "No border in " + name);
    const copy = page.locator(".copy").first();
    const before = await look(copy);
    await page.keyboard.press("Tab");
    await copy.focus();
    check(await look(copy) !== before, "Forced colors hide the focus of Copy command");
    check(await copy.evaluate(el => parseFloat(getComputedStyle(el).borderTopWidth) > 0), "No border in Copy command");
    // The signs, the tracks and the mark of the focus take the system colors, in a light and in a dark theme.
    for (const colorScheme of ["light", "dark"]) {
      await page.emulateMedia({ forcedColors: "active", colorScheme });
      await page.goto(root);
      await page.keyboard.press("Tab");
      await page.locator("#runs [aria-pressed=true]").focus();
      const signs = await page.evaluate(() => {
        const probe = document.body.appendChild(document.createElement("i"));
        const system = color => {
          probe.style.cssText = "forced-color-adjust: none; color: " + color;
          return getComputedStyle(probe).color;
        };
        const light = color => color.match(/[\d.]+/g).slice(0, 3).map(value => value / 255)
          .map(value => value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4)
          .reduce((sum, value, i) => sum + value * [0.2126, 0.7152, 0.0722][i], 0);
        const ratio = (a, b) => (Math.max(light(a), light(b)) + 0.05) / (Math.min(light(a), light(b)) + 0.05);
        const clear = color => /^rgba.*, 0\)$/.test(color);
        const canvas = system("Canvas");
        const found = [];
        for (const el of document.querySelectorAll(".st")) {
          const { color, backgroundColor } = getComputedStyle(el, "::before");
          found.push(["The sign of " + el.textContent, ratio(color, clear(backgroundColor) ? canvas : backgroundColor), 4.5]);
          if (el.matches(".fail")) found.push(["The block of " + el.textContent, ratio(backgroundColor, canvas), 3]);
        }
        for (const el of document.querySelectorAll(".lane i, .lane b")) if (el.checkVisibility() && el.offsetWidth)
          found.push(["A track", ratio(getComputedStyle(el).backgroundColor, canvas), 3]);
        found.push(["The focus", ratio(getComputedStyle(document.activeElement).outlineColor, canvas), 3]);
        const dark = light(canvas) < 0.1;
        probe.remove();
        return { dark, found };
      });
      // Firefox keeps its light system colors when it is automated.
      if (page.context().browser().browserType().name() === "chromium") check(signs.dark === (colorScheme === "dark"), "The system theme is not " + colorScheme);
      for (const [name, ratio, least] of signs.found) check(ratio >= least, name + " has contrast " + ratio.toFixed(2) + " in a " + colorScheme + " system theme");
    }
    await page.emulateMedia({ forcedColors: "none", colorScheme: "light" });
  }

  const plain = await (await page.context().browser().newContext({ javaScriptEnabled: false })).newPage();
  await plain.goto(root);
  check((await plain.locator("#status").innerText()).includes("Failed") && await plain.locator("#app[data-run=fail]").count(),
    "Without JavaScript the page does not show With the bug");
  check(!await plain.locator("#runs, .copy").evaluateAll(all => all.some(el => el.checkVisibility())), "Without JavaScript a dead control is visible");
  await still(plain, "Without JavaScript");
  await plain.context().close();
  if (errors.length) throw Error(errors.join(", "));
}
