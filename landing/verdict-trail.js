const examples = [
  {
    suite: "× Failed",
    criterion: "× Failed",
    verdict: "× Review blocked",
    value: "Expected 201 · Got 409",
    tone: "fail",
    reason:
      "The API treats 11:00 as an overlap. It rejects the next booking, and the linked test catches the defect.",
  },
  {
    suite: "✓ Passed",
    criterion: "✓ Passed",
    verdict: "✓ Ready for review",
    value: "Expected 201 · Got 201",
    tone: "pass",
    reason:
      "The corrected API accepts the booking. AC-01 has a passing test and all five criteria are ready for human review.",
  },
  {
    suite: "✓ Passed",
    criterion: "! Unverified",
    verdict: "! Review blocked",
    value: "No linked test",
    tone: "missing",
    reason:
      "The booking succeeded. Without a link to the test, AC-01 stays unverified even though the suite passed.",
  },
];
const controls = document.querySelector(".switch");
const buttons = controls.querySelectorAll("button");
controls.hidden = false;
buttons.forEach((button, index) =>
  button.addEventListener("click", () => {
    const example = examples[index];
    buttons.forEach((item) =>
      item.setAttribute("aria-pressed", String(item === button)),
    );
    document.querySelector("#story").className = example.tone;
    for (const field of ["suite", "criterion", "reason", "verdict", "value"]) {
      document.getElementById(field).textContent = example[field];
    }
  }),
);

const copy = document.querySelector("#copy");
copy.hidden = false;
copy.addEventListener("click", async () => {
  const commands = document.querySelector("#commands");
  const message = document.querySelector("#message");
  try {
    await navigator.clipboard.writeText(commands.textContent);
    message.textContent = "Commands copied.";
  } catch {
    window.getSelection().selectAllChildren(commands);
    message.textContent = "Commands selected. Use your device’s Copy action.";
  }
});
