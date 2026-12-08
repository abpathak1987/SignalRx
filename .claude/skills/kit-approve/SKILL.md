---
name: kit-approve
description: Record that the user has read and approved the six spec docs, which unlocks /kit-build.
disable-model-invocation: true
allowed-tools: Bash(.claude/kit/kit.sh approve)
---

The user ran this command to say that they have read all six documents in `specs/` and approve them.

1. Run `.claude/kit/kit.sh approve`. If it reports problems, explain each in plain words, offer to fix them, and stop. Do not approve on the user's behalf after a fix; they read the change and run this again.
2. If it succeeds, reply with the core loop, the number of scope cuts, and that `/kit-build` is next.
