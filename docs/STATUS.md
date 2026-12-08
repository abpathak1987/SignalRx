# Status

Last updated: 8 December 2026. Keep this short and current: move finished work up, delete what no longer matters.

## Built

| Area | What works |
| --- | --- |
| Login | Entry page for each client address, email and password, single sign-on (OpenID Connect), log out |
| Accounts | By invitation only; members and admins; the first admin of a client is invited with a command |
| Navigation | Left panel with all sections and dropdowns, collapsible, admin sections hidden from members |
| Organizations > Users | See members, invite, copy the link, cancel an invitation |
| Elements > Lists | Overview with search, type tabs, sorting, column picker; create, edit, delete. **Lists have no values yet.** |
| API | Swagger UI at http://localhost:5049/swagger, in Development only |

Every other link in the panel opens a "not built yet" page.

## Next

The order is our reading of how the sections depend on each other.

1. **List values.** Waiting for captures: the screen after "+", one opened list of each type, the row menu.
2. Field sets and Patterns
3. Templates
4. Submissions and Datasets. With this the core loop is complete: choose a template, enter data, fix errors, get the result. Add `qa/tests/core-loop.spec.ts`.
5. Dashboard, which needs real submissions to measure

## Decisions

- Page by page from captures, without the kit's six spec docs so far. `/kit-spec` remains an option for steps 1 to 4 together; `specs/` does not exist yet.
- Each client has its own web address and one shared workspace. Clients are set up in configuration, not in the database.
- Single sign-on users also need an invitation, unless the client has `AnyoneCanJoin`.
- A list's name is unique in its workspace, and its type cannot be changed.

## Questions for the product owner

- Do the list types mean what the create form says? Dropdown: one set of values. Dependent: the values depend on another field. Drill-down: values in levels. These are guesses from the names.
- May people at a client with single sign-on choose a password instead? Now they may, so that account survives when the client's IT team disables them.
- Should members see any of the admin sections, such as Elements or Structures? Now they see none.
- Are navy and teal, Arial, and the tagline "Governed campaign metadata for pharma" right? They were chosen from the older project and one capture.

## Known gaps

Before a real client uses it:

- Admins cannot remove a user or change a role, and a session lasts 14 days, or longer while it is used.
- Restarting the API container with a new image logs everyone out, because the keys that protect sessions are not stored.
- Single sign-on has only been tested with the local test provider, not with Entra ID or Okta. SAML is not supported.
- No email is sent: admins copy invitation links, and there is no "forgot password".
- There is no limit on login attempts.

Smaller:

- The "Field sets" and "Templates" columns in Lists show "–" until those pages exist.
- Browser tests leave test users in the made-up client Contoso Health.
