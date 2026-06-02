# Wavelengths — Project Audit

> Running record of what has been built, what changed, and what remains.
> Maintained via the `audit-changes` skill. Read this first to catch up.

**Last updated:** 2026-06-02

## Status at a glance

| Feature area              | Status      | Notes                                         |
|---------------------------|-------------|-----------------------------------------------|
| Accounts & Authentication | Done        | UC-01 sign in, UC-02 sign out, basic profile  |
| Chat Forums               | Not started |                                               |
| Joining Forums            | Not started |                                               |
| Inviting People           | Not started |                                               |
| Sharing Music in Chat     | Not started |                                               |
| Profiles                  | Not started |                                               |

## Completed

_Reverse-chronological. Newest entries at the top of each feature area._

### Accounts & Authentication

**Spotify OAuth fixes — redirect URI & one-time authorization** _(2026-06-02)_

- **What:** Switched the dev bind address from `localhost` to `127.0.0.1` so the
  generated OAuth callback matches the redirect URIs registered in the Spotify
  dashboard. Made Spotify's `show_dialog` prompt opt-in: normal sign-ins skip the
  authorization screen, while the "Try again" link on the access-denied page
  passes `showDialog=true` so a user can switch accounts after a failure.
- **Why:** Spotify no longer accepts `localhost` redirect URIs, and a cached
  Spotify session for a blocked account was silently re-triggering access denied
  with no way to pick another account.
- **Use cases:** UC-01.
- **Key files:** `backend/Properties/launchSettings.json`, `backend/Program.cs`
  (`OnRedirectToAuthorizationEndpoint` event), `backend/Features/Auth/AuthController.cs`
  (`Login(showDialog)`), `backend/Features/Auth/Views/AccessDenied.cshtml`.
- **Tests:** Added `Login_WithShowDialog_SetsShowDialogItemOnProperties`; full
  auth suite green (13 tests).
- **Commits:** `1ec30c4` (test addition still uncommitted at time of writing).

**Sign in with Spotify & sign out** _(2026-06-02)_

- **What:** Spotify OAuth sign-in via ASP.NET Core Identity. First-time sign-in
  creates an `ApplicationUser` (display name, email, Spotify ID) and persists the
  external login; returning users have their profile refreshed and are signed in.
  Sign-out clears the session. Failures route to an `AccessDenied` view.
- **Use cases:** UC-01 (sign in), UC-02 (sign out).
- **Key files:** `backend/Features/Auth/AuthController.cs`,
  `backend/Features/Auth/Views/AccessDenied.cshtml`, `backend/Program.cs`
  (Identity + Spotify auth registration), `backend/Core/Identity/ApplicationUser.cs`.
- **Tests:** `tests/Wavelengths.Tests/Features/Auth/AuthControllerTests.cs`
  covering first-time sign-in, returning user, return-url redirect, null/create/
  add-login failures, access denied, and sign out.
- **Commits:** `03d44bb`.

## Remaining / TODO

_Seeded from FEATURES.md; tick items as they ship._

- [x] Accounts & Authentication — sign in, basic profile storage, sign out
- [ ] Chat Forums — create forum (name, description, max capacity, genre tags),
      open forum & view messages, real-time messaging via SignalR
- [ ] Joining Forums — browse by name/genre, request to join
- [ ] Inviting People — shareable invite link/code, join via link, member list
- [ ] Sharing Music in Chat — in-chat song search, post song to thread, embedded
      Spotify player playback
- [ ] Profiles — own & others' profiles, now-playing, top artists, top tracks

## Known gaps & follow-ups

- Spotify app is in **Development mode** on the dashboard — only allowlisted
  Spotify accounts (added under Settings → User Management) can sign in until the
  app is moved to production.
- Dev OAuth callback is pinned to `127.0.0.1:5256` / `127.0.0.1:7281`; the Spotify
  dashboard redirect URIs must stay in sync with `launchSettings.json`.
- Test addition for `show_dialog` is not yet committed.
