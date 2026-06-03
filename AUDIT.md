# Wavelengths — Project Audit

> Running record of what has been built, what changed, and what remains.
> Maintained via the `audit-changes` skill. Read this first to catch up.

**Last updated:** 2026-06-03

## Status at a glance

| Feature area              | Status      | Notes                                                   |
|---------------------------|-------------|---------------------------------------------------------|
| Accounts & Authentication | Done        | UC-01 sign in, UC-02 sign out, basic profile            |
| Chat Forums               | Done        | UC-03–05, UC-14, UC-16–19; all use cases tested         |
| Joining Forums            | Done        | UC-14 browse/filter, UC-15 join request + approval     |
| Inviting People           | Done        | UC-06 invite link, UC-07 join via invite, UC-08 members |
| Sharing Music in Chat     | Done        | UC-09 search, UC-10 post song, UC-11 embedded player   |
| Profiles                  | Done        | UC-12 own profile, UC-13 other user full Spotify data   |

## Completed

_Reverse-chronological. Newest entries at the top of each feature area._

### Chat Forums — backfill unit tests for UC-03, UC-17, ChatHub.SendMessage

**Unit tests for forum create, delete, and text messaging** _(2026-06-03)_

- **What:** Added unit tests covering the three previously untested Chat Forums paths.
  UC-03 (create forum): GET returns view with genres; POST with valid data creates the
  forum and owner `ForumMember`, attaches `ForumGenre` rows, and redirects to Show;
  validation rejects empty name, missing capacity, and capacity > 50.
  UC-17 (delete forum): owner with no other members deletes and redirects to Index;
  blocked when other members are present; non-owner gets Forbid; missing forum returns NotFound.
  UC-05 / `ChatHub.SendMessage`: saves `Message` with correct fields; broadcasts
  `ReceiveMessage` to the forum SignalR group; empty/whitespace content is dropped;
  non-members cannot send.
- **Use cases:** UC-03, UC-05 (SendMessage), UC-17.
- **Key files:**
  `tests/Wavelengths.Tests/Features/Forums/ForumCreateDeleteTests.cs` (new — 10 tests),
  `tests/Wavelengths.Tests/Features/Forums/ChatHubSendMessageTests.cs` (new — 4 tests).
- **Tests:** 14 new tests; all 131 pass.

---

### Sharing Music in Chat

**In-chat song search, post song, embedded Spotify player** _(2026-06-03)_

- **What:** Users can now find and share songs directly in the forum chat.
  A music-note button (♫) next to the message input opens a song search panel.
  Typing in the panel hits `GET /Forums/SearchSongs?q=&forumId=` which calls
  `SpotifyService.SearchTracksAsync` with the current user's stored Spotify token
  and returns up to 5 matching tracks as JSON (UC-09). Clicking a result invokes
  `ChatHub.SendSong` via SignalR, which saves a `Message` (Type = Song) + a linked
  `SharedSong` row to the DB and broadcasts a `ReceiveSong` event to all forum
  members (UC-10). Song messages render as a flame-glow card showing album art,
  track name, artist, and an embedded `open.spotify.com/embed/track/{id}` iframe
  (compact 80 px player). An "Open in Spotify" fallback link is always shown for
  cases where embedding is restricted (UC-11). Both server-side rendering (page load)
  and real-time rendering (SignalR) use the same card layout.
- **Use cases:** UC-09 (song search), UC-10 (post song), UC-11 (play snippet).
- **Key files:**
  `backend/Features/Forums/ForumEntities.cs` (`SharedSong` entity, `Message.Song` nav),
  `backend/Core/Data/AppDbContext.cs` (`SharedSongs` DbSet, one-to-one Fluent config),
  `backend/Core/Data/Migrations/20260603091404_AddSharedSong.cs`,
  `backend/Core/Services/SpotifyService.cs` (`SearchTracksAsync`, `SpotifySearchTrack` record),
  `backend/Features/Forums/ForumViewModels.cs` (`SharedSongViewModel`, `MessageViewModel.Song`),
  `backend/Features/Forums/ForumsController.cs` (`SearchSongs`, updated `Show`),
  `backend/Features/Forums/ChatHub.cs` (`SendSong`),
  `backend/Features/Forums/Views/Show.cshtml` (song card rendering, search panel, `ReceiveSong` JS handler).
- **Tests:** 16 new tests in `MusicSharingTests.cs` covering all four categories for
  UC-09, UC-10, UC-11 (expected behavior, exceptions, errors, alternative flows).
  All 114 tests pass.

---

### Profiles — full Spotify data on other users' profiles

**Other-user profile now shows currently playing, top artists, top tracks** _(2026-06-03)_

- **What:** `GET /Profiles/Show/{id}` previously displayed only avatar and name because the
  Spotify private endpoints (`me/top/artists`, `me/top/tracks`, `me/player/currently-playing`)
  require the token owner's credentials. The controller now retrieves the **target user's**
  stored Spotify access token from the Identity store and calls all three endpoints in
  parallel. The rendered `Show` view now matches `Index.cshtml` — Now Playing, Top Artists,
  and Top Tracks — with a `SpotifyUnavailable` fallback when no token is stored.
- **Use cases:** UC-13 (view another user's profile — now fully implemented).
- **Key files:** `backend/Features/Profiles/ProfilesController.cs` (`Show`),
  `backend/Features/Profiles/Views/Show.cshtml`.
- **Tests:** Updated 2 tests in `ProfilesControllerTests.cs` to mock the target user's token
  instead of the current user's token, and to stub the additional Spotify calls. All 98 tests
  pass.
- **Commits:** `6346d0e`.

---

### Chat Forums — persistent system messages in chat

**Forum events (join, leave, remove, edit) now persist as system messages in the chat** _(2026-06-03)_

- **What:** Added `MessageType.System = 2` to the `MessageType` enum (no migration needed —
  SQLite stores the integer). When a member joins (via invite or approved request), leaves,
  is removed, or the forum details are edited, the controller saves a `System` message to the
  DB using the acting user's ID as `SenderId`, then broadcasts a `SystemMessage` SignalR
  event. The chat view renders system messages as centred pill labels
  (`<p class="rounded-full bg-ink-800 px-3 py-1 text-xs text-ink-400">`) inline between
  regular messages — matching the Facebook Messenger / iMessage event style. Real-time
  clients receive the same pill via the new `connection.on("SystemMessage", …)` handler.
- **Why:** Forum membership changes and edits previously only surfaced as transient toasts;
  there was no persistent record of events in the chat timeline.
- **Key files:** `backend/Features/Forums/ForumEntities.cs` (`MessageType.System`),
  `backend/Features/Forums/ForumViewModels.cs` (`MessageViewModel.Type`),
  `backend/Features/Forums/ForumsController.cs` (`BroadcastSystemMessageAsync`,
  `JoinPost`, `ApproveRequest`, `RemoveMember`, `LeaveForum`, `Edit POST`),
  `backend/Features/Forums/Views/Show.cshtml` (system message Razor branch + JS handler).
- **Tests:** No new test file; existing 98 tests pass unchanged.
- **Commits:** `6346d0e`.

---

### Chat Forums — real-time forum events, leave forum, removed-member redirect

**Real-time forum events in chat UI, UC-19 leave forum, removed-member redirect fix** _(2026-06-02)_

- **What:** Three related improvements to the forum/chat experience.
  1. *Removed-member redirect* — `Show` no longer returns `Forbid()` (which caused a 404)
     when a non-member navigates to a forum. It now redirects to the My Forums page with a
     `TempData["Error"]` message. Additionally, when the owner removes a member who is
     currently viewing the chat, a `MemberRemoved` SignalR event is broadcast to the group;
     the removed user's client shows a full-screen overlay ("You've been removed") and
     auto-redirects to `/Forums` after 5 seconds.
  2. *Real-time forum events in chat UI* — The chat page now handles four new SignalR
     events pushed from the server: `ForumUpdated` (triggered by a successful Edit POST —
     updates the forum name, description, member count, max capacity, and genre tags in the
     header live), `MemberJoined` (triggered by a successful invite join or approved join
     request), `MemberLeft` (triggered by a voluntary leave), and `MemberRemoved`
     (triggered by an owner removal). Non-affected clients see a brief toast notification;
     the removed user sees the overlay. DOM elements that change live have stable `id`
     attributes.
  3. *Leave forum (UC-19)* — Non-owner members can now leave a forum via
     `POST /Forums/LeaveForum/{id}` (confirmed with a browser `confirm()` dialog). Owner
     cannot leave (redirected with error). On success the user is redirected to My Forums
     with a `TempData["Success"]` message (teal banner). My Forums now displays both
     success and error banners.
- **Use cases:** UC-04 (non-member redirect), UC-05 (real-time events), UC-16 (forum-edit
  broadcast), UC-18 (removal broadcast + client-side redirect), UC-19 (leave forum).
- **Key files:** `backend/Features/Forums/ForumsController.cs` (`Show`, `Edit` POST,
  `JoinPost`, `ApproveRequest`, `RemoveMember`, new `LeaveForum`),
  `backend/Features/Forums/Views/Show.cshtml` (removed overlay, toast container, 4 new
  SignalR event handlers, Leave button, element IDs for live updates),
  `backend/Features/Forums/Views/Index.cshtml` (success banner),
  `USECASE.md` (UC-19 added).
- **Tests:** 16 new tests across `ForumLeaveTests.cs` and `ForumSignalRBroadcastTests.cs`;
  updated `ForumsControllerTests.cs` and `ForumsJoinInviteTests.cs` to pass `IHubContext`
  and fix the stale `Show_WhenUserIsNotMember_ReturnsForbid` assertion. All 66 forum
  tests pass (98 total).
- **Commits:** `a4d8a2b`.

---

### Chat Forums & Inviting People — fixes and enhancements

**UI fixes, remove-member, all-forums browse, messenger chat** _(2026-06-02)_

- **What:** Fixed multiple bugs found in manual testing: Edit/Delete button misalignment in
  MyForums cards and the forum header (changed delete `<form>` to `inline-flex items-center`);
  Edit-form Cancel now navigates back via `history.back()` instead of hard-linking to Show;
  member profile links in the Members list now pass `UserName` (Spotify ID) rather than the
  Identity GUID so `ProfilesController.Show` resolves correctly; member name hover changed to
  `teal-400` for better contrast. Added `POST /Forums/RemoveMember` (UC-18) so owners can
  remove non-owner members from the Members page. Browse now returns all forums — unjoinable
  forums first, already-joined forums dimmed at the bottom (still clickable to Show). Chat
  messages reworked into a Messenger/Instagram layout: own messages right-aligned in a teal
  bubble, others' messages left-aligned with sender name above; messages scroll-bounded to
  60 vh; `ChatHub` now includes `senderId` in the broadcast so the client can distinguish own
  vs. others' messages. No-push rule added to `CLAUDE.md`.
- **Why:** Manual testing revealed broken profile links, visual misalignment, missing member
  removal, confusing browse UX, and a flat chat layout that lacked visual sender distinction.
- **Use cases:** UC-18 (remove member); UC-14 browse UX improvement; UC-05 chat layout.
- **Key files:** `backend/Features/Forums/ForumsController.cs` (`RemoveMember`, `Browse`,
  `Show`, `Members`), `backend/Features/Forums/ChatHub.cs`,
  `backend/Features/Forums/ForumViewModels.cs`,
  `backend/Features/Forums/Views/Show.cshtml`,
  `backend/Features/Forums/Views/Browse.cshtml`,
  `backend/Features/Forums/Views/Members.cshtml`,
  `backend/Features/Forums/Views/Edit.cshtml`,
  `FEATURES.md`, `USECASE.md`, `CLAUDE.md`.
- **Tests:** Updated `Browse_WhenCalled` to reflect all-forums behavior; 82/82 pass.
- **Commits:** `b8e1667`.

---

### Joining Forums & Inviting People

**Joining, browse/filter, invite links, and member list** _(2026-06-02)_

- **What:** `GET /Forums/Browse?name=&genreId=` filters joinable forums by name
  (contains) and/or genre. Users send a join request via `POST /Forums/RequestJoin/{id}`;
  the forum owner reviews requests at `GET /Forums/PendingRequests/{id}` and approves or
  declines each one — approval adds a `ForumMember` row and marks the request `Approved`.
  Any forum member can view the shareable invite link at `GET /Forums/Invite/{id}` (link
  is auto-created on first access); the owner can regenerate it. `GET /Forums/Join/{code}`
  shows a confirmation page; `POST /Forums/Join/{code}` validates the code and capacity
  then adds the user as a member. `GET /Forums/Members/{id}` lists all members (owner
  first) for any forum member. Show page now surfaces Members, Invite, and Requests links
  inline; My Forums cards show a pending-count badge for owners.
- **Use cases:** UC-14 (browse + filter), UC-15 (request, approve, decline), UC-06
  (invite link), UC-07 (join via invite), UC-08 (member list).
- **Key files:** `backend/Features/Forums/ForumsController.cs`,
  `backend/Features/Forums/ForumEntities.cs` (`Invite`, `JoinRequest`, `JoinRequestStatus`),
  `backend/Core/Data/AppDbContext.cs`,
  `backend/Core/Data/Migrations/20260602141010_AddInvitesAndJoinRequests.cs`,
  `backend/Features/Forums/Views/Browse.cshtml`,
  `backend/Features/Forums/Views/Members.cshtml` (new),
  `backend/Features/Forums/Views/Invite.cshtml` (new),
  `backend/Features/Forums/Views/PendingRequests.cshtml` (new),
  `backend/Features/Forums/Views/Join.cshtml` (new),
  `backend/Features/Forums/Views/JoinResult.cshtml` (new).
- **Tests:** 31 new tests in `ForumsJoinInviteTests.cs` covering all four categories
  for UC-14, UC-15, UC-06, UC-07, UC-08; full suite 82/82.
- **Commits:** `b0320bc`.

---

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
- [x] Chat Forums
  - [x] Create forum (name, description, max capacity up to 50, genre tags) — UC-03
  - [x] Open forum & view messages — UC-04
  - [x] Real-time messaging via SignalR — UC-05
  - [x] Edit forum (name, description, capacity, genres) — UC-16
  - [x] Delete forum (owner only, sole member) — UC-17
  - [x] Browse/filter forums by name or genre — UC-14
  - [x] Remove member from forum — UC-18
  - [x] Leave forum (non-owner) — UC-19
  - [x] Real-time forum-change events in chat UI (ForumUpdated, MemberJoined, MemberLeft, MemberRemoved) — UC-05/UC-16/UC-07/UC-18
- [x] Joining Forums
  - [x] Request to join a forum — UC-15
- [x] Inviting People
  - [x] Shareable invite link/code — UC-06
  - [x] Join via invite link — UC-07
  - [x] View member list — UC-08
- [x] Sharing Music in Chat — in-chat song search (UC-09), post song (UC-10), embedded Spotify player (UC-11)
- [x] Profiles — own profile (now-playing, top artists, top tracks), other user profile (full Spotify data via stored token)

## Known gaps & follow-ups

- Spotify app is in **Development mode** on the dashboard — only allowlisted
  Spotify accounts (added under Settings → User Management) can sign in until the
  app is moved to production.
- Dev OAuth callback redirect URIs in the Spotify dashboard must stay in sync
  with the ports in `launchSettings.json`.
- **Stored tokens required for all Spotify profile data** — users signed in before
  `368f207` must sign out and back in before any profile page (own or other user)
  can fetch live Spotify data. Viewing another user's profile also requires that
  the target user has a stored token (i.e., has signed in at least once since
  token persistence was added).
- ~~Chat Forums lacked unit tests for UC-03/17 and ChatHub.SendMessage — resolved 2026-06-03.~~
- Invite links never expire by default (`ExpiresAt = null`); expiry UI is not exposed.
  If time-limited invites are needed, that's a future enhancement.
