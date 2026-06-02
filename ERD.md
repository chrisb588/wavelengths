# Wavelengths — Database Design (ERD)

This document describes the planned database schema for the MVP, derived from
`FEATURES.md` and `USECASE.md`. The database is EF Core 10 + SQLite (swappable
to PostgreSQL).

## Conventions

- **App tables** use an integer auto-increment primary key named `Id`.
- **Identity tables** are provided by ASP.NET Core Identity. The central user
  table (`AspNetUsers`) is mapped by `ApplicationUser` and uses a **string**
  (GUID) primary key. Foreign keys that point to a user are therefore strings.
- Timestamps are stored in UTC.
- Enum columns are stored as integers.

## What is NOT stored

Profile data that comes from Spotify is fetched **live via the Spotify Web API**
at view time, not persisted:

- Currently-playing track
- Top artists and top tracks
- (Listening hours is out of MVP scope entirely.)

Only a stable `SpotifyId` is stored on the user so we can make those API calls.

---

## Entity-Relationship Diagram

```mermaid
erDiagram
    User ||--o{ Forum : owns
    User ||--o{ ForumMember : "joins via"
    Forum ||--o{ ForumMember : has
    Forum ||--o{ Invite : has
    Forum ||--o{ JoinRequest : receives
    User ||--o{ JoinRequest : makes
    Forum }o--o{ Genre : "tagged with"
    Forum ||--o{ ForumGenre : has
    Genre ||--o{ ForumGenre : has
    Forum ||--o{ Message : contains
    User ||--o{ Message : sends
    Message ||--o| SharedSong : "may include"

    User {
        string Id PK
        string UserName
        string Email
        string DisplayName
        string SpotifyId
    }
    Forum {
        int Id PK
        string Name
        string Description
        int MaxCapacity
        string OwnerId FK
        datetime CreatedAt
    }
    ForumMember {
        int Id PK
        int ForumId FK
        string UserId FK
        int Role
        datetime JoinedAt
    }
    Invite {
        int Id PK
        int ForumId FK
        string Code
        datetime ExpiresAt
        datetime CreatedAt
    }
    JoinRequest {
        int Id PK
        int ForumId FK
        string UserId FK
        int Status
        datetime CreatedAt
    }
    Genre {
        int Id PK
        string Name
    }
    ForumGenre {
        int ForumId PK_FK
        int GenreId PK_FK
    }
    Message {
        int Id PK
        int ForumId FK
        string SenderId FK
        int Type
        string Content
        datetime CreatedAt
    }
    SharedSong {
        int Id PK
        int MessageId FK
        string SpotifyTrackId
        string TrackName
        string ArtistName
        string AlbumArtUrl
        string SpotifyUrl
    }
```

---

## Tables

### User  (`AspNetUsers`, mapped by `ApplicationUser`)
The signed-in user. Extends ASP.NET Core Identity's user table.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | string | PK | GUID, from Identity |
| UserName | string | Identity | Provided by Identity |
| Email | string | Identity, nullable | Provided by Identity |
| DisplayName | string | nullable | Shown in forums/profiles; defaults to Spotify display name |
| SpotifyId | string | nullable, unique | Used to call the Spotify API for profile data |

> Other Identity tables (`AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`,
> `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`) are created and
> managed by the framework and are not detailed here.

### Forum
A chat forum created by a user.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | int | PK, identity | |
| Name | string | required, max 100 | |
| Description | string | nullable, max 500 | Short description |
| MaxCapacity | int | required, > 0 | Max number of members |
| OwnerId | string | FK → User.Id, required | The creator/owner |
| CreatedAt | datetime | required | UTC |

### ForumMember
Join table for forum membership (User ↔ Forum, many-to-many).

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | int | PK, identity | |
| ForumId | int | FK → Forum.Id, required | |
| UserId | string | FK → User.Id, required | |
| Role | int (enum) | required | `MemberRole`: Owner = 0, Member = 1 |
| JoinedAt | datetime | required | UTC |

> **Unique constraint:** (`ForumId`, `UserId`) — a user joins a forum at most once.
> The owner is also inserted here with `Role = Owner` when the forum is created.

### Invite
Shareable invite links/codes for a forum. Supports expiry (UC-07).

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | int | PK, identity | |
| ForumId | int | FK → Forum.Id, required | |
| Code | string | required, unique | The token in the invite link |
| ExpiresAt | datetime | nullable | Null = never expires |
| CreatedAt | datetime | required | UTC |

### JoinRequest
A request to join a forum found while browsing (UC-15).

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | int | PK, identity | |
| ForumId | int | FK → Forum.Id, required | |
| UserId | string | FK → User.Id, required | |
| Status | int (enum) | required | `JoinRequestStatus`: Pending = 0, Approved = 1, Declined = 2 |
| CreatedAt | datetime | required | UTC |

> **Unique constraint:** (`ForumId`, `UserId`) filtered to `Status = Pending` —
> a user can have only one pending request per forum.

### Genre
A genre tag that forums can be labelled with.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | int | PK, identity | |
| Name | string | required, unique, max 50 | e.g. "Jazz", "Hip-Hop" |

### ForumGenre
Join table for forum ↔ genre (many-to-many).

| Column | Type | Constraints | Notes |
|---|---|---|---|
| ForumId | int | PK, FK → Forum.Id | |
| GenreId | int | PK, FK → Genre.Id | |

> **Composite primary key:** (`ForumId`, `GenreId`).

### Message
A message posted in a forum. Either plain text or a shared song.

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | int | PK, identity | |
| ForumId | int | FK → Forum.Id, required | |
| SenderId | string | FK → User.Id, required | |
| Type | int (enum) | required | `MessageType`: Text = 0, Song = 1 |
| Content | string | nullable, max 2000 | Text body; null for a song-only message |
| CreatedAt | datetime | required | UTC; used for ordering |

### SharedSong
Song metadata for a `Song`-type message (optional one-to-one with Message).

| Column | Type | Constraints | Notes |
|---|---|---|---|
| Id | int | PK, identity | |
| MessageId | int | FK → Message.Id, required, unique | One song per message |
| SpotifyTrackId | string | required | Drives the embedded player |
| TrackName | string | required | |
| ArtistName | string | required | |
| AlbumArtUrl | string | nullable | |
| SpotifyUrl | string | nullable | Fallback link if embed fails |

---

## Relationships and delete rules

| Relationship | Type | On delete |
|---|---|---|
| User → Forum (owner) | one-to-many | Restrict (reassign/transfer before deleting a user) |
| Forum → ForumMember | one-to-many | Cascade |
| User → ForumMember | one-to-many | Cascade |
| Forum → Invite | one-to-many | Cascade |
| Forum → JoinRequest | one-to-many | Cascade |
| User → JoinRequest | one-to-many | Cascade |
| Forum ↔ Genre (via ForumGenre) | many-to-many | Cascade from Forum and Genre |
| Forum → Message | one-to-many | Cascade |
| User → Message (sender) | one-to-many | Restrict (keep history intact) |
| Message → SharedSong | one-to-one (optional) | Cascade |

## Enums

- **MemberRole:** `Owner = 0`, `Member = 1`
- **JoinRequestStatus:** `Pending = 0`, `Approved = 1`, `Declined = 2`
- **MessageType:** `Text = 0`, `Song = 1`

## Notes for implementation

- Add each new entity as a `DbSet` on `AppDbContext`, then create a migration.
- Configure composite keys, unique constraints, and delete behaviors in
  `OnModelCreating` (Fluent API), since some can't be expressed with attributes.
- `Restrict` delete rules on `User → Message` and `User → Forum` avoid wiping
  shared history when a user is removed; decide on a soft-delete or transfer
  flow later if needed.
