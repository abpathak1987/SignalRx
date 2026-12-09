# Status

Last updated: 8 December 2026. Keep this short and current: move finished work up, delete what no longer matters.

## Built

| Area | What works |
| --- | --- |
| Login | Entry page for each client address, email and password, single sign-on (OpenID Connect), log out |
| Accounts | By invitation only; members and admins; the first admin of a client is invited with a command |
| Navigation | Left panel with all sections and dropdowns, collapsible, admin sections hidden from members |
| Organizations > Users | See members, invite, copy the link, cancel an invitation |
| Elements > Lists | Overview with search, type tabs, sorting, column picker, delete. A page to create or edit a list: name, type, description, and a grid of values to type or paste from a spreadsheet |
| Elements > Powered lists | The same pages as Lists, with their own separate records |
| Elements > Patterns | Overview with search, sorting, delete. A page to create or edit a pattern from constants, variables, automatic numbers, dates and random characters, with a preview. **Nothing makes codes from them yet**: that comes with submissions |
| Elements > Field sets | Overview with search, sorting, column picker, the lists each set uses, delete. A page to build a field set from fields of eight types, with search, a type filter, reordering, and a side panel to add or edit a field. A list or pattern that a field set uses cannot be deleted, and the Lists overview shows where each list is used |
| Indeo, the assistant | "Ask Indeo" at the top of every page, for admins. Answers questions about lists, powered lists, patterns and field sets, and fills in a new one or changes on its page for the admin to check and save. Needs an API key: see the README. Tried with the real Claude API for each kind; the automated tests use a scripted stand-in |
| API | Swagger UI at http://localhost:5049/swagger, in Development only |

Every other link in the panel opens a "not built yet" page.

## Next

The order is our reading of how the sections depend on each other.

1. Templates. Then let a pattern's variable refer to a field, instead of only having a name.
2. Integrations, and importing fields from them into a field set
3. Submissions and Datasets. With this the core loop is complete: choose a template, enter data, fix errors, get the result. Add `qa/tests/core-loop.spec.ts`.
4. Dashboard, which needs real submissions to measure

## Decisions

- Page by page from captures, without the kit's six spec docs so far. `/kit-spec` remains an option for steps 1 to 3 together; `specs/` does not exist yet.
- Each client has its own web address and one shared workspace. Clients are set up in configuration, not in the database.
- Single sign-on users also need an invitation, unless the client has `AnyoneCanJoin`.
- Powered lists work exactly like lists and share their code (`ListKind`), but not their records or names. There was no capture of them.
- A list's name is unique in its workspace and section, and its type cannot be changed after the first save.
- A list's values are saved as a whole. If someone else saved the list in the meantime, the save is refused instead of overwriting theirs.
- Values are at most 200 characters, in at most 1,000 rows and 10 columns. No row may repeat another, ignoring case.
- A pattern has 1 to 20 elements, and its name is unique in its workspace. Like a list, it is saved as a whole and never overwrites someone else's change.
- In dependent and drill-down lists, leaving a value in the last column adds the next column. Unused columns at the end are not saved, unless they were given a name.
- A field set's fields are saved as a whole, like a list's values. Field names are unique within the set, and a concatenation refers to other fields by name: renaming a field on the page renames it there too.
- A field that uses a list with several columns takes its values from one of them. A dependent or drill-down list therefore needs one field per level.
- A list or pattern that a field set uses cannot be deleted. Remove it from the field set first.

- Indeo only drafts. It has no way to save or delete, and its drafts go through the same checks as a save. It never overwrites what someone typed while it was working.
- Indeo is off unless a client has `HasIndeo`, because what people ask and the lists and patterns it reads go to Anthropic. Each client can ask 100 questions in 24 hours.
- Every question is recorded with its answer, who asked and the tokens used (`IndeoRequests`). The conversation itself is only in the browser, and ends with a reload or log out.
- If Claude's safety check declines a question, another Claude model may answer it (`Fallbacks` in `IndeoAgent`).

## Questions for the product owner

- What can be set for each type of field? The capture shows only name, description, required and type. Now: a format for dates, a list (and its column) for lists, a value for constants, start and digits for auto numbers, a pattern for autofill, and the fields and delimiter for a concatenation. Text and number have no settings, such as a maximum length or range.
- Is "Autofill" a code from a pattern? That is a guess. It could also mean a value copied from somewhere else.
- What does "Import" on the field set page import from? It is left out until integrations exist.
- How long should the questions to Indeo be kept, and who may read them? Now they stay, and no page shows them.
- May clients' lists and patterns go to Anthropic under their contracts? Settle this before switching Indeo on for a real client.
- Do the list types mean what the create form says? Dropdown: one set of values. Dependent: the values depend on another field. Drill-down: values in levels. These are guesses from the names.
- Are a list's columns right? Now a dropdown has exactly one; the other types have 2 to 10, one for each level, and each row is one allowed combination. Captures of a filled list of each type would settle it.
- What is in "Settings" and in the "…" menu on the list page? Settings now has only the description, and the menu is left out.
- What makes a powered list different from a list? Now nothing does, apart from being kept separately.
- What can be set for each element of a pattern? The capture shows no settings. Now: text for a constant, a name for a variable, start and minimum digits for a number, one of 7 formats for a date, length and kind of characters for a random part.
- What do a pattern's two checkboxes mean? Now "unlocked" means that people may change the code in their submission, and "require uniqueness" that a code is used only once across all templates. Both are saved, and take effect when submissions exist.
- Does an automatic number count for each pattern or each template, and what does changing its start do once codes exist?
- Are 1,000 rows enough for the longest list?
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

- A list with 1,000 rows and 10 columns takes the browser about 4 seconds to draw.
- Indeo cannot add or rename columns of an existing list.
- The demo data has no lists, patterns or field sets yet.
- The "Templates" and "Integrations" columns show "–" until those pages exist.
- Browser tests leave test users in the made-up client Contoso Health.
