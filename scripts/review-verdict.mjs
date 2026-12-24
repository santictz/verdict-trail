// Contract in specs/agent-workflow/review-verdict.md. Today nothing checks the verdict.
export const readVerdict = () => null;
export const isAccepted = () => false;
export const decide = () => ({ state: "success", description: "Not checked" });
