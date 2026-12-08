---
name: kit-build
description: Build the approved specs with the agent team. Tech lead brief, backend and frontend in parallel, browser QA, fixes and re-runs, then a running app.
argument-hint: "[qa, to skip to testing and fixing what is already built]"
disable-model-invocation: true
---

# Build the app

Argument: $ARGUMENTS

The user's command authorizes the whole run, including starting the subagents below. Coordinate the team and keep going to a
tested, running app. Leave application code and tests to the agents; you own only what none of them do, such as
`docker-compose.yml` and `README.md`.

Post a short line to the user when each phase starts and ends. Do not commit or push unless the user asks.

## 1. Gate

Run `.claude/kit/kit.sh ready`. If it fails, tell the user what to do and stop. Never approve the specs yourself.

Run `docker info` and check that `.env` exists, without printing it. If either is missing, say how to fix it and stop.

Then pick the starting point. With the argument `qa`, go to phase 4. If `specs/build-brief.md` exists, an earlier run was
interrupted or finished: use `git status`, the brief and `specs/qa-report.md` to find what is left, tell the user where you are
resuming, and do not rebuild what works.

## 2. Brief

Start `tech-lead` to write the build brief. If it returns blocking questions, put them to the user, send the answers back, and
wait for the final brief. Tell the user about any contract changes it made.

## 3. Build in parallel

Record the contract's state with `sha256sum specs/api-contract.md`. Then start `backend-engineer` and `frontend-engineer` in the
same message, so that they run at the same time. Tell each to build its side of `specs/build-brief.md`.

When both have finished:

- Check that the contract's hash is unchanged.
- If either reported a contract problem, have `tech-lead` settle it, then send the result to both engineers.
- If either left something unfinished or a check failing, send it back before you go on.

## 4. Run

Run `.claude/kit/kit.sh up`. If it fails, send the output to the engineer whose side broke and try again. After three failed
attempts, stop and show the user the error.

## 5. Test, fix, re-run

Start `qa-engineer` on the running app, with the round number. Then, while the verdict is FAIL:

1. Show the user the open failures: id, what is broken, owner.
2. Send `contract` failures to `tech-lead` first. Then send each engineer the failures it owns, with the path to `specs/qa-report.md`. Run both at the same time if both have work.
3. Run `kit.sh up` again, then have `qa-engineer` re-run everything as the next round.

Stop after three fix rounds, or sooner if the same failure comes back twice with the same cause. Then tell the user what still
fails, what was tried, and what you recommend. Never get to a pass by cutting scope or weakening a test.

Continue the same agents between rounds with SendMessage if you can, since they know the code. Otherwise start new ones.

## 6. Hand over

Run `.claude/kit/kit.sh qa` yourself. Its exit code is the verdict, whatever the agents reported.

If it passes:

- Update `README.md` with what the product is and the demo login.
- Check that everything cut or changed during the build is in `specs/decisions.md`.
- Run `.claude/kit/kit.sh open`.

Tell the user:

- whether QA passed, with the test counts, and the state of sign up, log in, log out, protected routes and the core loop;
- the address, the demo login, and the core loop as steps they can try now;
- cuts or contract changes made during the build that they have not approved, and any minor issues still open;
- that nothing is committed.
