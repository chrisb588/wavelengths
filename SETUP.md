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

The app uses SQLite. Apply the migrations to create `backend/app.db`:

```bash
cd backend
dotnet ef database update
```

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

## Notes

- The SQLite database file (`*.db`) and the generated `site.css` are git-ignored.
  Re-run steps 4 and 6 after a fresh clone.
- To swap to PostgreSQL later, change the provider in `Program.cs` and the
  connection string in `appsettings.json`; the rest of the data layer is
  unchanged.
