# Wavelengths — MVP Use Cases

---

## UC-01: Sign In with Spotify
- **Actors:** User, Spotify
- **Goal:** Let the user sign in and create their account profile.
- **Preconditions:** The user has a Spotify account.
- **Main Flow:**
  1. The user clicks "Sign in with Spotify".
  2. The app redirects to Spotify to log in.
  3. The user approves access.
  4. Spotify sends the user back to the app.
  5. The app saves a basic profile and signs the user in.
- **Exceptions:**
  - The user denies access, so sign-in is cancelled.
  - Spotify is unreachable, so an error is shown.

---

## UC-02: Sign Out
- **Actors:** User
- **Goal:** Let the user end their session.
- **Preconditions:** The user is signed in.
- **Main Flow:**
  1. The user clicks "Sign out".
  2. The app ends the session.
  3. The app shows the signed-out home page.
- **Exceptions:**
  - None.

---

## UC-03: Create a Chat Forum
- **Actors:** User
- **Goal:** Let the user start a new chat forum.
- **Preconditions:** The user is signed in.
- **Main Flow:**
  1. The user clicks "New forum".
  2. The user enters a name, short description, max number of people, and genre tags.
  3. The user submits the form.
  4. The app creates the forum and opens it.
- **Exceptions:**
  - The name is empty, so the app asks for a name.
  - The max number of people is empty, so the app asks for the max number of people.

---

## UC-04: View a Forum and Its Messages
- **Actors:** User
- **Goal:** Let the user read messages in a forum.
- **Preconditions:** The user is signed in and is a member of the forum.
- **Main Flow:**
  1. The user selects a forum.
  2. The app opens the forum.
  3. The app loads and shows the messages.
- **Exceptions:**
  - The user is not a member, so access is denied.

---

## UC-05: Send a Real-Time Message
- **Actors:** User, other forum members
- **Goal:** Let the user send a message that others see instantly.
- **Preconditions:** The user is signed in and is in the forum.
- **Main Flow:**
  1. The user types a message.
  2. The user sends the message.
  3. The app saves the message.
  4. The app pushes the message to all members through SignalR.
  5. The message appears instantly for everyone.
- **Exceptions:**
  - The connection drops, so the app retries or shows an error.
  - The message is empty, so it is not sent.

---

## UC-06: Share a Forum Invite Link
- **Actors:** User
- **Goal:** Let the user get a link or code to invite others.
- **Preconditions:** The user is signed in and is a member of the forum.
- **Main Flow:**
  1. The user opens the forum's invite option.
  2. The app shows a shareable link or code.
  3. The user copies the link to share it.
- **Exceptions:**
  - None
  
---

## UC-07: Join a Forum via Invite
- **Actors:** User
- **Goal:** Let a user join a forum using an invite link or code.
- **Preconditions:** The user is signed in and has a valid invite.
- **Main Flow:**
  1. The user opens the invite link or enters the code.
  2. The app checks that the invite is valid.
  3. The app adds the user as a member.
  4. The app opens the forum.
- **Exceptions:**
  - The invite is invalid or expired, so joining fails.
  - The user is already a member, so the app just opens the forum.
  - The max capacity of the forum has been reached, so the user cannot join.

---

## UC-08: View Forum Members
- **Actors:** User
- **Goal:** Let the user see who is in a forum.
- **Preconditions:** The user is signed in and is a member of the forum.
- **Main Flow:**
  1. The user opens the members list.
  2. The app shows the list of members.
- **Exceptions:**
  - None.

---

## UC-09: Search for a Song in Chat
- **Actors:** User, Spotify
- **Goal:** Let the user find a song to share.
- **Preconditions:** The user is signed in and is in a forum.
- **Main Flow:**
  1. The user opens the song search.
  2. The user types a song name.
  3. The app asks Spotify for matching songs.
  4. The app shows the search results.
- **Exceptions:**
  - No songs match, so the app shows an empty result.
  - Spotify is unreachable, so an error is shown.

---

## UC-10: Post a Song to the Chat Thread
- **Actors:** User, other forum members
- **Goal:** Let the user share a chosen song in the chat.
- **Preconditions:** The user has found a song to share.
- **Main Flow:**
  1. The user picks a song from the results.
  2. The user posts it to the chat.
  3. The app saves the song as a message.
  4. The app shows it as an embedded Spotify player to all members.
- **Exceptions:**
  - The song cannot be embedded, so a plain link is shown instead.

---

## UC-11: Play a Shared Song Snippet
- **Actors:** User, Spotify
- **Goal:** Let a member play a shared song in the chat.
- **Preconditions:** A song was posted in the forum.
- **Main Flow:**
  1. The user sees the embedded player in the chat.
  2. The user presses play.
  3. The song plays in the embedded player.
- **Exceptions:**
  - The player fails to load, so an error is shown.

---

## UC-12: View Own Profile
- **Actors:** User, Spotify
- **Goal:** Let the user see their own music profile.
- **Preconditions:** The user is signed in.
- **Main Flow:**
  1. The user opens their profile.
  2. The app asks Spotify for the user's data.
  3. The app shows the current song (if any), top artists, and top tracks.
- **Exceptions:**
  - The user is listening to nothing, so no current song is shown.
  - Spotify is unreachable, so an error is shown.

---

## UC-13: View Another User's Profile
- **Actors:** User, Spotify
- **Goal:** Let the user see another user's music profile.
- **Preconditions:** The user is signed in and the other user exists.
- **Main Flow:**
  1. The user opens another user's profile.
  2. The app loads that user's music data.
  3. The app shows their current song (if any), top artists, and top tracks.
- **Exceptions:**
  - The other user shares nothing, so limited info is shown.
  - The profile does not exist, so a "not found" message is shown.

---

## UC-14: Browse and Filter Forums
- **Actors:** User
- **Goal:** Let the user discover forums and narrow them down.
- **Preconditions:** The user is signed in.
- **Main Flow:**
  1. The user opens the forum browse page.
  2. The app shows a list of forums.
  3. The user filters by genre tags or searches by name.
  4. The app updates the list to match the filters.
- **Exceptions:**
  - No forums match the filters, so the app shows an empty result.

---

## UC-16: Edit a Forum

- **Actors:** User (forum owner)
- **Goal:** Let the owner update a forum's details.
- **Preconditions:** The user is signed in and is the owner of the forum.
- **Main Flow:**
  1. The owner opens the forum's edit page.
  2. The owner updates the name, description, max capacity, or genre tags.
  3. The owner submits the form.
  4. The app saves the changes and returns to the forum page.
- **Exceptions:**
  - The name is empty, so the app asks for a name.
  - The new max capacity is below the current member count, so the app rejects the change.
  - The new max capacity exceeds 50, so the app rejects the change.

---

## UC-17: Delete a Forum

- **Actors:** User (forum owner)
- **Goal:** Let the owner permanently remove a forum.
- **Preconditions:** The user is signed in, is the owner, and is the only member.
- **Main Flow:**
  1. The owner clicks "Delete forum".
  2. The app removes the forum and all its messages.
  3. The app returns the owner to their forums list.
- **Exceptions:**
  - Other members are still in the forum, so deletion is blocked.

---

## UC-18: Remove a Member from a Forum

- **Actors:** User (forum owner)
- **Goal:** Let the owner remove a non-owner member from the forum.
- **Preconditions:** The user is signed in and is the owner of the forum.
- **Main Flow:**
  1. The owner opens the member list.
  2. The owner clicks "Remove" next to a member.
  3. The app removes the member from the forum.
  4. The app reloads the member list.
- **Exceptions:**
  - The owner tries to remove themselves, so the app rejects the action.
  - The target user is not a member, so nothing changes.

---

## UC-19: Leave a Forum

- **Actors:** User (non-owner member)
- **Goal:** Let a member voluntarily leave a forum they have joined.
- **Preconditions:** The user is signed in and is a non-owner member of the forum.
- **Main Flow:**
  1. The user opens the forum.
  2. The user clicks "Leave forum" and confirms.
  3. The app removes the user from the forum.
  4. The app returns the user to their forums list.
- **Exceptions:**
  - The owner tries to leave, so the app rejects the action (delete the forum instead).

---

## UC-15: Request to Join a Forum
- **Actors:** User, forum owner
- **Goal:** Let the user ask to join a forum found while browsing.
- **Preconditions:** The user is signed in and is not a member of the forum.
- **Main Flow:**
  1. The user opens a forum from the browse page.
  2. The user clicks "Request to join".
  3. The app sends the request to the forum owner.
  4. The owner approves the request.
  5. The app adds the user as a member.
- **Exceptions:**
  - The owner declines the request, so the user is not added.
  - The max capacity of the forum has been reached, so the request fails.
  - The user already has a pending request, so no new request is sent.
