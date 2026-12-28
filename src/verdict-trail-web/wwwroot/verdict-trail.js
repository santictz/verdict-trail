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
    press = null;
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

  // Refresh or Retry, while it is the last thing that the person used. `handled` is what the button shows when the server has
  // handled this press, and every earlier one that is still on its way.
  let press = null;
  document.addEventListener("click", event => {
    const button = event.target.closest?.(".refresh");
    press = button && { button, handled: Math.max(press?.button === button ? press.handled : 0, Number(button.dataset.handled)) + 1 };
  }, true);

  // A new screen has its own button, so a press on the old one says nothing about it.
  const pressed = () => press?.button.isConnected;

  // A view moves the focus because of what the person used. If that was Refresh, the move is older and the button keeps the focus.
  // The result of a save can also be newer, but not until the server has handled the press.
  const moveFocus = (element, isResult) => {
    const older = pressed() && !(isResult && Number(press.button.dataset.handled) >= press.handled);
    if (!older) element?.focus();
  };
  const focusTitle = () => {
    const title = document.querySelector("h1");
    if (!title || pressed()) return;
    // The title of a screen that is still loading has none.
    title.tabIndex = -1;
    title.focus({ preventScroll: true });
  };

  // An unsent reason lives in this visit, which ends with the tab. The browser asks in its own words.
  addEventListener("beforeunload", event => {
    if (document.querySelector("[data-unsent]")) event.preventDefault();
  });

  // The notice of a lost connection. Blazor decides when to try, and says it with this event and a class.
  const lost = document.getElementById("components-reconnect-modal");
  const again = lost.querySelector("button.stopped");
  const reload = lost.querySelector("button.replaced");
  let connected = true;
  const show = is => {
    connected = is;
    if (is) lost.close();
    else if (!lost.open) lost.showModal();
  };
  // The dashboard is back and does not know this visit. With an unsent reason the browser asks, and the person can stay to copy it,
  // so from here the notice does not cover the page.
  const replace = () => {
    lost.className = "lost components-reconnect-rejected";
    connected = false;
    lost.close();
    lost.show();
    reload.focus();
    location.reload();
  };
  let trying = false;
  const tryAgain = async () => {
    if (trying) return;
    trying = true;
    try {
      // False means that the dashboard answered and does not know this visit. Without an answer it throws, and nothing changes.
      if (await Blazor.reconnect()) return;
      if (await Blazor.resumeCircuit()) show(true);
      else replace();
    } catch { /* The notice still says it. */ } finally { trying = false; }
  };
  lost.addEventListener("components-reconnect-state-changed", ({ detail: { state } }) => {
    if (state === "rejected") return replace();
    show(state === "hide");
    if (state === "failed") again.focus();
  });
  // Esc would leave a page that does nothing and does not say why. A browser lets a page refuse it once, not twice.
  lost.addEventListener("cancel", event => event.preventDefault());
  lost.addEventListener("close", () => { if (!connected) show(false); });
  document.addEventListener("visibilitychange", () => {
    if (document.visibilityState === "visible" && lost.classList.contains("components-reconnect-failed")) tryAgain();
  });
  again.addEventListener("click", tryAgain);
  reload.addEventListener("click", () => location.reload());

  window.verdictTrail = { arrive: () => { if (!pressed()) arrive(); }, recover, moveFocus, focusTitle };
})();
