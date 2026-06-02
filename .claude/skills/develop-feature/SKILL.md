---
name: develop-feature
description: Use when implementing, building, or developing a feature from FEATURES.md or a use case (e.g. "build the forums feature", "implement Spotify login", "add the join-request flow"). Enforces reading USECASE.md and ERD.md first, follows the feature-first MVC architecture, and delegates to focused convention skills (REST/API, UI styling, commit messages) when available.
---

# Develop a Feature

A guided workflow for adding a feature to Wavelengths. Follow the steps in order.
Do not skip the context-gathering steps — they exist so features stay consistent
with the agreed design.

## Step 1 — Load the design context (required, do this first)

Before writing any code, read these files in the project root:

1. **`USECASE.md`** — find the use case(s) for the feature being built. Note the
   **actors, main flow, and exceptions**. The exceptions are requirements, not
   edge cases to skip (e.g. capacity limits, expired invites, empty input).
2. **`ERD.md`** — find the tables and relationships this feature touches. Note
   the **attributes, keys, unique constraints, and delete rules**. Respect what
   is *not* stored (Spotify data is fetched live, not persisted).
3. **`CLAUDE.md`** — re-check the architecture and conventions if unsure.

Briefly restate, to the user, which use case(s) and tables this feature maps to
before implementing. This confirms scope.

## Step 2 — Invoke relevant convention skills

Review the currently available skills and invoke any that apply to this feature.
These are maintained separately so each stays focused. If one does not exist yet,
continue without it.

- **API / REST conventions** — only if the feature adds JSON/HTTP endpoints
  (e.g. song search, async fetch calls). This project is server-rendered MVC, so
  most controllers return Views, not JSON — apply this only to true API actions.
- **UI / styling conventions** (`style-ui`) — when creating or editing Razor
  views. Keep views Tailwind-only (no Bootstrap).
- **Test conventions** (`test-feature`) — defines how the feature's tests are
  written. The test-generating subagent in Step 6 reads it; you don't apply it
  directly.
- **Commit message guide** (`commit-message`) — when committing the finished work.

## Step 3 — Plan the implementation

Map the feature onto the feature-first MVC structure:

- New code goes in `backend/Features/<Name>/` under namespace
  `Wavelengths.Features.<Name>` (the view location expander relies on this).
- Controller + view models + `Views/` live together in that folder.
- Shared/cross-cutting code goes in `backend/Core/`.
- New entities become `DbSet`s on `AppDbContext` (`Core/Data/`), matching the
  schema in `ERD.md`, including constraints and delete rules via the Fluent API
  in `OnModelCreating`.

## Step 4 — Implement

- Cover the main flow **and** the exceptions from the use case.
- Reuse existing types and services (e.g. `ApplicationUser`, `AppDbContext`)
  rather than duplicating them.
- Match the style of surrounding code.

## Step 5 — Database changes (if entities changed)

From `backend/`:

```bash
dotnet ef migrations add <DescriptiveName> -o Core/Data/Migrations
dotnet ef database update
```

## Step 6 — Generate tests (delegate to a subagent)

Tests are the **main verification** that the feature meets its use case. Do not
hand-write them inline — **delegate test generation to a subagent** so it builds
the full set independently from the implementation.

First make sure the code compiles: `cd backend && dotnet build`. If views
changed, rebuild CSS: `cd frontend && npm run build:css`.

Then spawn a subagent (the `Agent` tool, `general-purpose`) with a prompt that:

- Tells it to follow the **`test-feature`** skill exactly.
- Names the feature and the **use case ID(s)** from `USECASE.md` it must cover.
- Requires unit tests covering all four categories: **expected behavior
  (every main flow), exceptions (every exception bullet), errors (dependency
  failures), and alternative behavior** — plus any constraint/delete-rule cases
  implied by `ERD.md`.
- Requires it to place tests under
  `tests/Wavelengths.Tests/Features/<Feature>/` and to **return a summary list
  of the test cases it created**, grouped by use case and category.

When the subagent returns, **relay its summary list of test cases** to the user.

## Step 7 — Run the tests and fix until green (loop)

Run the tests the subagent produced:

```bash
dotnet test --filter "FullyQualifiedName~<Feature>"
```

- **All pass →** verification succeeds; go to Step 8.
- **Any test fails →** delegate the fix to a **debugging subagent** (`Agent`
  tool). Give it the failing test name(s), the assertion/exception output, and
  the relevant source + test files. Instruct it to find the root cause and fix
  it — correcting the **implementation** when the behavior is wrong, or the
  **test** only if the test misread the use case. It must not weaken or delete a
  test to force a pass.

After the debugging subagent returns, **re-run the tests**. Repeat this loop
(run → delegate debugging on failure → re-run). **Only stop when every generated
test passes.** Do not report the feature as done while any test is failing.

## Step 8 — Wrap up

- Report what was verified: the passing test count and the summary list of cases.
- Optionally run the app (`dotnet run`) for a quick manual sanity check of the
  main flow.
- If committing, use the `commit-message` skill.
- Note any deviation from `USECASE.md` / `ERD.md`, and update those docs if the
  design genuinely changed.
