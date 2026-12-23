// specs/dashboard/run-review.md, URL and focus, in a real browser because bUnit has no history.
// Fill a disposable clone with scripts/navigation-cases.py, serve it and open its run list. Then:
// playwright-cli run-code "$(cat scripts/verdict-trail-navigation.js)"
// Every link and button is activated from the keyboard. It saves nothing.
async (page) => {
  const failures = [];
  const home = new URL("/", page.url()).href;
  const path = () => page.url().slice(home.length - 1);
  const check = (ok, label) => { if (!ok) failures.push(label); };
  const enter = target => target.press("Enter");
  // Safari reaches links with Option + Tab.
  const webkit = page.context().browser()?.browserType().name() === "webkit";
  const tab = () => page.keyboard.press(webkit ? "Alt+Tab" : "Tab");

  const jump = (to, place) => page.locator(`a.jump[data-jump=${to}][data-place=${place}]`);
  const row = key => page.locator(`a.run[href="/runs/${key}"]`);
  const criterion = index => page.locator("a.criterion").nth(index);
  const title = page.locator("main h1");
  const decision = page.locator("#human-decision");
  const criteria = page.locator("#criteria");
  const selected = page.locator("#selected-criterion");
  const search = page.locator("input[type=search]");
  const reason = page.locator("#decision-reason");
  const next = page.locator(".pages button").nth(1);

  // The element has focus, keeps it and is inside the window.
  const focused = async (target, label) => {
    const holds = () => target.evaluate(element => {
      const box = element.getBoundingClientRect();
      return element === document.activeElement && box.bottom > 0 && box.top < innerHeight;
    }, null, { timeout: 3000 }).catch(() => false);
    for (let attempt = 0; attempt < 60; attempt++) {
      if (await holds()) {
        await page.waitForTimeout(60);
        if (await holds()) return;
      }
      await page.waitForTimeout(50);
    }
    const actual = await page.evaluate(() => document.activeElement.outerHTML.slice(0, 90));
    failures.push(`${label}: focus is on ${actual} at ${path()}`);
  };
  const goToPage = async number => {
    for (let current = 2; current <= number; current++) {
      await enter(next);
      await page.getByText(`Page ${current} of`).waitFor();
    }
  };
  const openRow = async target => {
    await enter(target);
    await page.locator(".meta").waitFor();
  };

  // 19b, 20f. The list.
  await page.locator("a.run").first().waitFor();
  await page.locator("summary").press("Space");
  const open = async label => check(await page.locator("details[open] li").count() === 13, label);
  await open("Space opens the unreadable files");
  await search.focus();
  await search.pressSequentially("production");
  await page.waitForFunction(() => !/of 69/.test(document.querySelector(".total").innerText));
  await focused(search, "Typing keeps focus in the search");
  await open("Typing closed the unreadable files");
  await search.fill("no run has this");
  await enter(page.locator(".clear"));
  await focused(search, "Clear filters");
  await enter(page.locator(".filter").nth(1));
  await page.locator(".filter[aria-pressed=true]", { hasText: "Blocked" }).waitFor();
  await open("Filtering closed the unreadable files");
  await focused(page.locator(".filter").nth(1), "Filtering keeps focus on the filter");
  await goToPage(4);
  await focused(page.locator("a.run").first(), "A page change focuses the first row");
  await open("Paging closed the unreadable files");
  check(path() === "/", "The list changed the address");

  // Jumps, chained, and back over each one.
  const key = (await page.locator("a.run").nth(4).getAttribute("href")).slice("/runs/".length);
  await openRow(row(key));
  await focused(title, "Open run");
  check(path() === `/runs/${key}` && await selected.count() === 0, "Opening a run selects nothing");
  await tab();
  await focused(jump("human-decision", "title"), "First stop after the title");
  await tab();
  await focused(jump("criteria", "title"), "Second stop after the title");
  await enter(jump("human-decision", "title"));
  await focused(decision, "Human decision");
  check(path() === `/runs/${key}#human-decision`, "Address of Human decision");
  await tab();
  await focused(reason, "Tab after Human decision");
  await page.keyboard.type("Draft");
  await enter(jump("criteria", "title"));
  await focused(criteria, "View criteria");
  await tab();
  await focused(criterion(0), "Tab after View criteria");
  await page.goBack();
  await focused(jump("criteria", "title"), "Back over the second jump");
  check(path() === `/runs/${key}#human-decision`, "Address after one Back");
  await page.goBack();
  await focused(jump("human-decision", "title"), "Back over the first jump");
  await page.goForward();
  await focused(decision, "Forward over the first jump");
  await page.goForward();
  await focused(criteria, "Forward over the second jump");

  // Criteria, with the jumps beside them.
  await enter(criterion(0));
  await focused(selected, "Choose a criterion");
  check(path() === `/runs/${key}?criterion=AC-01`, "Address of a criterion");
  check(await reason.inputValue() === "Draft", "The draft survives a criterion");
  await enter(jump("human-decision", "criterion"));
  await focused(decision, "Human decision beside a criterion");
  check(path() === `/runs/${key}?criterion=AC-01#human-decision`, "Address keeps the criterion");
  await enter(jump("criteria", "criterion"));
  await focused(criteria, "View criteria beside a criterion");
  await enter(criterion(1));
  await focused(selected, "Choose another criterion");
  await page.goBack();
  await focused(criteria, "Back over a criterion, to a section");
  await page.goBack();
  await focused(jump("criteria", "criterion"), "Back to the link beside the criterion");
  await page.goBack();
  await focused(jump("human-decision", "criterion"), "Back to the first link beside the criterion");
  await page.goBack();
  await focused(criteria, "Back over the first criterion");
  await page.goBack();
  await focused(jump("criteria", "title"), "Back to the link after the title");
  await page.goBack();
  await focused(jump("human-decision", "title"), "Back to the first link");
  check(await reason.inputValue() === "Draft", "The draft survives Back");

  await enter(criterion(0));
  await focused(selected, "Choose a criterion again");
  await page.goBack();
  await focused(title, "Back over a criterion, to the run");
  await page.goForward();
  await focused(selected, "Forward to the criterion");
  await enter(criterion(0));
  await focused(selected, "Choose the open criterion");
  await enter(criterion(1));
  await page.waitForURL(/AC-02$/);
  await focused(selected, "Another criterion");
  await page.goBack();
  await focused(selected, "Back over a criterion, to a criterion");

  // Two steps before the first one is drawn.
  await enter(jump("criteria", "criterion"));
  await focused(criteria, "Before two quick steps");
  await enter(criterion(2));
  await focused(selected, "Before two quick steps, criterion");
  await page.evaluate(() => { history.back(); setTimeout(() => history.back(), 30); });
  await focused(jump("criteria", "criterion"), "Two quick steps back");

  // 23e and reloading.
  await enter(page.locator(".refresh"));
  await page.waitForTimeout(700);
  await focused(page.locator(".refresh"), "Refresh keeps focus");
  await enter(jump("human-decision", "criterion"));
  await focused(decision, "Before reloading");
  await page.reload();
  await focused(decision, "Reload with a section");
  await page.goBack();
  await focused(jump("human-decision", "criterion"), "Back after reloading");

  // 23b. Row 41 through a comparison, All runs and the logo.
  await page.goto(home);
  await page.locator("a.run").first().waitFor();
  await focused(title, "The list with nothing to return to");
  await goToPage(4);
  const row41 = (await page.locator("a.run").nth(4).getAttribute("href")).slice("/runs/".length);
  await openRow(row(row41));
  await enter(jump("criteria", "title"));
  await focused(criteria, "Row 41, criteria");
  await enter(page.getByRole("link", { name: "Compare", exact: true }));
  await page.locator("a.choice").first().waitFor();
  await focused(title, "Choose a run");

  // Comparison 11, 13 and 15. The search is before the choices, and the pages after them.
  const choice = page.locator("a.choice");
  const pages = page.locator(".pages");
  check(await choice.count() === 12, "Twelve choices");
  await tab();
  await focused(page.locator("a.back"), "All runs before the search");
  await tab();
  await focused(search, "The search before the choices");
  await tab();
  await focused(choice.first(), "The choices after the search");
  await choice.last().focus();
  await tab();
  await focused(next, "The pages after the choices");
  await enter(next);
  await pages.getByText("Page 2 of 6").waitFor();
  await focused(choice.first(), "First choice after Next");
  await enter(pages.locator("button").first());
  await pages.getByText("Page 1 of 6").waitFor();
  await focused(choice.first(), "First choice after Previous");
  await search.fill("nothing like this");
  await enter(page.locator(".clear"));
  await focused(search, "Clear search");
  await pages.getByText("Page 1 of 6").waitFor();
  await enter(next);
  await pages.getByText("Page 2 of 6").waitFor();
  await enter(choice.first());
  await page.locator(".swap").waitFor();
  await focused(title, "Comparison");
  await enter(page.locator(".swap"));
  await focused(title, "Swap");
  await page.goBack();
  await focused(title, "Back over Swap");
  await page.goBack();
  await page.getByText("Choose a run").waitFor();
  await focused(title, "Back to the choices");
  await pages.getByText("Page 2 of 6").waitFor();
  await page.goBack();
  await focused(criteria, "Back to the run, at its section");
  await page.goBack();
  await focused(jump("criteria", "title"), "Back to the link of the run");
  await page.goBack();
  await focused(row(row41), "Back to row 41");
  check(await page.getByText("Page 4 of 6").count() === 1, "Page of row 41");
  await openRow(row(row41));
  await enter(page.locator("a.back"));
  await focused(row(row41), "All runs to row 41");
  await openRow(row(row41));
  await enter(page.locator("a.brand"));
  await focused(row(row41), "Logo to row 41");

  // Typed addresses.
  await page.goto(`${home}runs/${row41}?criterion=unknown#criteria`);
  await focused(criteria, "Unknown criterion with a section");
  check(path().endsWith("?criterion=unknown#criteria"), "The typed address changed");
  check(await selected.count() === 0, "An unknown criterion was selected");
  check(!(await jump("criteria", "title").getAttribute("href")).includes("unknown"), "A jump keeps an unknown criterion");
  await enter(jump("human-decision", "title"));
  await focused(decision, "A jump that leaves out an unknown criterion");
  await page.goBack();
  await focused(jump("human-decision", "title"), "Back to an unknown criterion");
  await page.goto(`${home}runs/unknown#criteria`);
  await page.getByText("Run not found").waitFor();
  await focused(title, "Unknown run");

  if (failures.length) throw Error(failures.join("\n"));
}
