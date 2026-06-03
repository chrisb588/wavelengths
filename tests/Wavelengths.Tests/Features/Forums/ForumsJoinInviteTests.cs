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
// UC-14: Browse and Filter Forums
// UC-15: Request to Join a Forum
// UC-06: Share a Forum Invite Link
// UC-07: Join a Forum via Invite
// UC-08: View Forum Members
// =============================================================================

public class ForumsJoinInviteTests
{
    // -------------------------------------------------------------------------
    // Factory helpers
    // -------------------------------------------------------------------------

    private static UserManager<ApplicationUser> BuildUserManager(string userId = "user-1")
    {
        var store = Substitute.For<IUserStore<ApplicationUser>>();
        var manager = Substitute.For<UserManager<ApplicationUser>>(
            store, null, null, null, null, null, null, null, null);

        manager.GetUserId(Arg.Any<ClaimsPrincipal>()).Returns(userId);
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

        // Minimal UrlHelper so Url.Action() inside Invite() doesn't throw.
        var urlHelper = Substitute.For<IUrlHelper>();
        urlHelper.Action(Arg.Any<UrlActionContext>()).Returns("http://localhost/forums/join/test-code");

        // TempData backed by a real in-memory provider so TempData["key"] works.
        var tempDataProvider = Substitute.For<ITempDataProvider>();
        tempDataProvider.LoadTempData(Arg.Any<HttpContext>()).Returns(new Dictionary<string, object?>());
        var tempData = new TempDataDictionary(new DefaultHttpContext(), tempDataProvider);

        var spotify = Substitute.For<ISpotifyService>();

        var controller = new ForumsController(db, userManager, hubContext, spotify)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal },
            },
            Url = urlHelper,
            TempData = tempData,
        };

        return controller;
    }

    // Seed a forum + owner member (the owner user must already exist in the db).
    // Returns the new forum id.
    private static async Task<int> SeedForumAsync(
        Wavelengths.Core.Data.AppDbContext db,
        string ownerId = "owner-1",
        int maxCapacity = 10,
        string forumName = "Test Forum")
    {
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

    // ==========================================================================
    // UC-14: Browse and Filter Forums
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task Browse_WhenCalled_ShowsAllForumsWithUnjoinedFirst()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });

            var joinedForum = new Forum { Name = "Joined Forum", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            var notJoinedForum = new Forum { Name = "Browse Forum", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.AddRange(joinedForum, notJoinedForum);
            await arrange.SaveChangesAsync();

            // user-1 is a member of joinedForum only
            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = joinedForum.Id,
                UserId = "user-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Browse(null, null);

        // Assert — both forums are returned; unjoined forum comes first
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<BrowseForumsViewModel>(view.Model);
        Assert.Equal(2, vm.Forums.Count);
        Assert.False(vm.Forums[0].IsJoined);  // unjoined first
        Assert.True(vm.Forums[1].IsJoined);   // joined last
        Assert.Equal("Browse Forum", vm.Forums[0].Name);
        Assert.Equal("Joined Forum", vm.Forums[1].Name);
    }

    [Fact]
    public async Task Browse_WhenFilteredByName_ReturnsMatchingForums()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });

            arrange.Forums.AddRange(
                new Forum { Name = "Jazz Club", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow },
                new Forum { Name = "Rock Arena", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow }
            );
            await arrange.SaveChangesAsync();
        }

        // Act — search for "Jazz"
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Browse("Jazz", null);

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<BrowseForumsViewModel>(view.Model);
        Assert.Single(vm.Forums);
        Assert.Equal("Jazz Club", vm.Forums[0].Name);
        Assert.Equal("Jazz", vm.SearchName);
    }

    [Fact]
    public async Task Browse_WhenFilteredByGenre_ReturnsForumsWithThatGenre()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int jazzId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });

            jazzId = arrange.Genres.First(g => g.Name == "Jazz").Id;
            var rockId = arrange.Genres.First(g => g.Name == "Rock").Id;

            var jazzForum = new Forum { Name = "Jazz Heads", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            var rockForum = new Forum { Name = "Rock Arena", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.AddRange(jazzForum, rockForum);
            await arrange.SaveChangesAsync();

            arrange.ForumGenres.Add(new ForumGenre { ForumId = jazzForum.Id, GenreId = jazzId });
            arrange.ForumGenres.Add(new ForumGenre { ForumId = rockForum.Id, GenreId = rockId });
            await arrange.SaveChangesAsync();
        }

        // Act — filter by Jazz genre
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Browse(null, jazzId);

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<BrowseForumsViewModel>(view.Model);
        Assert.Single(vm.Forums);
        Assert.Equal("Jazz Heads", vm.Forums[0].Name);
        Assert.Equal(jazzId, vm.SelectedGenreId);
    }

    [Fact]
    public async Task Browse_WhenFilteredByNameAndGenre_ReturnsOnlyMatchingForums()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int jazzId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });

            jazzId = arrange.Genres.First(g => g.Name == "Jazz").Id;
            var rockId = arrange.Genres.First(g => g.Name == "Rock").Id;

            var jazzClub = new Forum { Name = "Jazz Club", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            var jazzRock = new Forum { Name = "Jazz Rock Fusion", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.AddRange(jazzClub, jazzRock);
            await arrange.SaveChangesAsync();

            // jazzClub has Jazz genre; jazzRock has Rock genre
            arrange.ForumGenres.Add(new ForumGenre { ForumId = jazzClub.Id, GenreId = jazzId });
            arrange.ForumGenres.Add(new ForumGenre { ForumId = jazzRock.Id, GenreId = rockId });
            await arrange.SaveChangesAsync();
        }

        // Act — name contains "Jazz" AND genre = Jazz
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Browse("Jazz", jazzId);

        // Assert — only Jazz Club matches both filters
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<BrowseForumsViewModel>(view.Model);
        Assert.Single(vm.Forums);
        Assert.Equal("Jazz Club", vm.Forums[0].Name);
    }

    // --- Exception ---

    [Fact]
    public async Task Browse_WhenNoForumsMatchFilters_ReturnsEmptyList()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            arrange.Forums.Add(new Forum { Name = "Rock Arena", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        // Act — search for a name that doesn't exist
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Browse("NonExistent", null);

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<BrowseForumsViewModel>(view.Model);
        Assert.Empty(vm.Forums);
    }

    // ==========================================================================
    // UC-15: Request to Join a Forum
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task RequestJoin_HappyPath_CreatesJoinRequest()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        await controller.RequestJoin(forumId);

        // Assert — a pending join request exists
        using var verify = database.CreateContext();
        var req = Assert.Single(verify.JoinRequests);
        Assert.Equal(forumId, req.ForumId);
        Assert.Equal("user-1", req.UserId);
        Assert.Equal(JoinRequestStatus.Pending, req.Status);
    }

    [Fact]
    public async Task ApproveRequest_HappyPath_AddsMemberAndMarksApproved()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId, requestId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            var joinReq = new JoinRequest
            {
                ForumId = forumId,
                UserId = "user-1",
                Status = JoinRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            };
            arrange.JoinRequests.Add(joinReq);
            await arrange.SaveChangesAsync();
            requestId = joinReq.Id;
        }

        // Act — owner approves
        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1");
        await controller.ApproveRequest(requestId);

        // Assert
        using var verify = database.CreateContext();
        Assert.Equal(JoinRequestStatus.Approved, verify.JoinRequests.Single().Status);
        Assert.True(verify.ForumMembers.Any(m => m.UserId == "user-1" && m.ForumId == forumId));
    }

    [Fact]
    public async Task DeclineRequest_HappyPath_MarksDeclinedAndDoesNotAddMember()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId, requestId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            var joinReq = new JoinRequest
            {
                ForumId = forumId,
                UserId = "user-1",
                Status = JoinRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            };
            arrange.JoinRequests.Add(joinReq);
            await arrange.SaveChangesAsync();
            requestId = joinReq.Id;
        }

        // Act — owner declines
        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1");
        await controller.DeclineRequest(requestId);

        // Assert
        using var verify = database.CreateContext();
        Assert.Equal(JoinRequestStatus.Declined, verify.JoinRequests.Single().Status);
        Assert.False(verify.ForumMembers.Any(m => m.UserId == "user-1" && m.ForumId == forumId));
    }

    // --- Exceptions ---

    [Fact]
    public async Task RequestJoin_WhenAlreadyMember_RedirectsToShow()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            // user-1 is already a member
            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "user-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.RequestJoin(forumId);

        // Assert — redirect to Show, no new request created
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);

        using var verify = database.CreateContext();
        Assert.Empty(verify.JoinRequests);
    }

    [Fact]
    public async Task RequestJoin_WhenForumFull_RedirectsToBrowseWithError()
    {
        // Arrange — maxCapacity=1, already filled by the owner
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1", maxCapacity: 1);
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.RequestJoin(forumId);

        // Assert — redirect to Browse with error, no request created
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Browse), redirect.ActionName);
        Assert.Equal("This forum has reached its maximum capacity.", controller.TempData["Error"]);

        using var verify = database.CreateContext();
        Assert.Empty(verify.JoinRequests);
    }

    [Fact]
    public async Task RequestJoin_WhenDuplicatePendingExists_RedirectsToBrowseWithInfo()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.JoinRequests.Add(new JoinRequest
            {
                ForumId = forumId,
                UserId = "user-1",
                Status = JoinRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.RequestJoin(forumId);

        // Assert — still only the original request exists
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Browse), redirect.ActionName);
        Assert.Equal("Your request is already pending approval.", controller.TempData["Info"]);

        using var verify = database.CreateContext();
        Assert.Single(verify.JoinRequests);
    }

    [Fact]
    public async Task ApproveRequest_WhenForumFull_RedirectsToPendingWithError()
    {
        // Arrange — capacity=1; owner already fills the slot
        using var database = new SqliteInMemoryDatabase();

        int forumId, requestId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1", maxCapacity: 1);

            var joinReq = new JoinRequest
            {
                ForumId = forumId,
                UserId = "user-1",
                Status = JoinRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            };
            arrange.JoinRequests.Add(joinReq);
            await arrange.SaveChangesAsync();
            requestId = joinReq.Id;
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1");
        var result = await controller.ApproveRequest(requestId);

        // Assert — PendingRequests redirect with error; no new member row
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.PendingRequests), redirect.ActionName);
        Assert.Equal("Cannot approve: this forum has reached its maximum capacity.", controller.TempData["Error"]);

        using var verify = database.CreateContext();
        Assert.False(verify.ForumMembers.Any(m => m.UserId == "user-1" && m.ForumId == forumId));
    }

    [Fact]
    public async Task ApproveRequest_WhenCallerIsNotOwner_ReturnsForbid()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int requestId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "outsider-1", UserName = "outsider" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            var forumId = await SeedForumAsync(arrange, "owner-1");

            var joinReq = new JoinRequest
            {
                ForumId = forumId,
                UserId = "user-1",
                Status = JoinRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            };
            arrange.JoinRequests.Add(joinReq);
            await arrange.SaveChangesAsync();
            requestId = joinReq.Id;
        }

        // Act — outsider tries to approve
        using var act = database.CreateContext();
        var controller = BuildController(act, "outsider-1");
        var result = await controller.ApproveRequest(requestId);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task DeclineRequest_WhenCallerIsNotOwner_ReturnsForbid()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int requestId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "outsider-1", UserName = "outsider" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            var forumId = await SeedForumAsync(arrange, "owner-1");

            var joinReq = new JoinRequest
            {
                ForumId = forumId,
                UserId = "user-1",
                Status = JoinRequestStatus.Pending,
                CreatedAt = DateTime.UtcNow,
            };
            arrange.JoinRequests.Add(joinReq);
            await arrange.SaveChangesAsync();
            requestId = joinReq.Id;
        }

        // Act — outsider tries to decline
        using var act = database.CreateContext();
        var controller = BuildController(act, "outsider-1");
        var result = await controller.DeclineRequest(requestId);

        Assert.IsType<ForbidResult>(result);
    }

    // ==========================================================================
    // UC-06: Share a Forum Invite Link
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task Invite_WhenMember_ReturnsViewWithInviteCode()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");

            // Pre-seed an invite
            arrange.Invites.Add(new Invite
            {
                ForumId = forumId,
                Code = "existingcode123",
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Invite(forumId);

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<InviteViewModel>(view.Model);
        Assert.Equal("existingcode123", vm.Code);
        Assert.Equal(forumId, vm.ForumId);
    }

    [Fact]
    public async Task Invite_WhenNoInviteExists_AutoCreatesInvite()
    {
        // Arrange — no invite seeded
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
        var result = await controller.Invite(forumId);

        // Assert — invite was auto-created
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<InviteViewModel>(view.Model);
        Assert.False(string.IsNullOrEmpty(vm.Code));

        using var verify = database.CreateContext();
        Assert.Single(verify.Invites, i => i.ForumId == forumId);
    }

    [Fact]
    public async Task Invite_WhenNonExpiredInviteExists_ReusesExistingInvite()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "user-1");

            arrange.Invites.Add(new Invite
            {
                ForumId = forumId,
                Code = "nonexpiredcode",
                ExpiresAt = DateTime.UtcNow.AddDays(7), // not expired
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        await controller.Invite(forumId);

        // Assert — still only one invite (not duplicated), same code
        using var verify = database.CreateContext();
        var invite = Assert.Single(verify.Invites, i => i.ForumId == forumId);
        Assert.Equal("nonexpiredcode", invite.Code);
    }

    // --- Alternative behavior ---

    [Fact]
    public async Task Invite_WhenNonMember_ReturnsForbid()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "outsider-1", UserName = "outsider" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        // Act — outsider (not a member) requests invite page
        using var act = database.CreateContext();
        var controller = BuildController(act, "outsider-1");
        var result = await controller.Invite(forumId);

        Assert.IsType<ForbidResult>(result);
    }

    [Fact]
    public async Task RegenerateInvite_WhenOwner_ReplacesOldInviteWithNew()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        const string oldCode = "oldcode12345678";
        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.Invites.Add(new Invite
            {
                ForumId = forumId,
                Code = oldCode,
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1");
        var result = await controller.RegenerateInvite(forumId);

        // Assert — old invite gone, one new invite with a different code
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Invite), redirect.ActionName);

        using var verify = database.CreateContext();
        var invite = Assert.Single(verify.Invites, i => i.ForumId == forumId);
        Assert.NotEqual(oldCode, invite.Code);
    }

    [Fact]
    public async Task RegenerateInvite_WhenNonOwner_ReturnsForbid()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "member-1", UserName = "member" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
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

        // Act — regular member tries to regenerate
        using var act = database.CreateContext();
        var controller = BuildController(act, "member-1");
        var result = await controller.RegenerateInvite(forumId);

        Assert.IsType<ForbidResult>(result);
    }

    // ==========================================================================
    // UC-07: Join a Forum via Invite
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task JoinGet_WithValidCode_ReturnsJoinConfirmView()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            var forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.Invites.Add(new Invite
            {
                ForumId = forumId,
                Code = "validcode12345678",
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Join("validcode12345678");

        // Assert — shows confirmation page, not an error
        var view = Assert.IsType<ViewResult>(result);
        Assert.IsType<JoinConfirmViewModel>(view.Model);
        Assert.Null(view.ViewName); // default view name (JoinConfirm.cshtml)
    }

    [Fact]
    public async Task JoinPost_WithValidCode_AddsMemberAndRedirectsToShow()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.Invites.Add(new Invite
            {
                ForumId = forumId,
                Code = "validcode12345678",
                CreatedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.JoinPost("validcode12345678");

        // Assert — redirects to Show
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);

        // user-1 is now a member
        using var verify = database.CreateContext();
        Assert.True(verify.ForumMembers.Any(m => m.UserId == "user-1" && m.ForumId == forumId));
    }

    // --- Exceptions ---

    [Fact]
    public async Task JoinGet_WithInvalidCode_ShowsJoinResultError()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");

        // Act — code doesn't exist in db
        var result = await controller.Join("doesnotexist");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("JoinResult", view.ViewName);
        var vm = Assert.IsType<JoinResultViewModel>(view.Model);
        Assert.False(vm.Success);
        Assert.Equal("This invite link is invalid or has expired.", vm.Message);
    }

    [Fact]
    public async Task JoinGet_WithExpiredCode_ShowsJoinResultError()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            var forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.Invites.Add(new Invite
            {
                ForumId = forumId,
                Code = "expiredcode12345",
                ExpiresAt = DateTime.UtcNow.AddDays(-1), // expired yesterday
                CreatedAt = DateTime.UtcNow.AddDays(-8),
            });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Join("expiredcode12345");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("JoinResult", view.ViewName);
        var vm = Assert.IsType<JoinResultViewModel>(view.Model);
        Assert.False(vm.Success);
        Assert.Equal("This invite link is invalid or has expired.", vm.Message);
    }

    [Fact]
    public async Task JoinGet_WhenAlreadyMember_RedirectsToShow()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "user-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            arrange.Invites.Add(new Invite { ForumId = forumId, Code = "somecode123456789", CreatedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Join("somecode123456789");

        // Assert — already a member: just redirect to Show
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);
    }

    [Fact]
    public async Task JoinGet_WhenForumFull_ShowsJoinResultError()
    {
        // Arrange — capacity 1, filled by owner
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            var forumId = await SeedForumAsync(arrange, "owner-1", maxCapacity: 1);

            arrange.Invites.Add(new Invite { ForumId = forumId, Code = "fullforumcode123456", CreatedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.Join("fullforumcode123456");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("JoinResult", view.ViewName);
        var vm = Assert.IsType<JoinResultViewModel>(view.Model);
        Assert.False(vm.Success);
        Assert.Equal("This forum has reached its maximum capacity.", vm.Message);
    }

    [Fact]
    public async Task JoinPost_WhenAlreadyMember_RedirectsToShow()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "user-1",
                Role = MemberRole.Member,
                JoinedAt = DateTime.UtcNow,
            });
            arrange.Invites.Add(new Invite { ForumId = forumId, Code = "somecode987654321", CreatedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.JoinPost("somecode987654321");

        // Assert — idempotent: redirect to Show, no duplicate member row
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);

        using var verify = database.CreateContext();
        Assert.Single(verify.ForumMembers, m => m.UserId == "user-1" && m.ForumId == forumId);
    }

    [Fact]
    public async Task JoinPost_WhenForumFull_ShowsJoinResultError()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "user-1", UserName = "u1" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            var forumId = await SeedForumAsync(arrange, "owner-1", maxCapacity: 1);

            arrange.Invites.Add(new Invite { ForumId = forumId, Code = "fullforumpostcode1", CreatedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "user-1");
        var result = await controller.JoinPost("fullforumpostcode1");

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("JoinResult", view.ViewName);
        var vm = Assert.IsType<JoinResultViewModel>(view.Model);
        Assert.False(vm.Success);
        Assert.Equal("This forum has reached its maximum capacity.", vm.Message);
    }

    // ==========================================================================
    // UC-08: View Forum Members
    // ==========================================================================

    // --- Expected behavior ---

    [Fact]
    public async Task Members_WhenMember_ReturnsViewWithMemberList()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner", DisplayName = "Owner" },
                new ApplicationUser { Id = "member-1", UserName = "member", DisplayName = "Member" });
            await arrange.SaveChangesAsync();

            var forum = new Forum { Name = "Test Forum", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.AddRange(
                new ForumMember { ForumId = forumId, UserId = "owner-1", Role = MemberRole.Owner, JoinedAt = DateTime.UtcNow.AddDays(-2) },
                new ForumMember { ForumId = forumId, UserId = "member-1", Role = MemberRole.Member, JoinedAt = DateTime.UtcNow.AddDays(-1) }
            );
            await arrange.SaveChangesAsync();
        }

        // Act — member views the list
        using var act = database.CreateContext();
        var controller = BuildController(act, "member-1");
        var result = await controller.Members(forumId);

        // Assert
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<MembersViewModel>(view.Model);
        Assert.Equal(2, vm.Members.Count);
    }

    [Fact]
    public async Task Members_WhenMembersExist_ListOrderedByRoleThenJoinedDate()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        var t1 = DateTime.UtcNow.AddDays(-3);
        var t2 = DateTime.UtcNow.AddDays(-2);
        var t3 = DateTime.UtcNow.AddDays(-1);

        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "owner-1", UserName = "owner", DisplayName = "Owner" },
                new ApplicationUser { Id = "member-a", UserName = "memberA", DisplayName = "A" },
                new ApplicationUser { Id = "member-b", UserName = "memberB", DisplayName = "B" });
            await arrange.SaveChangesAsync();

            var forum = new Forum { Name = "Ordered Forum", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = t1 };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            // member-b joined before member-a but both have Member role
            arrange.ForumMembers.AddRange(
                new ForumMember { ForumId = forumId, UserId = "owner-1", Role = MemberRole.Owner, JoinedAt = t1 },
                new ForumMember { ForumId = forumId, UserId = "member-b", Role = MemberRole.Member, JoinedAt = t2 },
                new ForumMember { ForumId = forumId, UserId = "member-a", Role = MemberRole.Member, JoinedAt = t3 }
            );
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act, "owner-1");
        var result = await controller.Members(forumId);

        // Assert — Owner first, then members by JoinedAt ascending
        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<MembersViewModel>(view.Model);
        Assert.Equal(3, vm.Members.Count);
        Assert.Equal(MemberRole.Owner, vm.Members[0].Role);
        Assert.Equal("member-b", vm.Members[1].UserId);
        Assert.Equal("member-a", vm.Members[2].UserId);
    }

    // --- Alternative behavior ---

    [Fact]
    public async Task Members_WhenNonMember_ReturnsForbid()
    {
        // Arrange
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            arrange.Users.AddRange(
                new ApplicationUser { Id = "outsider-1", UserName = "outsider" },
                new ApplicationUser { Id = "owner-1", UserName = "owner" });
            await arrange.SaveChangesAsync();
            forumId = await SeedForumAsync(arrange, "owner-1");
        }

        // Act — outsider who is not a member
        using var act = database.CreateContext();
        var controller = BuildController(act, "outsider-1");
        var result = await controller.Members(forumId);

        Assert.IsType<ForbidResult>(result);
    }
}
