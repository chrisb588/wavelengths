using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using System.Security.Claims;
using System.Text.Json;
using Wavelengths.Core.Data;
using Wavelengths.Core.Identity;
using Wavelengths.Core.Services;
using Wavelengths.Features.Forums;
using Wavelengths.Tests.Infrastructure;

namespace Wavelengths.Tests.Features.Forums;

// =============================================================================
// UC-09: Search for a Song in Chat       (ForumsController.SearchSongs)
// UC-10: Post a Song to the Chat Thread  (ChatHub.SendSong)
// UC-11: Play a Shared Song Snippet      (ForumsController.Show — song messages)
// =============================================================================

public class MusicSharingTests
{
    // -------------------------------------------------------------------------
    // Factory helpers
    // -------------------------------------------------------------------------

    private static UserManager<ApplicationUser> BuildUserManager(
        string userId = "user-1",
        ApplicationUser? user = null,
        string? accessToken = "test-access-token")
    {
        var store = Substitute.For<IUserStore<ApplicationUser>>();
        var manager = Substitute.For<UserManager<ApplicationUser>>(
            store, null, null, null, null, null, null, null, null);

        manager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns(userId);

        user ??= new ApplicationUser { Id = userId, UserName = "testuser" };
        manager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
        manager.FindByIdAsync(userId).Returns(user);

        manager.GetAuthenticationTokenAsync(user, "Spotify", "access_token")
               .Returns(accessToken);

        return manager;
    }

    private static IHubContext<ChatHub> BuildHubContext()
    {
        var hubContext = Substitute.For<IHubContext<ChatHub>>();
        var clients = Substitute.For<IHubClients>();
        var clientProxy = Substitute.For<IClientProxy>();
        clients.Group(Arg.Any<string>()).Returns(clientProxy);
        hubContext.Clients.Returns(clients);
        return hubContext;
    }

    private static ForumsController BuildController(
        AppDbContext db,
        UserManager<ApplicationUser>? userManager = null,
        IHubContext<ChatHub>? hubContext = null,
        ISpotifyService? spotify = null,
        string userId = "user-1")
    {
        userManager ??= BuildUserManager(userId);
        hubContext ??= BuildHubContext();
        spotify ??= Substitute.For<ISpotifyService>();

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        return new ForumsController(db, userManager, hubContext, spotify)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal },
            },
        };
    }

    private static ChatHub BuildChatHub(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        string userId = "user-1")
    {
        var hub = new ChatHub(db, userManager);

        var clients = Substitute.For<IHubCallerClients>();
        var clientProxy = Substitute.For<IClientProxy>();
        clients.Group(Arg.Any<string>()).Returns(clientProxy);
        hub.Clients = clients;

        var groups = Substitute.For<IGroupManager>();
        hub.Groups = groups;

        var context = Substitute.For<HubCallerContext>();
        context.ConnectionId.Returns("conn-1");

        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, userId) };
        context.User.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")));
        hub.Context = context;

        return hub;
    }

    // Seed a forum + owner member row. Returns the forum id.
    private static async Task<int> SeedForumAsync(
        AppDbContext db,
        string ownerId = "user-1",
        int maxCapacity = 10)
    {
        var forum = new Forum
        {
            Name = "Music Forum",
            MaxCapacity = maxCapacity,
            OwnerId = ownerId,
            CreatedAt = DateTime.UtcNow,
        };
        db.Forums.Add(forum);
        await db.SaveChangesAsync();

        db.ForumMembers.Add(new ForumMember
        {
            ForumId = forum.Id,
            UserId = ownerId,
            Role = MemberRole.Owner,
            JoinedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return forum.Id;
    }

    // Helper: extract JSON result body as a JsonElement for easy assertions.
    private static JsonElement JsonBody(IActionResult result)
    {
        var json = Assert.IsType<JsonResult>(result);
        var raw = JsonSerializer.Serialize(json.Value);
        return JsonDocument.Parse(raw).RootElement;
    }

    // ==========================================================================
    // UC-09: Search for a Song in Chat
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task SearchSongs_WithQuery_ReturnsTracksFromSpotify()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        var spotify = Substitute.For<ISpotifyService>();
        spotify.SearchTracksAsync("test-access-token", "Daft Punk", 5)
               .Returns(new List<SpotifySearchTrack>
               {
                   new("track-1", "One More Time", "Daft Punk", "https://img.example.com/art.jpg", "https://open.spotify.com/track/1"),
               });

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1");
        var controller = BuildController(act, userManager, spotify: spotify, userId: "user-1");

        // Act
        var result = await controller.SearchSongs("Daft Punk", forumId);

        // Assert
        var body = JsonBody(result);
        var tracks = body.GetProperty("tracks");
        Assert.Equal(1, tracks.GetArrayLength());
        Assert.Equal("track-1", tracks[0].GetProperty("spotifyTrackId").GetString());
        Assert.Equal("One More Time", tracks[0].GetProperty("trackName").GetString());
        Assert.Equal("Daft Punk", tracks[0].GetProperty("artistName").GetString());
    }

    [Fact]
    public async Task SearchSongs_WithEmptyQuery_ReturnsEmptyTracksArray()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);

        // Act
        var result = await controller.SearchSongs("", forumId: 1);

        // Assert
        var body = JsonBody(result);
        Assert.Equal(0, body.GetProperty("tracks").GetArrayLength());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task SearchSongs_WithNullOrWhitespaceQuery_ReturnsEmptyTracksArray(string? query)
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);

        // Act
        var result = await controller.SearchSongs(query, forumId: 1);

        // Assert
        var body = JsonBody(result);
        Assert.Equal(0, body.GetProperty("tracks").GetArrayLength());
    }

    // --- Exceptions ---

    [Fact]
    public async Task SearchSongs_WhenNoSongsMatch_ReturnsEmptyTracksArray()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        var spotify = Substitute.For<ISpotifyService>();
        spotify.SearchTracksAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>())
               .Returns(new List<SpotifySearchTrack>());

        using var act = database.CreateContext();
        var controller = BuildController(act, BuildUserManager("user-1"), spotify: spotify, userId: "user-1");

        // Act
        var result = await controller.SearchSongs("xyzzy no match", forumId);

        // Assert — empty array, no error
        var body = JsonBody(result);
        Assert.Equal(0, body.GetProperty("tracks").GetArrayLength());
    }

    [Fact]
    public async Task SearchSongs_WhenSpotifyUnreachable_ReturnsErrorJson()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        var spotify = Substitute.For<ISpotifyService>();
        spotify.SearchTracksAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<int>())
               .Throws(new HttpRequestException("timeout"));

        using var act = database.CreateContext();
        var controller = BuildController(act, BuildUserManager("user-1"), spotify: spotify, userId: "user-1");

        // Act
        var result = await controller.SearchSongs("Radiohead", forumId);

        // Assert — error field present, no tracks field
        var body = JsonBody(result);
        Assert.True(body.TryGetProperty("error", out var errorProp));
        Assert.False(string.IsNullOrEmpty(errorProp.GetString()));
    }

    [Fact]
    public async Task SearchSongs_WhenNonMemberSearches_ReturnsForbid()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "outsider-1", UserName = "outsider" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, BuildUserManager("outsider-1"), userId: "outsider-1");

        // Act — outsider attempts search
        var result = await controller.SearchSongs("Daft Punk", forumId);

        // Assert
        Assert.IsType<ForbidResult>(result);
    }

    // --- Error ---

    [Fact]
    public async Task SearchSongs_WhenSpotifyTokenMissing_ReturnsErrorJson()
    {
        // Arrange — user has no Spotify token stored
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        // accessToken = null simulates no Spotify connection
        var userManager = BuildUserManager("user-1", accessToken: null);

        using var act = database.CreateContext();
        var controller = BuildController(act, userManager, userId: "user-1");

        // Act
        var result = await controller.SearchSongs("Nirvana", forumId);

        // Assert — error returned, not a crash
        var body = JsonBody(result);
        Assert.True(body.TryGetProperty("error", out var errorProp));
        Assert.False(string.IsNullOrEmpty(errorProp.GetString()));
    }

    // ==========================================================================
    // UC-10: Post a Song to the Chat Thread
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task SendSong_WithValidData_SavesMessageAndSharedSongToDb()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1",
            new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
        var hub = BuildChatHub(act, userManager, "user-1");

        // Act
        await hub.SendSong(forumId, "track-abc", "Smells Like Teen Spirit", "Nirvana",
            "https://img.example.com/art.jpg", "https://open.spotify.com/track/abc");

        // Assert — Message (Type=Song) and SharedSong both persisted
        using var verify = database.CreateContext();
        var message = Assert.Single(verify.Messages);
        Assert.Equal(MessageType.Song, message.Type);
        Assert.Equal("user-1", message.SenderId);
        Assert.Equal(forumId, message.ForumId);

        var song = Assert.Single(verify.SharedSongs);
        Assert.Equal(message.Id, song.MessageId);
        Assert.Equal("track-abc", song.SpotifyTrackId);
        Assert.Equal("Smells Like Teen Spirit", song.TrackName);
        Assert.Equal("Nirvana", song.ArtistName);
    }

    [Fact]
    public async Task SendSong_WithValidData_BroadcastsReceiveSongToForumGroup()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1",
            new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
        var hub = BuildChatHub(act, userManager, "user-1");

        // Act
        await hub.SendSong(forumId, "track-abc", "Smells Like Teen Spirit", "Nirvana", null, null);

        // Assert — ReceiveSong was broadcast to the correct group
        await hub.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("ReceiveSong", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // --- Exceptions ---

    [Fact]
    public async Task SendSong_WithEmptySpotifyTrackId_DoesNotSaveOrBroadcast()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1");
        var hub = BuildChatHub(act, userManager, "user-1");

        // Act — empty spotifyTrackId
        await hub.SendSong(forumId, "", "Some Track", "Some Artist", null, null);

        // Assert — nothing saved, nothing broadcast
        using var verify = database.CreateContext();
        Assert.Empty(verify.Messages);
        Assert.Empty(verify.SharedSongs);

        await hub.Clients.Group(Arg.Any<string>())
            .DidNotReceive()
            .SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendSong_WhenNonMember_DoesNotSaveOrBroadcast()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "outsider-1", UserName = "outsider" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("outsider-1",
            new ApplicationUser { Id = "outsider-1", UserName = "outsider" });
        var hub = BuildChatHub(act, userManager, "outsider-1");

        // Act — outsider tries to post song
        await hub.SendSong(forumId, "track-xyz", "Test Track", "Test Artist", null, null);

        // Assert — non-member: nothing persisted, nothing broadcast
        using var verify = database.CreateContext();
        Assert.Empty(verify.Messages);
        Assert.Empty(verify.SharedSongs);

        await hub.Clients.Group(Arg.Any<string>())
            .DidNotReceive()
            .SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // --- Alternative behavior ---

    [Fact]
    public async Task SendSong_WithNullAlbumArtUrlAndSpotifyUrl_PersistsNullsCorrectly()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1",
            new ApplicationUser { Id = "user-1", UserName = "u1" });
        var hub = BuildChatHub(act, userManager, "user-1");

        // Act — both optional fields are null (no album art, no embed URL)
        await hub.SendSong(forumId, "track-nourl", "Track No URL", "Artist", null, null);

        // Assert — SharedSong is saved with null optional fields (not defaulted or errored)
        using var verify = database.CreateContext();
        var song = Assert.Single(verify.SharedSongs);
        Assert.Equal("track-nourl", song.SpotifyTrackId);
        Assert.Null(song.AlbumArtUrl);
        Assert.Null(song.SpotifyUrl);
    }

    // ==========================================================================
    // UC-11: Play a Shared Song Snippet
    //   Covered via ForumsController.Show — verifies MessageViewModel is built
    //   correctly for Song, Text, and System message types.
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task Show_WithSongMessage_IncludesSongDataInMessageViewModel()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" };
            arrange.Users.Add(user);
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");

            var message = new Message
            {
                ForumId = forumId,
                SenderId = "user-1",
                Type = MessageType.Song,
                CreatedAt = DateTime.UtcNow,
            };
            arrange.Messages.Add(message);
            await arrange.SaveChangesAsync();

            arrange.SharedSongs.Add(new SharedSong
            {
                MessageId = message.Id,
                SpotifyTrackId = "track-embed-1",
                TrackName = "Bohemian Rhapsody",
                ArtistName = "Queen",
                AlbumArtUrl = "https://img.example.com/boh.jpg",
                SpotifyUrl = "https://open.spotify.com/track/1",
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        // Act
        var result = await controller.Show(forumId);

        // Assert — message view model has song data
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ForumDetailViewModel>(view.Model);
        var msgVm = Assert.Single(vm.Messages);
        Assert.Equal(MessageType.Song, msgVm.Type);
        Assert.NotNull(msgVm.Song);
        Assert.Equal("track-embed-1", msgVm.Song!.SpotifyTrackId);
        Assert.Equal("Bohemian Rhapsody", msgVm.Song.TrackName);
        Assert.Equal("Queen", msgVm.Song.ArtistName);
        Assert.Equal("https://img.example.com/boh.jpg", msgVm.Song.AlbumArtUrl);
        Assert.Equal("https://open.spotify.com/track/1", msgVm.Song.SpotifyUrl);
    }

    [Fact]
    public async Task Show_WithTextMessage_HasNullSongInMessageViewModel()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" };
            arrange.Users.Add(user);
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");

            arrange.Messages.Add(new Message
            {
                ForumId = forumId,
                SenderId = "user-1",
                Type = MessageType.Text,
                Content = "Hello chat!",
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        // Act
        var result = await controller.Show(forumId);

        // Assert — text message has no song
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ForumDetailViewModel>(view.Model);
        var msgVm = Assert.Single(vm.Messages);
        Assert.Equal(MessageType.Text, msgVm.Type);
        Assert.Null(msgVm.Song);
    }

    [Fact]
    public async Task Show_WithSystemMessage_HasNullSongInMessageViewModel()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" };
            arrange.Users.Add(user);
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");

            arrange.Messages.Add(new Message
            {
                ForumId = forumId,
                SenderId = "user-1",
                Type = MessageType.System,
                Content = "Alice joined the forum.",
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        // Act
        var result = await controller.Show(forumId);

        // Assert — system message has no song
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ForumDetailViewModel>(view.Model);
        var msgVm = Assert.Single(vm.Messages);
        Assert.Equal(MessageType.System, msgVm.Type);
        Assert.Null(msgVm.Song);
    }
}
