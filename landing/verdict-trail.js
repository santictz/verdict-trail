const element = (id) => document.getElementById(id);

const runs = [
  {
    tone: "fail",
    verdict: "Review blocked",
    reason: "A valid booking was turned away. The other four requirements passed, but one failure is enough to block the change.",
    status: "Failed",
    observed: "409 slot taken",
    human: "You cannot approve a blocked run.",
  },
  {
    tone: "pass",
    verdict: "Ready for review",
    reason: "The booking is accepted and all five requirements are proven. Now it is your turn to review.",
    status: "Passed",
    observed: "201 booking created",
    human: "Everything is proven. Approving it is still up to you.",
  },
  {
    tone: "none",
    verdict: "Review blocked",
    reason: "Every test passes, but none is linked to this requirement. One gap is enough to block the change.",
    status: "Unverified",
    observed: "Nothing no test is linked",
    human: "You cannot approve a blocked run.",
  },
];
const texts = ["verdict", "reason", "status", "observed", "human"];

// Every text that a place can show is laid out in it, and only one is visible.
// The longest one sets the height, so a change does not move the page.
for (const id of texts) {
  const place = element(id);
  place.classList.add("reserved");
  place.replaceChildren(
    ...runs.map((run) => {
      const option = document.createElement("span");
      option.textContent = run[id];
      if (id === "status") option.className = "st " + run.tone;
      if (id === "observed") {
        const [value, ...meaning] = run[id].split(" ");
        const small = document.createElement("small");
        small.textContent = meaning.join(" ");
        option.replaceChildren(value + " ", small);
      }
      return option;
    }),
  );
}

const buttons = [...element("runs").querySelectorAll("button")];
function showRun(index) {
  buttons.forEach((button, i) => button.setAttribute("aria-pressed", String(i === index)));
  element("app").dataset.run = runs[index].tone;
  for (const id of texts)
    [...element(id).children].forEach((option, i) => option.classList.toggle("shown", i === index));
}
function restoreRun() {
  const run = new URL(location.href).searchParams.get("run");
  showRun(["0", "1", "2"].includes(run) ? Number(run) : 0);
}
element("runs").hidden = false;
buttons.forEach((button, index) =>
  button.addEventListener("click", () => {
    showRun(index);
    const address = new URL(location.href);
    address.searchParams.set("run", index);
    if (location.protocol !== "file:") history.replaceState(null, "", address);
  }),
);
restoreRun();
window.addEventListener("popstate", restoreRun);

for (const copy of document.querySelectorAll(".copy")) {
  copy.hidden = false;
  copy.addEventListener("click", async () => {
    const text = element(copy.dataset.copy);
    const message = element("message");
    try {
      await navigator.clipboard.writeText(text.textContent);
      message.textContent = "Copied.";
      copy.textContent = "Copied";
      setTimeout(() => (copy.textContent = "Copy"), 2000);
    } catch {
      window.getSelection().selectAllChildren(text);
      message.textContent = "Text selected. Use your device’s Copy action.";
    }
  });
}
