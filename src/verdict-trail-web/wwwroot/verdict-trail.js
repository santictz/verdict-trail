// Focus for steps inside one path and query: section links, and Back or Forward over them. Also asks before an unsent reason is lost.
// Blazor scrolls on those steps, moves no focus and tells C# only about some of them.
// Any other step is a Blazor navigation: the components move the focus, and RunBrowser calls arrive().
// See "URL and focus" in specs/dashboard/run-review.md.
(() => {
  const address = () => location.pathname + location.search;
  const save = values => history.replaceState({ ...history.state, ...values }, "");
  const visible = element => element !== null && element.getClientRects().length > 0;

  // The restored scroll would arrive after the focus and could leave it outside the window.
  history.scrollRestoration = "manual";

  let page = address();
  let step = history.state?.step ?? 0;
  let returning = null; // The section link that left this entry, while Back is what brought us here.
  save({ step });

  // Gives a new history entry the next number, so a later step has a direction.
  const settle = () => {
    if (history.state?.step === undefined) save({ step: step + 1 });
    step = history.state.step;
    page = address();
  };

  const usedLink = ({ jump, place }) => {
    const links = [...document.querySelectorAll(`a[data-jump="${jump}"]`)].filter(visible);
    return links.find(link => link.dataset.place === place) ?? links[0];
  };

  const focus = (element, block) => {
    element.focus({ preventScroll: true });
    element.scrollIntoView({ block });
  };

  const arrive = () => {
    const link = returning && usedLink(returning);
    if (link) return focus(link, "center");
    const section = ["#human-decision", "#criteria"].includes(location.hash) ? document.querySelector(location.hash) : null;
    const target = [section, document.getElementById("selected-criterion"), document.querySelector("h1")].find(visible);
    if (target) focus(target, target === section ? "start" : "nearest");
  };

  // Capture runs before Blazor adds the new entry, so the link is saved in the entry that it leaves.
  document.addEventListener("click", event => {
    const link = event.target.closest?.("a[href]");
    if (!link || event.button || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    const { jump, place } = link.dataset;
    save({ left: jump ? { jump, place } : undefined });
    returning = null;
    const before = page;
    setTimeout(() => {
      settle();
      if (page === before) arrive();
    });
  }, true);

  // This script loads before Blazor, so it hears each step first and can keep Blazor out of its own.
  addEventListener("popstate", event => {
    const [before, from] = [page, step];
    settle();
    const inside = page === before;
    // Another query of the same run counts too: the links leave out an unknown criterion.
    const sameRun = page.split("?")[0] === before.split("?")[0];
    returning = sameRun && step < from ? history.state.left ?? null : null;
    if (!inside) return;
    event.stopImmediatePropagation();
    // The browser can focus the section after this event.
    requestAnimationFrame(() => setTimeout(arrive));
  }, true);

  // A result can remove what had the focus. Anything else that has it keeps it.
  const recover = () => {
    const active = document.activeElement;
    if (active !== document.body && visible(active)) return;
    const title = document.querySelector("h1");
    if (title) focus(title, "nearest");
  };

  // The last press of Refresh or Retry, and how many the server had handled by then.
  let press = null;
  document.addEventListener("click", event => {
    const button = event.target.closest?.(".refresh");
    if (button) press = { button, handled: button.dataset.handled };
  }, true);

  // Until the server handles the last press, a move of the focus that arrives was sent before it, and the button keeps the focus.
  // A new screen has a new button.
  const overtaken = () => press?.button.isConnected && press.handled === press.button.dataset.handled;
  const moveFocus = element => { if (!overtaken()) element?.focus(); };
  const focusTitle = () => {
    const title = document.querySelector("h1");
    if (!title || overtaken()) return;
    // The title of a screen that is still loading has none.
    title.tabIndex = -1;
    title.focus({ preventScroll: true });
  };

  // An unsent reason lives in this visit, which ends with the tab. The browser asks in its own words.
  addEventListener("beforeunload", event => {
    if (document.querySelector("[data-unsent]")) event.preventDefault();
  });

  window.verdictTrail = { arrive: () => { if (!overtaken()) arrive(); }, recover, moveFocus, focusTitle };
})();
