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
- **UI / styling conventions** — when creating or editing Razor views. Keep
  views Tailwind-only (no Bootstrap).
- **Commit message guide** — when committing the finished work.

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

## Step 6 — Verify

- `cd backend && dotnet build` — must succeed.
- If views changed, rebuild CSS: `cd frontend && npm run build:css`.
- Run the app (`dotnet run`) and confirm the use case's main flow works, plus at
  least one exception path.
- Report what was verified and how.

## Step 7 — Wrap up

- If committing, use the commit message guide skill (if available).
- Note any deviation from `USECASE.md` / `ERD.md`, and update those docs if the
  design genuinely changed.
