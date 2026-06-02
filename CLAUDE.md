# Wavelengths — Project Guide

Open-source web app where people chat about music in forums and share song
snippets. See `FEATURES.md` for MVP scope and `USECASE.md` for use cases.
See `AUDIT.md` for the running log of what's built and what remains — read it to
catch up, and update it via the `audit-changes` skill after any change.

## Tech stack

- **Backend:** ASP.NET Core 10 MVC (C#)
- **Frontend:** Razor views (server-rendered HTML) styled with Tailwind CSS v4
- **Database:** EF Core 10 + SQLite (swappable to PostgreSQL)
- **Auth:** ASP.NET Core Identity + Spotify OAuth (`AspNet.Security.OAuth.Spotify`)
- **Real-time:** SignalR (built into ASP.NET Core)

## Architecture

**Feature-first MVC.** Code is grouped by feature, not by technical layer.

- `backend/Features/<Feature>/` — each feature owns its controller, views, and
  view models together (e.g. `Features/Home/HomeController.cs` +
  `Features/Home/Views/Index.cshtml`).
- `backend/Core/` — shared, cross-cutting code:
  - `Core/Data/` — `AppDbContext` and EF Core migrations
  - `Core/Identity/` — `ApplicationUser`
  - `Core/Infrastructure/` — `FeatureViewLocationExpander` (makes Razor find
    views inside feature folders)
  - `Core/Models/` — shared view models (e.g. `ErrorViewModel`)
  - `Core/Services/` — shared services (Spotify client, etc.)
- `backend/Views/` — only truly shared Razor files: `_Layout`, `_ViewImports`,
  `_ViewStart`, and `Shared/`.
- `frontend/` — Tailwind build pipeline only. `src/input.css` scans the backend
  `.cshtml` files and compiles to `backend/wwwroot/css/site.css`.

### Adding a new feature

1. Create `backend/Features/<Name>/<Name>Controller.cs` in namespace
   `Wavelengths.Features.<Name>`.
2. Put its views in `backend/Features/<Name>/Views/<Action>.cshtml`.
3. Add any entities as `DbSet`s on `AppDbContext`, then create a migration.

The view location expander resolves views from the controller's namespace, so
keeping the namespace and folder name in sync is what makes views resolve.

## Common commands

```bash
# Run (from backend/)
dotnet run                      # or: dotnet watch

# Tailwind (from frontend/)
npm run build:css               # one-off build
npm run watch:css               # rebuild on change

# Database (from backend/)
dotnet ef migrations add <Name> -o Core/Data/Migrations
dotnet ef database update
```

## Conventions

- Match existing file style; views are Tailwind-only (no Bootstrap — it was
  removed from the scaffold).
- Spotify OAuth is registered in `Program.cs` only when credentials are present,
  so the app runs without secrets during local dev.
- See `SETUP.md` for first-time setup (tools, secrets, database).

## Git

- **Never run `git push` unless the user explicitly asks.**
