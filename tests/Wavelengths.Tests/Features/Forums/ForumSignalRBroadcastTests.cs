using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.SignalR;
using NSubstitute;
using System.Security.Claims;
using Wavelengths.Core.Identity;
using Wavelengths.Core.Services;
using Wavelengths.Features.Forums;
using Wavelengths.Tests.Infrastructure;

namespace Wavelengths.Tests.Features.Forums;

// =============================================================================
// SignalR broadcast tests
//   UC-07  — JoinPost broadcasts MemberJoined
//   UC-15  — ApproveRequest broadcasts MemberJoined
//   UC-16  — Edit POST broadcasts ForumUpdated
//   UC-18  — RemoveMember broadcasts MemberRemoved
// =============================================================================

public class ForumSignalRBroadcastTests
{
    // -------------------------------------------------------------------------
    // Factory helpers
    // -------------------------------------------------------------------------

    private static UserManager<ApplicationUser> BuildUserManager(
        string userId,
        ApplicationUser? user = null)
    {
        var store = Substitute.For<IUserStore<ApplicationUser>>();
        var manager = Substitute.For<UserManager<ApplicationUser>>(
            store, null, null, null, null, null, null, null, null);

        manager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns(userId);

        user ??= new ApplicationUser { Id = userId, UserName = userId };
        manager.FindByIdAsync(userId).Returns(user);

        return manager;
    }

    private static IHubContext<ChatHub> BuildHubContext(
        out IClientProxy clientProxy)
    {
        var hubContext = Substitute.For<IHubContext<ChatHub>>();
        var clients = Substitute.For<IHubClients>();
        clientProxy = Substitute.For<IClientProxy>();
        clients.Group(Arg.Any<string>()).Returns(clientProxy);
        hubContext.Clients.Returns(clients);
        return hubContext;
    }

    private static ForumsController BuildController(
        Wavelengths.Core.Data.AppDbContext db,
        string userId,
        UserManager<ApplicationUser> userManager,
        IHubContext<ChatHub> hubContext)
    {
        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var urlHelper = Substitute.For<IUrlHelper>();
        urlHelper.Action(Arg.Any<UrlActionContext>()).Returns("http://localhost/forums/join/code");

        var tempDataProvider = Substitute.For<ITempDataProvider>();
        tempDataProvider.LoadTempData(Arg.Any<HttpContext>())
            .Returns(new Dictionary<string, object?>());
        var tempData = new TempDataDictionary(new DefaultHttpContext(), tempDataProvider);

        var spotify = Substitute.For<ISpotifyService>();

        return new ForumsController(db, userManager, hubContext, spotify)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal },
            },
            Url = urlHelper,
            TempData = tempData,
        };
    }

    // Seed a forum with an owner member row. Returns the forum id.
    private static async Task<int> SeedForumAsync(
        Wavelengths.Core.Data.AppDbContext db,
        string ownerId,
        int maxCapacity = 10,
        string name = "Test Forum")
    {
        var forum = new Forum
        {
            Name = name,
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

    // ==========================================================================
    // UC-07 — JoinPost broadcasts MemberJoined
    // ==========================================================================

    [Fact]
    public async Task JoinPost_WithValidCode_BroadcastsMemberJoinedToForumGroup()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "user-1", UserName = "joiner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.Invites.Add(new Invite
            {
                ForumId = forumId,
                Code = "invitecode12345678",
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out var clientProxy);
        var userManager = BuildUserManager("user-1",
            new ApplicationUser { Id = "user-1", UserName = "joiner" });
        var controller = BuildController(act, "user-1", userManager, hubContext);

        // Act
        await controller.JoinPost("invitecode12345678");

        // Assert — MemberJoined was sent to the correct SignalR group
        await hubContext.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("MemberJoined", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // ==========================================================================
    // UC-15 — ApproveRequest broadcasts MemberJoined
    // ==========================================================================

    [Fact]
    public async Task ApproveRequest_WhenApproved_BroadcastsMemberJoinedToForumGroup()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId, requestId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "user-1", UserName = "joiner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            var req = new JoinRequest
            {
                ForumId = forumId,
                UserId = "user-1",
                Status = JoinRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            };
            arrange.JoinRequests.Add(req);
            await arrange.SaveChangesAsync();
            requestId = req.Id;
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out _);
        var ownerUser = new ApplicationUser { Id = "owner-1", UserName = "owner" };
        var userManager = BuildUserManager("owner-1", ownerUser);
        // Also stub FindByIdAsync for the approved user
        userManager.FindByIdAsync("user-1")
            .Returns(new ApplicationUser { Id = "user-1", UserName = "joiner" });
        var controller = BuildController(act, "owner-1", userManager, hubContext);

        // Act
        await controller.ApproveRequest(requestId);

        // Assert — MemberJoined was sent to the correct SignalR group
        await hubContext.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("MemberJoined", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // ==========================================================================
    // UC-16 — Edit POST broadcasts ForumUpdated
    // ==========================================================================

    [Fact]
    public async Task EditPost_WhenValid_BroadcastsForumUpdatedToForumGroup()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1", name: "Old Name");
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out _);
        var userManager = BuildUserManager("owner-1",
            new ApplicationUser { Id = "owner-1", UserName = "owner" });
        var controller = BuildController(act, "owner-1", userManager, hubContext);

        var vm = new EditForumViewModel
        {
            Id = forumId,
            Name = "New Name",
            MaxCapacity = 10,
            SelectedGenreIds = [],
        };

        // Act
        await controller.Edit(forumId, vm);

        // Assert — ForumUpdated was sent to the correct SignalR group
        await hubContext.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("ForumUpdated", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EditPost_WhenValid_PersistsUpdatedNameAndMaxCapacity()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1", name: "Original Name");
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out _);
        var userManager = BuildUserManager("owner-1",
            new ApplicationUser { Id = "owner-1", UserName = "owner" });
        var controller = BuildController(act, "owner-1", userManager, hubContext);

        var vm = new EditForumViewModel
        {
            Id = forumId,
            Name = "Updated Name",
            Description = "Updated description",
            MaxCapacity = 20,
            SelectedGenreIds = [],
        };

        // Act
        await controller.Edit(forumId, vm);

        // Assert — changes persisted
        using var verify = database.CreateContext();
        var forum = verify.Forums.Single(f => f.Id == forumId);
        Assert.Equal("Updated Name", forum.Name);
        Assert.Equal("Updated description", forum.Description);
        Assert.Equal(20, forum.MaxCapacity);
    }

    [Fact]
    public async Task EditPost_WhenNewMaxCapacityBelowMemberCount_DoesNotBroadcast()
    {
        // Arrange — 2 members (owner + one regular member), trying to set capacity to 1
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "member-1", UserName = "member" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "member-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out _);
        var userManager = BuildUserManager("owner-1",
            new ApplicationUser { Id = "owner-1", UserName = "owner" });
        var controller = BuildController(act, "owner-1", userManager, hubContext);

        var vm = new EditForumViewModel
        {
            Id = forumId,
            Name = "Forum",
            MaxCapacity = 1, // below current member count of 2
            SelectedGenreIds = [],
        };

        // Act
        await controller.Edit(forumId, vm);

        // Assert — rejected: view returned, no SignalR broadcast
        await hubContext.Clients.Group(Arg.Any<string>())
            .DidNotReceive()
            .SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // ==========================================================================
    // UC-18 — RemoveMember broadcasts MemberRemoved
    // ==========================================================================

    [Fact]
    public async Task RemoveMember_WhenValidTarget_BroadcastsMemberRemovedToForumGroup()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "member-1", UserName = "victim" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "member-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out _);
        var ownerUser = new ApplicationUser { Id = "owner-1", UserName = "owner" };
        var victimUser = new ApplicationUser { Id = "member-1", UserName = "victim" };
        var userManager = BuildUserManager("owner-1", ownerUser);
        userManager.FindByIdAsync("member-1").Returns(victimUser);
        var controller = BuildController(act, "owner-1", userManager, hubContext);

        // Act
        await controller.RemoveMember(forumId, "member-1");

        // Assert — MemberRemoved was sent to the correct SignalR group
        await hubContext.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("MemberRemoved", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RemoveMember_WhenValidTarget_RemovesMemberFromDatabase()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "member-1", UserName = "victim" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "member-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out _);
        var ownerUser = new ApplicationUser { Id = "owner-1", UserName = "owner" };
        var victimUser = new ApplicationUser { Id = "member-1", UserName = "victim" };
        var userManager = BuildUserManager("owner-1", ownerUser);
        userManager.FindByIdAsync("member-1").Returns(victimUser);
        var controller = BuildController(act, "owner-1", userManager, hubContext);

        // Act
        await controller.RemoveMember(forumId, "member-1");

        // Assert — member row removed
        using var verify = database.CreateContext();
        Assert.False(verify.ForumMembers.Any(m => m.UserId == "member-1" && m.ForumId == forumId));
    }

    [Fact]
    public async Task RemoveMember_WhenTargetIsNotAMember_DoesNotBroadcast()
    {
        // Arrange — user-1 is not a member of the forum
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner" },
                new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        using var act = database.CreateContext();
        var hubContext = BuildHubContext(out _);
        var userManager = BuildUserManager("owner-1",
            new ApplicationUser { Id = "owner-1", UserName = "owner" });
        userManager.FindByIdAsync("user-1")
            .Returns(new ApplicationUser { Id = "user-1", UserName = "u1" });
        var controller = BuildController(act, "owner-1", userManager, hubContext);

        // Act
        await controller.RemoveMember(forumId, "user-1");

        // Assert — non-member: no broadcast
        await hubContext.Clients.Group(Arg.Any<string>())
            .DidNotReceive()
            .SendCoreAsync(Arg.Any<string>(), Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }
}
