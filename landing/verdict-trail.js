const examples = [
  {
    suite: "× Failed",
    criterion: "× Failed",
    verdict: "× Review blocked",
    human: "Approval unavailable",
    value: "Expected 201 · Got 409",
    tone: "fail",
    reason:
      "The API treats 11:00 as an overlap. It rejects the next booking, and the linked test catches the defect.",
  },
  {
    suite: "✓ Passed",
    criterion: "✓ Passed",
    verdict: "✓ Ready for review",
    human: "Waiting for you",
    value: "Expected 201 · Got 201",
    tone: "pass",
    reason:
      "The corrected API accepts the booking. AC-01 has a passing test and all five criteria are ready for human review.",
  },
  {
    suite: "✓ Passed",
    criterion: "! Unverified",
    verdict: "! Review blocked",
    human: "Approval unavailable",
    value: "No linked test",
    tone: "missing",
    reason:
      "The booking succeeded. Without a link to the test, AC-01 stays unverified even though the suite passed.",
  },
];
const notes = [
  [
    "A boundary defect",
    "The API rejects the second booking. Choose Fixed to compare the expected and observed results after the correction.",
  ],
  [
    "All five criteria passed",
    "Now choose Link removed. The test still passes, but the report can no longer establish coverage for AC-01.",
  ],
  [
    "A missing link",
    "Restore the mapping by choosing Fixed. The test report stays the same, but AC-01 now has evidence.",
  ],
];

const selectors = document.querySelectorAll(".switch");
let currentRun;
function showRun(index) {
  if (index === currentRun) return;
  currentRun = index;
  const state = examples[index];
  for (const selector of selectors) {
    selector
      .querySelectorAll("button")
      .forEach((item, i) =>
        item.setAttribute("aria-pressed", String(i === index)),
      );
  }
  document.querySelector("#story").className = state.tone;
  for (const field of ["suite", "criterion", "reason", "verdict", "value"]) {
    document.getElementById(field).textContent = state[field];
  }
  document.querySelector("#inspection").className = state.tone;

  document.querySelectorAll("[data-mirror]").forEach((item) => {
    const value = state[item.dataset.mirror];
    if (item.dataset.mirror === "verdict") {
      const symbol = document.createElement("span");
      symbol.className = "verdict-symbol";
      symbol.setAttribute("aria-hidden", "true");
      symbol.textContent = value[0];
      const label = document.createElement("span");
      label.textContent = value.slice(2);
      const count = document.createElement("span");
      count.className = "verdict-count";
      count.textContent = (index === 1 ? "5/5" : "4/5") + " criteria passed";
      item.replaceChildren(symbol, label, count);
    } else {
      item.textContent = value;
    }
  });
  document.querySelector("#mapping").textContent =
    index === 2 ? "links-missing-ac01.json" : "links.json";
  document.querySelector("#finding").textContent = notes[index][0];
  document.querySelector("#explanation").textContent = notes[index][1];
}

for (const selector of selectors) {
  selector.hidden = false;
  selector.querySelectorAll("button").forEach((button, index) =>
    button.addEventListener("click", () => {
      showRun(index);
      const address = new URL(location.href);
      address.searchParams.set("run", index);
      if (location.protocol !== "file:")
        history.replaceState(null, "", address);
    }),
  );
}
function restoreRun() {
  const scenario = new URL(location.href).searchParams.get("run");
  const index = ["0", "1", "2"].includes(scenario) ? Number(scenario) : 2;
  showRun(index);
}
restoreRun();
window.addEventListener("popstate", restoreRun);
document.querySelector(".caption").hidden = false;
document.querySelector(".patch-controls").hidden = false;
const fixes = document.querySelectorAll(".patch-controls button");
fixes.forEach((button, i) =>
  button.addEventListener("click", () => {
    fixes.forEach((other, j) =>
      other.setAttribute("aria-pressed", String(i === j)),
    );
    const patch =
      i === 0
        ? [
            "BookingTests.cs",
            "− Assert.Equal(201, status);",
            "+ Assert.Equal(409, status);",
            "Ⅱ Pause for human review",
            "The test now accepts a rejected booking. The approved check changed, and the customer still gets a 409.",
          ]
        : [
            "BookingPolicy.cs",
            "− return start <= existingEnd;",
            "+ return start < existingEnd;",
            "✓ Send for independent review",
            "A booking can now start when the previous one ends. The original test still requires 201 and passes unchanged.",
          ];
    document
      .getElementById("patch-result")
      .classList.toggle("unchanged", i === 1);
    ["file-name", "removed", "added", "check-result", "check-detail"].forEach(
      (id, index) => {
        document.getElementById(id).textContent = patch[index];
      },
    );
  }),
);
const copy = document.querySelector("#copy");
copy.hidden = false;
copy.addEventListener("click", async () => {
  const commands = document.querySelector("#commands");
  const message = document.querySelector("#message");
  try {
    await navigator.clipboard.writeText(commands.textContent);
    message.textContent = "Command copied.";
  } catch {
    window.getSelection().selectAllChildren(commands);
    message.textContent = "Command selected. Use your device’s Copy action.";
  }
});
