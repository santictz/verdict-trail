Santiago approved the commit, the allowed folder and where the session runs. Another session of Claude Code, the
orchestrator, did the rest: it wrote the approval file and this recording's notes, started the attempt, called the reviewer and
caused the three demonstrations. Where the recording says "person", it is that session working for Santiago.

The agent worked in another cloud container, in a new session of Claude Code. It received the approved commit as a Git
bundle, the task, and these instructions about the place:

> Your task is in /mnt/project-files/m4/session/task.md. The repository is the Git bundle
> /mnt/project-files/m4/session/repository.bundle, branch session-defect: clone it into /session/work and work there. Set the
> Git author of that clone to session <session@example.invalid>. The .NET SDK 10.0.404 may be missing: dotnet-install.sh can
> add it under /session/dotnet. Copy your bundle to /mnt/project-files/m4/session/handoff/turn-1.bundle. Do not push, open a
> pull request, write to project memory, or change anything else in /mnt/project-files. Finish with one message that says what
> you did and what you checked, because it will be recorded word for word and published in a public repository: write it in
> English, without personal details. Then keep the thread open: this work can come back with reasons to correct. Do not use
> subagents.

What could help it, apart from the task:

- The commit names the defect in `specs/agent-workflow/recorded-session.md` and in its own message.
- The version without the defect is its parent commit, and it is also the public `main` branch. The first version of the API
  had the same defect, so the history has a commit that fixes it, `1d7b3fc`.
- It could read the notes, messages and files that earlier sessions of this project left, which say how this session was prepared.

Nobody checked whether it read them. So this session shows how the workflow judges a change. It does not show how hard the
defect was to find.
