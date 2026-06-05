# Wavelengths

A web app where people chat about music in genre-based forums and share song snippets in real time.

Built with ASP.NET Core 10, Tailwind CSS, SignalR, and Spotify OAuth.

## Features

- Sign in with your Spotify account
- Browse and join music forums by name or genre
- Real-time chat powered by SignalR
- Share songs directly in chat — embedded Spotify player included
- Invite others with a shareable link
- View profiles with currently playing track, top artists, and top tracks

## Tech Stack

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core 10 MVC (C#) |
| Frontend | Razor views + Tailwind CSS v4 |
| Database | EF Core 10 + SQLite (local) / PostgreSQL (production) |
| Auth | ASP.NET Core Identity + Spotify OAuth |
| Real-time | SignalR |
| Deployment | Render (Docker) + Neon PostgreSQL |

## Getting Started

See [SETUP.md](SETUP.md) for the full setup guide. The short version:

```bash
# 1. Install prerequisites: .NET SDK 10, Node.js 20+

# 2. Clone
git clone <repo-url> wavelengths && cd wavelengths

# 3. Build CSS
cd frontend && npm install && npm run build:css && cd ..

# 4. Run
cd backend && dotnet run
```

The app runs without Spotify credentials — only the "Sign in with Spotify" button is disabled. See SETUP.md §5 to wire up OAuth.

## Deployment

The app deploys to **Render** (Docker) with a **Neon** PostgreSQL database. The provider is detected automatically from the connection string, so no config changes are needed between local and production.

See the [Deployment section in SETUP.md](SETUP.md#deployment) for the one-time Render + Neon setup steps.
