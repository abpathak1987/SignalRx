# Signal Rx

A multi-client SaaS product for governing campaign metadata in pharma. The workflow is modelled on a reference product;
the name, look and code are our own.

- `docs/STATUS.md`: what is built, what is next, decisions and open questions. Read it before you start on a feature.
- `README.md`: how to run the app, the demo logins, how to add a client.
- The conventions below apply to all work, with or without the kit.

@.claude/kit/stack.md

## How we work

- The user usually builds one page at a time from captures in `reference/`. Open the capture first. Say what it shows and what you had to guess.
- Captures are photos of a real company's system. Never copy names, data, logos or text from them into the code, tests or docs.
- Build each page fully: database, API, page, tests. If a capture does not show something, build the smallest sensible version or leave it out, and say which.
- Use `.claude/kit/kit.sh` for every build and test. The host has the wrong .NET and Node versions and no browser.
- Follow `elements/lists` in the frontend, and `ListsController` with `ListEndpointTests` in the backend, as the pattern for a new page.

## Before you say that something is done

1. `kit.sh dotnet test` and `kit.sh dotnet format --verify-no-changes`
2. `kit.sh npm test -- --watch=false` and `kit.sh npm run format:check`
3. `kit.sh up`, then `kit.sh qa spec`, which runs every browser test. Plain `kit.sh qa` also insists on a core loop test, which does not exist yet.
4. Look at screenshots of the new page at desktop and phone width. Take them with a temporary test in `qa/tests/`, then delete it.
5. Update `docs/STATUS.md`.

Commit only when the user asks.
