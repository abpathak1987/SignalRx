# Spec templates

Keep the headings and ids. Leave out a section only if it would be empty.

## specs/scope.md

- **Product**: one sentence.
- **Built for**: one kind of user, and the situation they are in.
- **Build level**: MVP. Real data, real auth, one core loop working end to end.
- **Core loop**: one plain sentence, then 4 to 8 numbered steps that each start with the user or the app.
- **The loop works when**: what a person could see in the browser that proves it.
- **Included**: the short list of features the loop needs, including sign up, log in, log out and demo data.
- **Excluded**: `X-01` and so on, grouped by area, one specific thing each.

## specs/reference-brief.md

- **Sources**: each file or page and what it shows. For the user's own idea, say that there is no reference product.
- **What the product does** and for whom, in a paragraph.
- **Concepts**: each main object, its fields, and how it relates to the others. Use the reference's terms, then the name we will use.
- **Screens**: for each, its purpose, layout, controls, columns, states, and source.
- **Rules**: validation, naming, calculation and status changes, with examples from the captures.
- **Keep, change, drop**: what we take from the workflow, what we do differently, what we leave out.
- **Visual direction**: density and layout to aim for. Colours, type and logo come from the brand in `.claude/kit/stack.md`, not from the reference.

Mark every claim **seen** (with its source) or **inferred**.

## specs/prd.md

- **Problem** and **goal**.
- **Requirements**: `R-01` and so on, each testable, each marked core loop or supporting.
- **Business rules**: `BR-01` and so on, each with a worked example of input and exact output, plus an invalid example.
- **Screens**: purpose, content, actions, and the loading, empty and error states.
- **Data**: the objects, their fields, required or not, limits, uniqueness, and states with their allowed changes.
- **Demo data**: the story it tells, with named records, how many, and in which states.

## specs/decisions.md

One table for each kind of entry. Add entries; do not rewrite history. A reversed decision gets a new entry that names the old one.

- **Scope cuts**: `X-` id from the scope, what is cut, why, what the user does without it, when to reconsider.
- **Decisions**: `D-01` and so on, the choice, the alternatives, why.
- **Assumptions**: `A-01` and so on, what we assumed, what it affects, what changes if it is wrong.
- **Changes during the build**: date, what changed, why, who decided. Starts empty.

## specs/user-stories.md

Core loop stories first, in the order of the loop. For each:

- `US-01` and a title, then "As a ..., I want ..., so that ...".
- The requirement ids it covers.
- **Acceptance criteria**: numbered Given / When / Then with concrete values that a browser test can check. Include at least one failure case.

Always include sign up, log in, log out, protected routes, and first use of the demo login.
End with a table that maps each core loop step in the scope to its stories. Every `R-` id is covered by some story.

## specs/api-contract.md

The only interface between backend and frontend. Each is built from it without seeing the other.

- **Conventions**: refer to `.claude/kit/stack.md`, then list only what differs or adds to it.
- **Types**: one TypeScript block with every request, response and enum. Say what may be null and what each limit is.
- **Endpoints**: a table with method, path, purpose, story ids and whether it needs a login. Include the auth endpoints.
- **Details** for each endpoint: parameters with defaults; a full example request and response with realistic values; every error status, when it happens, and its body.
- **State changes**: which calls change which states, and what happens on a repeated or conflicting call.
- **Lists**: sort order, filters, and paging or the fixed maximum.
