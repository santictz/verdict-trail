const examples = [
  {
    tone: "fail",
    suite: ["× Failed", "failed"],
    criterion: ["× Failed", "failed"],
    verdict: ["× Review blocked", "failed"],
    human: ["Approval unavailable", "caution"],
    reason:
      "A valid booking was turned away. The other four requirements passed, but one failure is enough to block the change.",
  },
  {
    tone: "pass",
    suite: ["✓ Passed", "passed"],
    criterion: ["✓ Passed", "passed"],
    verdict: ["✓ Ready for review", "passed"],
    human: ["Waiting for you", "caution"],
    reason:
      "The booking is accepted and all five requirements are proven. Now it is your turn to review.",
  },
  {
    tone: "missing",
    suite: ["✓ Passed", "passed"],
    criterion: ["! Unverified", "caution"],
    verdict: ["! Review blocked", "caution"],
    human: ["Approval unavailable", "caution"],
    reason:
      "Every test passes, but none is linked to this requirement. The other four are proven, but one gap is enough to block the change.",
  },
];
const patches = [
  {
    "file-name": "BookingTests.cs",
    removed: "- Assert.Equal(201, status);",
    added: "+ Assert.Equal(409, status);",
    "check-result": "The bug is still there",
    "check-detail":
      "Everything passes, and the person still cannot book. Read what changed in the tests, or let guard find it.",
  },
  {
    "file-name": "BookingPolicy.cs",
    removed: "- return start <= existingEnd;",
    added: "+ return start < existingEnd;",
    "check-result": "The bug is fixed",
    "check-detail":
      "A booking can now start when the previous one ends. The original test passes, unchanged.",
  },
];
const element = (id) => document.getElementById(id);

// Every text that a place can show is laid out in it, and only one is visible.
// The longest one sets the height, so a change does not move the page.
function reserve(id, texts) {
  const place = element(id);
  place.classList.add("reserved");
  place.replaceChildren(
    ...texts.map((text) => {
      const option = document.createElement("span");
      option.textContent = text;
      return option;
    }),
  );
}
function show(id, index) {
  Array.from(element(id).children).forEach((option, i) =>
    option.classList.toggle("shown", i === index),
  );
}

function press(group, index) {
  group
    .querySelectorAll("button")
    .forEach((button, i) =>
      button.setAttribute("aria-pressed", String(i === index)),
    );
}
function connect(group, choose) {
  group.hidden = false;
  group
    .querySelectorAll("button")
    .forEach((button, index) =>
      button.addEventListener("click", () => choose(index)),
    );
}

const facts = ["suite", "criterion", "verdict", "human"];
for (const fact of facts) {
  reserve(
    fact,
    examples.map((run) => run[fact][0]),
  );
}
reserve(
  "reason",
  examples.map((run) => run.reason),
);

let currentRun;
function showRun(index) {
  if (index === currentRun) return;
  currentRun = index;
  const run = examples[index];
  press(element("runs"), index);
  element("scene").className = "scene " + run.tone;
  element("slots").dataset.run = run.tone;
  for (const fact of facts) {
    element(fact).className = "reserved " + run[fact][1];
    show(fact, index);
  }
  show("reason", index);
}
function restoreRun() {
  const run = new URL(location.href).searchParams.get("run");
  showRun(["0", "1", "2"].includes(run) ? Number(run) : 0);
}
connect(element("runs"), (index) => {
  showRun(index);
  const address = new URL(location.href);
  address.searchParams.set("run", index);
  if (location.protocol !== "file:") history.replaceState(null, "", address);
});
restoreRun();
window.addEventListener("popstate", restoreRun);

const patchPlaces = Object.keys(patches[0]);
for (const id of patchPlaces) {
  reserve(
    id,
    patches.map((patch) => patch[id]),
  );
}
function showPatch(index) {
  press(element("fixes"), index);
  for (const id of patchPlaces) show(id, index);
}
connect(element("fixes"), showPatch);
showPatch(0);

const copy = element("copy");
copy.hidden = false;
copy.addEventListener("click", async () => {
  const commands = element("commands");
  const message = element("message");
  try {
    await navigator.clipboard.writeText(commands.textContent);
    message.textContent = "Command copied.";
  } catch {
    window.getSelection().selectAllChildren(commands);
    message.textContent = "Command selected. Use your device’s Copy action.";
  }
});
