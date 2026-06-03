using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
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
// UC-04 — Show redirects non-member (new behavior replacing Forbid)
// UC-19  — Leave a Forum
// =============================================================================

public class ForumLeaveTests
{
    // -------------------------------------------------------------------------
    // Factory helpers
    // -------------------------------------------------------------------------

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
        Wavelengths.Core.Data.AppDbContext db,
        string userId = "user-1",
        UserManager<ApplicationUser>? userManager = null,
        IHubContext<ChatHub>? hubContext = null)
    {
        userManager ??= BuildUserManager(userId);
        hubContext ??= BuildHubContext();

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var tempDataProvider = Substitute.For<ITempDataProvider>();
        tempDataProvider.LoadTempData(Arg.Any<HttpContext>())
            .Returns(new Dictionary<string, object?>());
        var tempData = new TempDataDictionary(new DefaultHttpContext(), tempDataProvider);

        var spotify = Substitute.For<ISpotifyService>();

        var controller = new ForumsController(db, userManager, hubContext, spotify)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal },
            },
            TempData = tempData,
        };

        return controller;
    }

    // Seed a forum with an owner member row. Returns the forum id.
    private static async Task<int> SeedForumAsync(
        Wavelengths.Core.Data.AppDbContext db,
        string ownerId = "owner-1",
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
    // UC-04 — Show redirects non-member
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task Show_WhenUserIsMember_ReturnsViewWithForumDetail()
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

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Show(forumId);

        // Assert — member can view the forum normally
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ForumDetailViewModel>(view.Model);
        Assert.Equal(forumId, vm.Id);
    }

    // --- Exception ---

    [Fact]
    public async Task Show_WhenUserIsNotMember_RedirectsToIndexWithError()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        // Act — outsider is not a member of this forum
        using var act = database.CreateContext();
        var controller = BuildController(act, "outsider-1");
        var result = await controller.Show(forumId);

        // Assert — redirect to Index with TempData["Error"]
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Index), redirect.ActionName);
        Assert.Equal("You are not a member of that forum.", controller.TempData["Error"]);
    }

    // --- Error ---

    [Fact]
    public async Task Show_WhenForumDoesNotExist_ReturnsNotFound()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db, "user-1");

        // Act
        var result = await controller.Show(9999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }

    // ==========================================================================
    // UC-19 — Leave a Forum
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task LeaveForum_WhenNonOwnerMember_RemovesMemberAndRedirectsToIndex()
    {
        // Arrange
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

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "member-1",
            BuildUserManager("member-1", new ApplicationUser { Id = "member-1", UserName = "member" }));
        var result = await controller.LeaveForum(forumId);

        // Assert — redirect to Index with TempData["Success"]
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Index), redirect.ActionName);
        Assert.Contains("left", controller.TempData["Success"]!.ToString(), StringComparison.OrdinalIgnoreCase);

        // Member row is gone
        using var verify = database.CreateContext();
        Assert.False(verify.ForumMembers.Any(m => m.UserId == "member-1" && m.ForumId == forumId));
    }

    [Fact]
    public async Task LeaveForum_WhenNonOwnerMember_BroadcastsMemberLeftToGroup()
    {
        // Arrange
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

        // Arrange — capture the hub context so we can assert on it
        using var act = database.CreateContext();
        var hubContext = BuildHubContext();
        var userManager = BuildUserManager("member-1",
            new ApplicationUser { Id = "member-1", UserName = "member" });
        var controller = BuildController(act, "member-1", userManager, hubContext);

        // Act
        await controller.LeaveForum(forumId);

        // Assert — MemberLeft was sent to the correct group
        await hubContext.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("MemberLeft", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // --- Exceptions ---

    [Fact]
    public async Task LeaveForum_WhenOwnerTriesToLeave_RedirectsToShowWithError()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        // Act — owner tries to leave their own forum
        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1",
            BuildUserManager("owner-1", new ApplicationUser { Id = "owner-1", UserName = "owner" }));
        var result = await controller.LeaveForum(forumId);

        // Assert — redirect to Show with TempData["Error"]
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);
        Assert.Equal(forumId, redirect.RouteValues!["id"]);
        Assert.Equal(
            "You cannot leave a forum you own. Delete it instead.",
            controller.TempData["Error"]);

        // Owner is still a member
        using var verify = database.CreateContext();
        Assert.True(verify.ForumMembers.Any(m => m.UserId == "owner-1" && m.ForumId == forumId));
    }

    [Fact]
    public async Task LeaveForum_WhenUserIsNotAMember_RedirectsToIndexWithNoError()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        // Act — a non-member who is not the owner either
        using var act = database.CreateContext();
        var controller = BuildController(act, "outsider-1",
            BuildUserManager("outsider-1", new ApplicationUser { Id = "outsider-1", UserName = "outsider" }));
        var result = await controller.LeaveForum(forumId);

        // Assert — quietly redirect to Index, no error set
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Index), redirect.ActionName);
        Assert.False(controller.TempData.ContainsKey("Error"));
    }

    // --- Error ---

    [Fact]
    public async Task LeaveForum_WhenForumDoesNotExist_ReturnsNotFound()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db, "user-1");

        // Act
        var result = await controller.LeaveForum(9999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }
}
