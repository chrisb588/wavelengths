# Setup Guide

How to go from a fresh clone to a running Wavelengths app on your machine.

## 1. Prerequisites (install these yourself)

Install these tools before continuing. Versions below are what the project is
built and tested against.

- **.NET SDK 10** — https://dotnet.microsoft.com/download
- **Node.js 20+ and npm** — https://nodejs.org (used only to build Tailwind CSS)
- **git**

Verify they are available:

```bash
dotnet --version   # 10.x
node --version     # 20+
git --version
```

## 2. Clone the repository

```bash
git clone <your-repo-url> wavelengths
cd wavelengths
```

## 3. Restore the .NET local tools

This installs `dotnet-ef` (used for database migrations) from the project's
tool manifest.

```bash
cd backend
dotnet tool restore
cd ..
```

## 4. Build the frontend CSS

Tailwind lives in `frontend/` and compiles into `backend/wwwroot/css/site.css`.

```bash
cd frontend
npm install
npm run build:css
cd ..
```

## 5. Configure Spotify credentials

The app reads Spotify OAuth credentials from .NET user secrets. Until these are
set, the app still runs — only the "Sign in with Spotify" flow is disabled.

1. Create an app at the Spotify Developer Dashboard:
   https://developer.spotify.com/dashboard
2. In its settings, add this Redirect URI:
   `https://localhost:7xxx/signin-spotify`
   (replace `7xxx` with the HTTPS port from `backend/Properties/launchSettings.json`).
3. Copy the Client ID and Client Secret, then store them as user secrets:

```bash
cd backend
dotnet user-secrets init
dotnet user-secrets set "Spotify:ClientId" "<your-client-id>"
dotnet user-secrets set "Spotify:ClientSecret" "<your-client-secret>"
cd ..
```

## 6. Create the database

Locally the app uses SQLite and **creates `backend/app.db` automatically on first
run** (the schema is built from the EF model at startup) — no migration command is
needed. Just run the app in the next step.

> If you have an `app.db` from an older version of the project, delete it first so
> the current schema (including the Data Protection keys table) is created cleanly:
> `rm backend/app.db`.

The migrations under `backend/Core/Data/Migrations/` target **PostgreSQL** and are
applied automatically in production (see [Deployment](#deployment)); they are not
used by local SQLite.

## 7. Run the app

```bash
cd backend
dotnet run
```

Open the `https://localhost:7xxx` URL printed in the console. If the home page
is styled, the Tailwind pipeline is working.

## 8. Run the tests

Automated tests live in `tests/Wavelengths.Tests/` and run on the **.NET SDK**
— no extra tools to install. The stack is deliberately minimal:

- **xUnit** — test framework (runs under `dotnet test`).
- **SQLite in-memory** — data-access tests run against a real SQLite database
  held in memory, so unique constraints and FK delete rules behave like
  production (see `tests/Wavelengths.Tests/Infrastructure/SqliteInMemoryDatabase.cs`).
- **NSubstitute** — mocking for external dependencies (Spotify client, etc.).

Run the full suite from the repository root:

```bash
dotnet test
```

Useful variants:

```bash
dotnet test --filter "FullyQualifiedName~Forums"   # one feature's tests
dotnet watch test --project tests/Wavelengths.Tests # re-run on change
```

Tests are organised feature-first to mirror the source: a feature's tests go in
`tests/Wavelengths.Tests/Features/<Feature>/`. See the `test-feature` skill in
`.claude/skills/` for the conventions and how use cases map to test cases.

## Daily development loop

Run the CSS watcher and the app side by side in two terminals so style changes
rebuild automatically:

```bash
# terminal 1
cd frontend && npm run watch:css

# terminal 2
cd backend && dotnet watch
```

## Deployment

The app deploys to **Render** (Docker web service) with a **Neon** PostgreSQL
database. Local dev stays on SQLite; production uses PostgreSQL — the provider is
chosen at runtime by the `Database:Provider` config key (default SQLite). On
startup the app applies PostgreSQL migrations in production and builds the SQLite
schema locally, so there is no manual database step in either environment.

Repo artifacts: `Dockerfile`, `.dockerignore`, and `render.yaml` (a Render
Blueprint) all live at the repository root.

### One-time steps

1. **Neon database** — sign up at https://neon.tech, create a project, and copy the
   connection string from **Connection Details** with the snippet set to **.NET**
   (use the *pooled* string). It looks like:
   `Host=ep-xxx.region.aws.neon.tech;Database=neondb;Username=neondb_owner;Password=...;SSL Mode=Require;Trust Server Certificate=true`
2. **Render service** — push this repo to GitHub, then in https://render.com choose
   **New → Blueprint** and select the repo (Render reads `render.yaml`). In the
   service's **Environment**, set the secret values:
   - `ConnectionStrings__DefaultConnection` = the Neon .NET connection string
   - `Spotify__ClientId` and `Spotify__ClientSecret` (omit to deploy without Spotify)
3. **Deploy.** On first boot the app runs the PostgreSQL migrations against Neon
   (creating tables, seeding genres, and the Data Protection keys table). The site
   is served at `https://<service-name>.onrender.com`.
4. **Spotify redirect URI** — in the Spotify Developer Dashboard, add
   `https://<service-name>.onrender.com/signin-spotify` to the app's Redirect URIs.

> **Free-tier note:** a free Render web service spins down after ~15 minutes of
> inactivity, so the first request after idle takes ~1 minute (cold start). Render's
> own free PostgreSQL expires after 30 days, which is why the database lives on Neon
> (whose free tier does not expire).

## Notes

- The SQLite database file (`*.db`) and the generated `site.css` are git-ignored.
  Re-run step 4 after a fresh clone; the database is created automatically (step 6).
