using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Data;
using Wavelengths.Core.Identity;

namespace Wavelengths.Features.Forums;

[Authorize]
public class ChatHub(AppDbContext db, UserManager<ApplicationUser> userManager) : Hub
{
    public async Task JoinForum(int forumId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(forumId));
    }

    public async Task SendMessage(int forumId, string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return;

        var userId = userManager.GetUserId(Context.User!)!;

        var isMember = await db.ForumMembers
            .AnyAsync(m => m.ForumId == forumId && m.UserId == userId);
        if (!isMember) return;

        var user = await userManager.FindByIdAsync(userId);
        var message = new Message
        {
            ForumId = forumId,
            SenderId = userId,
            Type = MessageType.Text,
            Content = content.Trim(),
            CreatedAt = DateTime.UtcNow,
        };
        db.Messages.Add(message);
        await db.SaveChangesAsync();

        await Clients.Group(GroupName(forumId)).SendAsync("ReceiveMessage", new
        {
            id = message.Id,
            senderId = userId,
            senderDisplayName = user?.DisplayName ?? user?.UserName ?? "Unknown",
            content = message.Content,
            createdAt = message.CreatedAt.ToString("h:mm tt"),
        });
    }

    public async Task SendSong(int forumId, string spotifyTrackId, string trackName, string artistName, string? albumArtUrl, string? spotifyUrl)
    {
        if (string.IsNullOrWhiteSpace(spotifyTrackId) || string.IsNullOrWhiteSpace(trackName)) return;

        var userId = userManager.GetUserId(Context.User!)!;

        var isMember = await db.ForumMembers
            .AnyAsync(m => m.ForumId == forumId && m.UserId == userId);
        if (!isMember) return;

        var user = await userManager.FindByIdAsync(userId);
        var message = new Message
        {
            ForumId = forumId,
            SenderId = userId,
            Type = MessageType.Song,
            CreatedAt = DateTime.UtcNow,
        };
        db.Messages.Add(message);
        await db.SaveChangesAsync();

        var song = new SharedSong
        {
            MessageId = message.Id,
            SpotifyTrackId = spotifyTrackId,
            TrackName = trackName,
            ArtistName = artistName,
            AlbumArtUrl = albumArtUrl,
            SpotifyUrl = spotifyUrl,
        };
        db.SharedSongs.Add(song);
        await db.SaveChangesAsync();

        await Clients.Group(GroupName(forumId)).SendAsync("ReceiveSong", new
        {
            id = message.Id,
            senderId = userId,
            senderDisplayName = user?.DisplayName ?? user?.UserName ?? "Unknown",
            createdAt = message.CreatedAt.ToString("h:mm tt"),
            spotifyTrackId,
            trackName,
            artistName,
            albumArtUrl,
            spotifyUrl,
        });
    }

    private static string GroupName(int forumId) => $"forum-{forumId}";
}
