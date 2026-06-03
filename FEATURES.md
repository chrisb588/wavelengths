# Wavelengths — MVP Features

## Accounts & Authentication
- Users sign in with their Spotify account.
- The app stores a basic user profile after sign-in.
- Users can sign out.

## Chat Forums
- Users can create a new chat forum.
- Each forum has a name, short description, max capacity (up to 50), and genre tags.
- Users can open a forum and see its messages.
- Users send messages in real time using SignalR.
- New messages appear instantly for everyone in the forum.
- Forum owners can edit the forum's name, description, max capacity, and genre tags.
- Forum owners can delete a forum only when they are the sole member.
- Forum owners can remove any non-owner member from the forum.
- Non-owner members can leave a forum at any time.

## Joining Forums
- Users can browse for forums by name or genre.
- Users can request to join a forum.

## Inviting People
- Each forum has a shareable invite link or code.
- Anyone with the link can join the forum.
- Users can see the list of members in a forum.

## Sharing Music in Chat
- Users can search for a song from within the chat.
- Users can post a song into the chat thread.
- Shared songs show up as an embedded Spotify player.
- Other members can play the snippet directly in the chat.

## Profiles
- Users can view their own profile.
- Users can view other users' profiles.
- Profiles show the song the user is currently listening to (if any).
- Profiles show the user's top artists.
- Profiles show the user's top tracks.

## Out of Scope (for later)
- Listening hours on profiles.
- Email invitations.
- Other music services (Apple Music, YouTube Music).
- Custom audio clip trimming.
