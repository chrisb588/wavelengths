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
// UC-03: Create a Chat Forum  &  UC-17: Delete a Forum
// =============================================================================

public class ForumCreateDeleteTests
{
    // -----------------------------------------------------------------------
    // Factory helpers (mirrors ForumsControllerTests conventions)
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
        manager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);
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

        var spotify = Substitute.For<ISpotifyService>();

        var tempDataProvider = Substitute.For<ITempDataProvider>();
        tempDataProvider.LoadTempData(Arg.Any<HttpContext>())
            .Returns(new Dictionary<string, object?>());

        var controller = new ForumsController(db, userManager, hubContext, spotify)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal },
            },
            TempData = new TempDataDictionary(new DefaultHttpContext(), tempDataProvider),
        };

        return controller;
    }

    // Seed a user + forum + single owner-member, returns the forum Id.
    private static async Task<int> SeedForumWithOwnerAsync(
        Wavelengths.Core.Data.AppDbContext db,
        string ownerId = "owner-1",
        string forumName = "Test Forum",
        int maxCapacity = 10)
    {
        var owner = new ApplicationUser { Id = ownerId, UserName = ownerId };
        db.Users.Add(owner);

        var forum = new Forum
        {
            Name = forumName,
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

    // =======================================================================
    // UC-03 — GET Create
    // =======================================================================

    [Fact]
    public async Task Create_Get_ReturnsViewWithAvailableGenres()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);

        // Act
        var result = await controller.Create();

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<CreateForumViewModel>(view.Model);
        // Seed data in OnModelCreating adds 10 genres
        Assert.NotEmpty(model.AvailableGenres);
    }

    // =======================================================================
    // UC-03 — POST Create  (Expected behavior)
    // =======================================================================

    [Fact]
    public async Task Create_WithValidData_CreatesForum_AddsOwnerAsMember_RedirectsToShow()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");

        var vm = new CreateForumViewModel
        {
            Name = "Jazz Heads",
            Description = "All about jazz",
            MaxCapacity = 20,
        };

        // Act
        var result = await controller.Create(vm);

        // Assert — redirect
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);
        Assert.NotNull(redirect.RouteValues);
        Assert.True(redirect.RouteValues!.ContainsKey("id"));

        // Assert — DB state via a fresh context
        using var verify = database.CreateContext();
        var forum = Assert.Single(verify.Forums);
        Assert.Equal("Jazz Heads", forum.Name);
        Assert.Equal("All about jazz", forum.Description);
        Assert.Equal(20, forum.MaxCapacity);
        Assert.Equal("user-1", forum.OwnerId);

        var member = Assert.Single(verify.ForumMembers);
        Assert.Equal(forum.Id, member.ForumId);
        Assert.Equal("user-1", member.UserId);
        Assert.Equal(MemberRole.Owner, member.Role);
    }

    [Fact]
    public async Task Create_WithGenreIds_AttachesForumGenres()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
        }

        int jazzId, popId;
        using (var seed = database.CreateContext())
        {
            jazzId = seed.Genres.First(g => g.Name == "Jazz").Id;
            popId  = seed.Genres.First(g => g.Name == "Pop").Id;
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");

        var vm = new CreateForumViewModel
        {
            Name = "Multi-Genre",
            MaxCapacity = 10,
            SelectedGenreIds = [jazzId, popId],
        };

        // Act
        await controller.Create(vm);

        // Assert
        using var verify = database.CreateContext();
        var forum = Assert.Single(verify.Forums);
        var genreIds = verify.ForumGenres
            .Where(fg => fg.ForumId == forum.Id)
            .Select(fg => fg.GenreId)
            .ToList();

        Assert.Contains(jazzId, genreIds);
        Assert.Contains(popId, genreIds);
        Assert.Equal(2, genreIds.Count);
    }

    // =======================================================================
    // UC-03 — POST Create  (Exceptions)
    // =======================================================================

    [Fact]
    public async Task Create_WhenNameEmpty_ReturnsViewWithoutPersisting()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);
        controller.ModelState.AddModelError("Name", "The Name field is required.");

        // Act
        var result = await controller.Create(new CreateForumViewModel
        {
            Name = string.Empty,
            MaxCapacity = 10,
        });

        // Assert
        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);

        using var verify = database.CreateContext();
        Assert.Empty(verify.Forums);
    }

    [Fact]
    public async Task Create_WhenMaxCapacityMissing_ReturnsViewWithoutPersisting()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);
        controller.ModelState.AddModelError("MaxCapacity", "The MaxCapacity field is required.");

        // Act
        var result = await controller.Create(new CreateForumViewModel
        {
            Name = "My Forum",
            MaxCapacity = null,
        });

        // Assert
        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);

        using var verify = database.CreateContext();
        Assert.Empty(verify.Forums);
    }

    [Theory]
    [InlineData(51)]
    [InlineData(100)]
    public async Task Create_WhenMaxCapacityExceeds50_ReturnsViewWithoutPersisting(int capacity)
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);
        controller.ModelState.AddModelError("MaxCapacity",
            "Max capacity must be between 1 and 50.");

        // Act
        var result = await controller.Create(new CreateForumViewModel
        {
            Name = "Big Forum",
            MaxCapacity = capacity,
        });

        // Assert
        Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);

        using var verify = database.CreateContext();
        Assert.Empty(verify.Forums);
    }

    // =======================================================================
    // UC-17 — Delete (Expected behavior)
    // =======================================================================

    [Fact]
    public async Task Delete_ByOwner_WithNoOtherMembers_DeletesForumAndRedirectsToIndex()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            forumId = await SeedForumWithOwnerAsync(arrange, "owner-1");
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1");

        // Act
        var result = await controller.Delete(forumId);

        // Assert
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Index), redirect.ActionName);

        using var verify = database.CreateContext();
        Assert.Empty(verify.Forums);
        Assert.Empty(verify.ForumMembers);
    }

    // =======================================================================
    // UC-17 — Delete (Exceptions)
    // =======================================================================

    [Fact]
    public async Task Delete_WhenOtherMembersExist_SetsTempDataErrorAndRedirectsToShow()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            forumId = await SeedForumWithOwnerAsync(arrange, "owner-1");

            // Add a second member so deletion should be blocked
            var secondUser = new ApplicationUser { Id = "member-2", UserName = "member2" };
            arrange.Users.Add(secondUser);
            await arrange.SaveChangesAsync();

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "member-2",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1");

        // Act
        var result = await controller.Delete(forumId);

        // Assert — redirects back to Show (not Index)
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);

        // Error is surfaced via TempData
        Assert.Equal(
            "You can only delete a forum when you are the only member.",
            controller.TempData["Error"]);

        // Forum still exists
        using var verify = database.CreateContext();
        Assert.Single(verify.Forums);
    }

    [Fact]
    public async Task Delete_ByNonOwner_ReturnsForbid()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            forumId = await SeedForumWithOwnerAsync(arrange, "owner-1");

            // Add non-owner user as a regular member
            var otherUser = new ApplicationUser { Id = "other-1", UserName = "other" };
            arrange.Users.Add(otherUser);
            await arrange.SaveChangesAsync();

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "other-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act as non-owner
        using var act = database.CreateContext();
        var controller = BuildController(act, "other-1");

        var result = await controller.Delete(forumId);

        // Assert
        Assert.IsType<ForbidResult>(result);

        // Forum still exists
        using var verify = database.CreateContext();
        Assert.Single(verify.Forums);
    }

    [Fact]
    public async Task Delete_WithNonExistentForumId_ReturnsNotFound()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db, "user-1");

        // Act
        var result = await controller.Delete(99999);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }
}
