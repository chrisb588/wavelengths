# Wavelengths — Project Audit

> Running record of what has been built, what changed, and what remains.
> Maintained via the `audit-changes` skill. Read this first to catch up.

**Last updated:** 2026-06-02

## Status at a glance

| Feature area              | Status      | Notes                                                   |
|---------------------------|-------------|---------------------------------------------------------|
| Accounts & Authentication | Done        | UC-01 sign in, UC-02 sign out, basic profile            |
| Chat Forums               | In progress | UC-03–05, UC-16, UC-17 done; genre/name filter (UC-14) pending |
| Joining Forums            | In progress | Browse UI done; join request (UC-15) not yet implemented |
| Inviting People           | Not started |                                                         |
| Sharing Music in Chat     | Not started |                                                         |
| Profiles                  | Done        | UC-12 own profile, UC-13 other user profile             |

## Completed

_Reverse-chronological. Newest entries at the top of each feature area._

### Chat Forums

**Browse/My-Forums split, edit, delete, and visual fixes** _(2026-06-02)_

- **What:** Split the single forums list into two views — `GET /Forums` ("My Forums",
  joined/owned by the current user) and `GET /Forums/Browse` (forums the user has not yet
  joined, with a disabled "Request to join" placeholder). Header nav updated to "My Forums"
  for authenticated users. Forum owners can now edit name, description, max capacity, and
  genre tags via `GET/POST /Forums/Edit/{id}`, and delete a forum via `POST /Forums/Delete/{id}`
  (blocked if other members remain). Max capacity capped at 50; genre tag `ring-1` border
  clipping fixed by adding `p-0.5` to the flex-wrap container. "Browse forums" CTAs on the
  home page now route correctly.
- **Why:** Manual testing revealed broken CTA links (`#`), a missing owner-management
  surface, the genre-tag ring shadow being clipped, and no ceiling on forum size.
- **Use cases:** UC-14 (partial — browse page; search/filter still pending), UC-16
  (edit forum), UC-17 (delete forum).
- **Key files:** `backend/Features/Forums/ForumsController.cs`,
  `backend/Features/Forums/ForumViewModels.cs`,
  `backend/Features/Forums/Views/Index.cshtml` (My Forums),
  `backend/Features/Forums/Views/Browse.cshtml` (new),
  `backend/Features/Forums/Views/Edit.cshtml` (new),
  `backend/Features/Forums/Views/Show.cshtml`,
  `backend/Views/Shared/_Layout.cshtml`,
  `backend/Features/Home/Views/Index.cshtml`,
  `FEATURES.md`, `USECASE.md`.
- **Tests:** None added (controller-level flows; existing suite unaffected).
- **Commits:** `2ec0c2d`.

---

**Real-time messaging via SignalR** _(2026-06-02)_

- **What:** Users can send and receive messages in a forum chat in real time. The `ChatHub`
  joins each connected client to a SignalR group per forum. Submitting the message form
  invokes `SendMessage` on the hub; the hub persists to the DB and broadcasts via
  `ReceiveMessage` to all group members. Connection loss and reconnection are surfaced
  to the user.
- **Use cases:** UC-05.
- **Key files:** `backend/Features/Forums/ChatHub.cs`,
  `backend/Features/Forums/Views/Show.cshtml` (SignalR client JS), `backend/Program.cs`
  (hub endpoint registration).
- **Tests:** None (SignalR integration; manual verification).
- **Commits:** `9e90fa1`.

---

**Forum detail view with message history** _(2026-06-02)_

- **What:** `GET /Forums/Show/{id}` loads a forum (members + messages) and renders the
  full message thread. Access is restricted to members — non-members receive 403.
- **Use cases:** UC-04.
- **Key files:** `backend/Features/Forums/ForumsController.cs` (`Show`),
  `backend/Features/Forums/ForumViewModels.cs` (`ForumDetailViewModel`, `MessageViewModel`),
  `backend/Features/Forums/Views/Show.cshtml`.
- **Tests:** None.
- **Commits:** `b17c686`.

---

**Forum creation and listing** _(2026-06-02)_

- **What:** `GET /Forums` lists all forums with member counts and genre tags. `GET/POST
  /Forums/Create` validates and persists a new forum (name, description, max capacity, genre
  tags) and adds the creator as an `Owner` member. Genres are seeded (Pop, Rock, Hip-Hop,
  etc.) via `AppDbContext.OnModelCreating`.
- **Use cases:** UC-03.
- **Key files:** `backend/Features/Forums/ForumsController.cs`,
  `backend/Features/Forums/ForumViewModels.cs`, `backend/Features/Forums/ForumEntities.cs`,
  `backend/Core/Data/AppDbContext.cs`, `backend/Features/Forums/Views/Create.cshtml`.
- **Tests:** None.
- **Commits:** `e97f879`.

---

### Profiles

**View own and other user profiles** _(2026-06-02)_

- **What:** `GET /Profiles` shows the signed-in user's currently-playing track,
  top 5 artists, and top 5 tracks fetched live from Spotify. `GET /Profiles/Show/{id}`
  shows another user's public profile (display name, avatar); top tracks/artists
  are unavailable without their token. `NotFound` view shown when the user doesn't
  exist. Display name in the nav now links to the profile page.
- **Why:** Spotify top-items and currently-playing are private API endpoints — only
  the token owner can call them, so another user's profile is always limited info
  (UC-13 exception: "The other user shares nothing").
- **Use cases:** UC-12 (own profile), UC-13 (other user's profile).
- **Key files:** `backend/Core/Services/SpotifyService.cs` (`ISpotifyService`),
  `backend/Features/Profiles/ProfilesController.cs`,
  `backend/Features/Auth/AuthController.cs` (token persistence via `SaveTokensAsync`),
  `backend/Program.cs` (`AddHttpClient<ISpotifyService, SpotifyService>`).
- **Tests:** 19 tests in `ProfilesControllerTests.cs` covering all four categories
  for both use cases; full suite 32/32.
- **Commits:** `368f207`.

---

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
- **Commits:** `1ec30c4` (fix), `3c6f73c` (`show_dialog` test).

---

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
- [ ] Chat Forums
  - [x] Create forum (name, description, max capacity up to 50, genre tags) — UC-03
  - [x] Open forum & view messages — UC-04
  - [x] Real-time messaging via SignalR — UC-05
  - [x] Edit forum (name, description, capacity, genres) — UC-16
  - [x] Delete forum (owner only, sole member) — UC-17
  - [ ] Browse/filter forums by name or genre — UC-14 (browse page done; search/filter not yet)
- [ ] Joining Forums
  - [ ] Request to join a forum — UC-15 (Browse UI exists; backend not implemented)
- [ ] Inviting People — shareable invite link/code, join via link, member list (UC-06, UC-07, UC-08)
- [ ] Sharing Music in Chat — in-chat song search, post song, embedded Spotify player (UC-09, UC-10, UC-11)
- [x] Profiles — own profile (now-playing, top artists, top tracks), other user profile (limited: avatar only)

## Known gaps & follow-ups

- Spotify app is in **Development mode** on the dashboard — only allowlisted
  Spotify accounts (added under Settings → User Management) can sign in until the
  app is moved to production.
- Dev OAuth callback redirect URIs in the Spotify dashboard must stay in sync
  with the ports in `launchSettings.json`.
- **Existing sessions won't have a stored access token** — users signed in before
  `368f207` must sign out and back in before their profile page can fetch live
  Spotify data.
- Chat Forums has no automated tests — the controller logic (create, edit, delete,
  membership checks) is untested; consider adding unit tests before the feature is
  marked Done.
- Browse page (UC-14) shows joinable forums but has no name/genre filter yet.
- "Request to join" button on Browse is a disabled placeholder; UC-15 backend not implemented.
