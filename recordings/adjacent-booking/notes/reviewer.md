The reviewer ran once, on Santiago's computer, in an empty folder. This command gave it the packet and nothing else, but
`agy` added text of its own:

    agy --model gemini-4-neon-high --effort high --mode plan --sandbox -p "$(cat packet.md)"

- The shell took the two line feeds at the end of the packet away. Nothing else of it changed.
- What `agy` added: the instructions of its plan mode, and its usual context with the skills and the rules
  of that user. Nobody read that text to see if it said something about this repository.
- The answer came back encoded and with its SHA-256, so it is the one that the program printed.
- `specs/agent-workflow/reviews.md` asks for a reviewer without tools or network. Nothing enforced that here. The log of `agy` has one
  request, one answer and no use of a tool. That log is not in the recording.
