The reviewer ran once, on Santiago's computer, in an empty folder, with the packet as its whole prompt:

    agy --model gemini-4-neon-high --effort high --mode plan --sandbox -p "$(cat packet.md)"

- The shell took the two line feeds at the end of the packet away. Nothing else of it changed.
- `agy` added its own text to the prompt: the instructions of its plan mode, and its usual context with the skills and the
  rules of that user. Nobody read that text to see if it said something about this repository.
- The answer came back encoded and with its SHA-256, so it is the one that the program printed.
- The log of `agy` has one request, one answer and no use of a tool.
