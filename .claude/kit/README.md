# App kit

A product team for Claude Code. You bring an idea or a reference product, the scope and the judgment.
It writes the specs, builds the backend and frontend in parallel, tests the result in a real browser, and opens the running app.

## Before the first run

- Docker is running, Node is on your `PATH`, and `.env` exists (see the repository's `README.md`).
- Open the repository in Claude Code interactively once and accept the trust prompt. The rules that keep each agent in its own folder do not run without it.

## Use it

| Step | You do | You get |
| --- | --- | --- |
| 1 | Put captures of the product in `reference/` (its README says which). Skip this for your own idea. | |
| 2 | `/kit-spec <your idea, or the product and what you want from it>`, then answer the questions | Six docs in `specs/` |
| 3 | Read all six. Edit them or ask for changes. | |
| 4 | `/kit-approve` | The build is unlocked |
| 5 | `/kit-build` | A tested app at http://localhost:4200, with a demo login |

The specs, in reading order. Each feeds the next:

`scope.md` → `reference-brief.md` → `prd.md` → `decisions.md` → `user-stories.md` → `api-contract.md`

Spend most of your review on the core loop and the excludes list in `scope.md`, the worked examples in `prd.md`,
and the assumptions in `decisions.md`. Mistakes there are the expensive ones.

## The team

| Agent | Does | May edit |
| --- | --- | --- |
| `tech-lead` | Tests the contract against the core loop, writes the build brief, settles contract questions | `specs/build-brief.md`, `api-contract.md`, `decisions.md` |
| `backend-engineer` | API, database, demo data, tests | `backend/` |
| `frontend-engineer` | Angular app, tests | `frontend/` |
| `qa-engineer` | Tests the running app and assigns each failure an owner | `qa/tests/` except the shipped files, `specs/qa-report.md` |

## What is enforced

- `/kit-build` stops unless all six docs exist, have no open items, list at least 15 exclusions that are each recorded in `decisions.md`, and are unchanged since you approved them.
- The edit tools refuse files outside an agent's area. This does not cover shell commands, where the agents rely on their instructions.
- The QA run fails if there is no core loop test or any test is skipped. Sign up, log in, log out and protected routes are tested by `qa/tests/auth.spec.ts`, which ships with the kit.

## When something breaks

`/kit-build` sends each failure to its owner, rebuilds and re-runs all the tests, for up to three rounds. If it still fails, it shows you what is left.

- `/kit-build` again resumes an interrupted run.
- `/kit-build qa` skips to testing and fixing what is already built.
- If it says the specs changed, the team amended a doc during the build. Read the change, then run `/kit-approve`.

`.claude/kit/kit.sh` lists the commands that the agents use. You can run them too.

## Change it

Stack rules, auth conventions and the demo login are in `stack.md`; the last two are also used in `qa/tests/`.
To use another stack, change `stack.md`, `compose.yml`, the tool commands in `kit.sh`, and the two engineer agents.
