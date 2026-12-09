# Stack and conventions

These hold for every product the kit builds. Specs and code follow them without restating them.

## Where things are

| Path | What | Who changes it |
| --- | --- | --- |
| `specs/` | The six spec docs, the build brief, the QA report | The user and the tech lead (QA report: QA engineer) |
| `backend/` | ASP.NET Core on .NET 11, EF Core 11, SQL Server 2025; Api / Application / Domain / Infrastructure | Backend engineer |
| `frontend/` | Angular 22: standalone components, signals, SCSS, Vitest | Frontend engineer |
| `qa/` | Playwright tests | QA engineer |
| `reference/` | Captures of the reference product. Git-ignored. | The user |

## Commands

The host may not have the right SDKs, so use the script. Run it from the repository root.

```bash
.claude/kit/kit.sh dotnet build
.claude/kit/kit.sh dotnet test           # starts SQL Server, uses its own test database
.claude/kit/kit.sh dotnet format
.claude/kit/kit.sh npm ci
.claude/kit/kit.sh npm run build
.claude/kit/kit.sh npm test -- --watch=false
.claude/kit/kit.sh npm run format
.claude/kit/kit.sh up                    # whole app on http://localhost:4200
.claude/kit/kit.sh logs api
.claude/kit/kit.sh qa                    # all browser tests
.claude/kit/kit.sh qa core-loop          # one file
```

`dotnet` runs in `backend/` and `npm` in `frontend/`, so paths in their arguments start there.
To add a migration, run `dotnet tool restore`, then the `dotnet ef` command in `README.md`, both through the script.

Never run `docker compose down -v` or otherwise delete the database volume. It is the user's data.

## API

- Every path starts with `/api/`. The web server proxies it, so the browser sees one origin and needs no CORS.
- JSON in camelCase. Ids are GUID strings, times are ISO 8601 in UTC, enums are strings.
- Errors are ASP.NET Core problem details. Validation errors are 400 with an `errors` map keyed by camelCase field name.
- 401 not signed in, 404 not found or not yours, 409 conflict with current state.
- Every query is limited to the signed-in user's workspace. Tests prove that one workspace cannot read or change another's data.

## Auth

Email and password, with a session cookie: `HttpOnly`, `SameSite=Lax`, `SecurePolicy=SameAsRequest`.
Hash passwords with ASP.NET Core Identity's `PasswordHasher`. The API answers 401 and never redirects.
No token is stored in the browser.

Signal Rx serves many client companies. A client's address is its slug in front of the base domain, and its settings are in the `Clients` configuration.
Single sign-on uses OpenID Connect with the client's own identity provider. Each client has one workspace, which its people share.
Accounts are by invitation only, with a password or with single sign-on. An admin invites people on `/app/organizations/users`; the link works once, for 7 days.
A client can let everyone its identity provider admits join without one (`AnyoneCanJoin`).
Roles are `member` and `admin`. Protect admin endpoints with `[Authorize(Policy = AdminOnly.Policy)]`.
Single sign-on users are identified by issuer and subject, never by email. Always take the workspace for a request from the session, not from the address.

| Endpoint | Body | Success | Failure |
| --- | --- | --- | --- |
| `POST /api/auth/invitation` | `{ token }` | 200 `{ workspaceName, email, hasSso }` | 404 not valid |
| `POST /api/auth/signup` | `{ token, name, password }` | 201 `User` | 400 validation, 404 invitation not valid, 409 email taken |
| `POST /api/auth/login` | `{ email, password }` | 200 `User` | 401, the same for unknown email and wrong password |
| `POST /api/auth/logout` | none | 204 | |
| `GET /api/auth/client` | | 200 `{ name, logoUrl, hasSso }` for this address | 404 no client here |
| `GET /api/auth/sso` | | redirects to the identity provider, then to `/app` | redirects to `/login?error=sso`, or `?error=invitation` if not invited |
| `POST /api/auth/sso` | form field `token` | the same, accepting an invitation | the same |
| `GET /api/auth/me` | | 200 `User` | 401 |
| `GET /api/people` | | 200 `{ members, invitations }` | 403 not an admin |
| `POST /api/people/invitations` | `{ email, role }` | 201 with the `token` for the link `/invite#token` | 400, 403, 409 already a member |
| `DELETE /api/people/invitations/{id}` | | 204 | 403, 404 |

Indeo, the assistant, is for admins of clients with `HasIndeo`:

| Endpoint | Body | Success | Failure |
| --- | --- | --- | --- |
| `GET /api/indeo` | | 200 `{ isEnabled, isConnected }` | 403 not an admin |
| `POST /api/indeo` | `{ question, earlier, openList, openPattern, openFieldSet }` | 200 `{ answer, isNew, list, pattern, fieldSet }`, with at most one draft | 400, 403, 404 not enabled, 429 daily limit, 503 with the reason in `title` |

It only drafts; the user saves on the normal page. Never give it a tool that saves or deletes.
Every page under Elements works with it. For a new one, add a class of tools like `PatternTools` in the backend, and register the page with `frontend/src/app/indeo/indeo.ts` as `PatternEditor` does.
The automated tests use a stand-in for Claude, so after changing Indeo's tools, ask it one real question: the API refuses tool schemas that are too complex together, which only it can tell.

`User` is `{ id, name, email, role, workspaceId, workspaceName, workspaceIconUrl }`.

The shipped browser tests in `qa/tests/auth.spec.ts` and `qa/tests/sso.spec.ts` depend on these routes and `data-testid` values:

| Route | `data-testid` |
| --- | --- |
| `/invite#token` | `signup-sso`, `signup-name`, `signup-password`, `signup-submit`, `signup-error`, `invite-invalid` |
| `/login`, the choice of how to log in | `login-sso`, `login-sso-error`, `login-not-invited`, `login-signalrx` |
| `/login/email` | `login-email`, `login-password`, `login-submit`, `login-error` |
| `/app` and everything below it, signed in only | `app-shell` on the layout; `logout`, always visible and not inside a menu; `side-nav`, `nav-toggle`, and `nav-<id>` for each item and `nav-<id>-<link id>` for each link in a dropdown |
| `/app/organizations/users`, admins only | `invite-email`, `invite-role`, `invite-submit`, `invite-error`, `invite-link`, `invite-revoke`, `invitations`, `members` |

Test ids for inputs go on the native `<input>`. Error elements exist only while there is an error.
Signing up or logging in leads to `/app` or a page below it. Logging out, or opening `/app` while signed out, leads to `/login`.
`/` redirects to `/app`.

## Brand

`frontend/src/styles.scss` holds the product's colours, type, shapes and shared styles, and `frontend/src/app/shared/logo.ts` its logo.
They always win over the reference product: take layout and workflow from the captures, never their colours, fonts or logo.
Pages use the shared variables and classes instead of their own values. Only the user changes the brand.

## Frontend structure

The navigation panel is defined in `frontend/src/app/shell/nav-items.ts`. Each section of it has a folder in `frontend/src/app` with its own lazy-loaded `<section>.routes.ts`, and a folder for each page inside.
Pages that are not built yet use `notBuilt` there; replace that route when you build one.
`shared/` has what pages have in common: page header, breadcrumbs, dialog, popover, column picker, form errors, unsaved changes, and for overview pages `overview.ts` and `overview.scss` with sort headers, timestamps and the delete dialog. `elements/patterns` and `elements/lists` show how to use them.

## Demo data

- Seeded at startup in Development only, after migrations. Safe to run repeatedly: it never duplicates or overwrites.
- Demo login: `demo@example.com` / `Demo-Passw0rd!`, an admin of Northwind Pharma. the login page offers it when `GET /api/demo` returns it, which is in Development only.
- `admin@contoso.example` has the same password. Browser tests create their users and records at Contoso Health, so put demo data in Northwind Pharma only.
- Realistic: believable names, varied states, dates relative to now, enough rows that lists and filters look used.
  Include a few records in an error or unfinished state, so the core loop has something to act on.

## MVP level

Real: database, auth, validation, workspace isolation, the core loop end to end, loading, empty and error states.
Not expected: scale, admin consoles, integrations, billing, email delivery, more roles than the core loop needs.
Never fake something in scope. No mocked responses, hard-coded results or buttons that do nothing.
