using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using System.Security.Claims;
using Wavelengths.Core.Identity;
using Wavelengths.Features.Forums;
using Wavelengths.Tests.Infrastructure;

namespace Wavelengths.Tests.Features.Forums;

// =============================================================================
// UC-05: Send a Real-Time Message  —  ChatHub.SendMessage
// =============================================================================

public class ChatHubSendMessageTests
{
    // -----------------------------------------------------------------------
    // Factory helpers
    // -----------------------------------------------------------------------

    private static UserManager<ApplicationUser> BuildUserManager(
        string userId = "user-1",
        ApplicationUser? user = null)
    {
        var store = Substitute.For<IUserStore<ApplicationUser>>();
        var manager = Substitute.For<UserManager<ApplicationUser>>(
            store, null, null, null, null, null, null, null, null);

        manager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns(userId);

        user ??= new ApplicationUser { Id = userId, UserName = "testuser" };
        manager.FindByIdAsync(userId).Returns(user);

        return manager;
    }

    private static ChatHub BuildHub(
        Wavelengths.Core.Data.AppDbContext db,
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
        context.ConnectionId.Returns("test-connection");

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)], "TestAuth");
        context.User.Returns(new ClaimsPrincipal(identity));

        hub.Context = context;

        return hub;
    }

    // Seed a user and a forum they own (single member), return forum Id.
    private static async Task<int> SeedForumWithMemberAsync(
        Wavelengths.Core.Data.AppDbContext db,
        string userId,
        string displayName = "Test User")
    {
        var user = new ApplicationUser { Id = userId, UserName = userId, DisplayName = displayName };
        db.Users.Add(user);

        var forum = new Forum
        {
            Name = "Test Forum",
            MaxCapacity = 10,
            OwnerId = userId,
            CreatedAt = DateTime.UtcNow,
        };
        db.Forums.Add(forum);
        await db.SaveChangesAsync();

        db.ForumMembers.Add(new ForumMember
        {
            ForumId = forum.Id,
            UserId = userId,
            Role = MemberRole.Owner,
            JoinedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        return forum.Id;
    }

    // =======================================================================
    // UC-05 — Expected behavior
    // =======================================================================

    [Fact]
    public async Task SendMessage_WithValidContent_SavesMessageWithCorrectFields()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            forumId = await SeedForumWithMemberAsync(arrange, "user-1", "Alice");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager(
            "user-1",
            new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
        var hub = BuildHub(act, userManager, "user-1");

        // Act
        await hub.SendMessage(forumId, "Hello everyone!");

        // Assert — verify via fresh context
        using var verify = database.CreateContext();
        var message = Assert.Single(verify.Messages);
        Assert.Equal(forumId, message.ForumId);
        Assert.Equal("user-1", message.SenderId);
        Assert.Equal(MessageType.Text, message.Type);
        Assert.Equal("Hello everyone!", message.Content);
    }

    [Fact]
    public async Task SendMessage_WithValidContent_BroadcastsReceiveMessageToForumGroup()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            forumId = await SeedForumWithMemberAsync(arrange, "user-1", "Alice");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager(
            "user-1",
            new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
        var hub = BuildHub(act, userManager, "user-1");

        // Act
        await hub.SendMessage(forumId, "Broadcast me!");

        // Assert — the group proxy received exactly one SendCoreAsync("ReceiveMessage", ...)
        await hub.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("ReceiveMessage", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // =======================================================================
    // UC-05 — Exceptions
    // =======================================================================

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task SendMessage_WithEmptyOrWhitespaceContent_DoesNotSaveOrBroadcast(string content)
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            forumId = await SeedForumWithMemberAsync(arrange, "user-1");
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1");
        var hub = BuildHub(act, userManager, "user-1");

        // Act
        await hub.SendMessage(forumId, content);

        // Assert — nothing persisted
        using var verify = database.CreateContext();
        Assert.Empty(verify.Messages);

        // Assert — nothing broadcast
        await hub.Clients.Group(Arg.Any<string>()).DidNotReceive()
            .SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendMessage_WhenUserIsNotForumMember_DoesNotSaveOrBroadcast()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            forumId = await SeedForumWithMemberAsync(arrange, "owner-1");

            // Add the outsider user to AspNetUsers but NOT to ForumMembers
            arrange.Users.Add(new ApplicationUser { Id = "outsider-1", UserName = "outsider" });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager(
            "outsider-1",
            new ApplicationUser { Id = "outsider-1", UserName = "outsider" });
        var hub = BuildHub(act, userManager, "outsider-1");

        // Act
        await hub.SendMessage(forumId, "I should not be allowed to send this.");

        // Assert — nothing persisted
        using var verify = database.CreateContext();
        Assert.Empty(verify.Messages);

        // Assert — nothing broadcast
        await hub.Clients.Group(Arg.Any<string>()).DidNotReceive()
            .SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }
}
