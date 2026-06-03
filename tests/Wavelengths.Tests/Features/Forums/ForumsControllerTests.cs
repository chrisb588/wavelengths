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

public class ForumsControllerTests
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
        manager.GetUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(user);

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
        UserManager<ApplicationUser>? userManager = null,
        string userId = "user-1",
        IHubContext<ChatHub>? hubContext = null)
    {
        userManager ??= BuildUserManager(userId);
        hubContext ??= BuildHubContext();

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var spotify = Substitute.For<ISpotifyService>();

        var controller = new ForumsController(db, userManager, hubContext, spotify)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = principal },
            },
        };

        return controller;
    }

    // =======================================================================
    // Index — expected behavior
    // =======================================================================

    [Fact]
    public async Task Index_WhenNoForums_ReturnsEmptyList()
    {
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);

        var result = await controller.Index();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<IReadOnlyList<ForumSummaryViewModel>>(view.Model);
        Assert.Empty(model);
    }

    [Fact]
    public async Task Index_WhenForumsExist_ReturnsForumsWithMemberCountAndGenres()
    {
        using var database = new SqliteInMemoryDatabase();

        // Arrange — seed a user, forum, member, and genre via a separate context
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1" };
            arrange.Users.Add(user);

            var genre = new Genre { Id = 100, Name = "TestGenre" };
            arrange.Genres.Add(genre);

            var forum = new Forum
            {
                Name = "Chill Beats",
                Description = "Lo-fi vibes",
                MaxCapacity = 20,
                OwnerId = "user-1",
                CreatedAt = DateTime.UtcNow,
            };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forum.Id,
                UserId = "user-1",
                Role = MemberRole.Owner,
                JoinedAt = DateTime.UtcNow,
            });
            arrange.ForumGenres.Add(new ForumGenre { ForumId = forum.Id, GenreId = 100 });
            await arrange.SaveChangesAsync();
        }

        // Act
        using var act = database.CreateContext();
        var controller = BuildController(act);
        var result = await controller.Index();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsAssignableFrom<IReadOnlyList<ForumSummaryViewModel>>(view.Model);

        Assert.Single(model);
        var summary = model[0];
        Assert.Equal("Chill Beats", summary.Name);
        Assert.Equal(1, summary.MemberCount);
        Assert.Contains("TestGenre", summary.GenreNames);
    }

    // =======================================================================
    // Create GET — expected behavior
    // =======================================================================

    [Fact]
    public async Task CreateGet_ReturnsViewWithAvailableGenres()
    {
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);

        var result = await controller.Create();

        var view = Assert.IsType<ViewResult>(result);
        var model = Assert.IsType<CreateForumViewModel>(view.Model);
        // Seed data contains 10 genres
        Assert.NotEmpty(model.AvailableGenres);
    }

    // =======================================================================
    // Create POST — expected behavior
    // =======================================================================

    [Fact]
    public async Task CreatePost_ValidInput_CreatesForumAndAddsOwnerAsMember()
    {
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        var vm = new CreateForumViewModel
        {
            Name = "My Forum",
            Description = "A test forum",
            MaxCapacity = 10,
        };
        await controller.Create(vm);

        using var assert = database.CreateContext();
        var forum = assert.Forums.Single();
        Assert.Equal("My Forum", forum.Name);
        Assert.Equal("user-1", forum.OwnerId);

        var member = assert.ForumMembers.Single();
        Assert.Equal(forum.Id, member.ForumId);
        Assert.Equal("user-1", member.UserId);
        Assert.Equal(MemberRole.Owner, member.Role);
    }

    [Fact]
    public async Task CreatePost_AfterSuccess_RedirectsToShow()
    {
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        var vm = new CreateForumViewModel
        {
            Name = "My Forum",
            MaxCapacity = 10,
        };
        var result = await controller.Create(vm);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Show), redirect.ActionName);
        Assert.NotNull(redirect.RouteValues);
        Assert.True(redirect.RouteValues!.ContainsKey("id"));
    }

    [Fact]
    public async Task CreatePost_EmptyName_ReturnsViewWithModelError()
    {
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);
        controller.ModelState.AddModelError("Name", "The Name field is required.");

        var vm = new CreateForumViewModel { Name = string.Empty, MaxCapacity = 5 };
        var result = await controller.Create(vm);

        var view = Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.True(controller.ModelState.ContainsKey("Name"));
    }

    [Fact]
    public async Task CreatePost_ZeroMaxCapacity_ReturnsViewWithModelError()
    {
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);
        controller.ModelState.AddModelError("MaxCapacity", "Max capacity must be at least 1.");

        var vm = new CreateForumViewModel { Name = "Forum", MaxCapacity = 0 };
        var result = await controller.Create(vm);

        var view = Assert.IsType<ViewResult>(result);
        Assert.False(controller.ModelState.IsValid);
        Assert.True(controller.ModelState.ContainsKey("MaxCapacity"));
    }

    [Fact]
    public async Task CreatePost_WithGenres_AttachesSelectedGenres()
    {
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            await arrange.SaveChangesAsync();
        }

        // Get seeded genre ids (seeded in OnModelCreating)
        int popId, rockId;
        using (var seed = database.CreateContext())
        {
            popId  = seed.Genres.First(g => g.Name == "Pop").Id;
            rockId = seed.Genres.First(g => g.Name == "Rock").Id;
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        var vm = new CreateForumViewModel
        {
            Name = "Genre Forum",
            MaxCapacity = 10,
            SelectedGenreIds = [popId, rockId],
        };
        await controller.Create(vm);

        using var assert = database.CreateContext();
        var forum = assert.Forums.Single();
        var genreIds = assert.ForumGenres
            .Where(fg => fg.ForumId == forum.Id)
            .Select(fg => fg.GenreId)
            .ToList();

        Assert.Contains(popId, genreIds);
        Assert.Contains(rockId, genreIds);
    }

    // =======================================================================
    // Show — UC-04
    // =======================================================================

    [Fact]
    public async Task Show_WhenForumDoesNotExist_ReturnsNotFound()
    {
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();
        var controller = BuildController(db);

        var result = await controller.Show(999);

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task Show_WhenUserIsNotMember_RedirectsToIndexWithError()
    {
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var owner = new ApplicationUser { Id = "owner-1", UserName = "owner" };
            arrange.Users.Add(owner);

            var forum = new Forum
            {
                Name = "Private Forum",
                MaxCapacity = 10,
                OwnerId = "owner-1",
                CreatedAt = DateTime.UtcNow,
            };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "owner-1",
                Role = MemberRole.Owner,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        // Act as "outsider" who is not a member
        using var act = database.CreateContext();

        var tempDataProvider = Substitute.For<ITempDataProvider>();
        tempDataProvider.LoadTempData(Arg.Any<HttpContext>()).Returns(new Dictionary<string, object?>());
        var tempData = new TempDataDictionary(new DefaultHttpContext(), tempDataProvider);

        var controller = BuildController(act, userId: "outsider-1");
        controller.TempData = tempData;

        var result = await controller.Show(forumId);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(nameof(ForumsController.Index), redirect.ActionName);
        Assert.Equal("You are not a member of that forum.", controller.TempData["Error"]);
    }

    [Fact]
    public async Task Show_WhenUserIsMember_ReturnsViewWithForumDetail()
    {
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "User One" };
            arrange.Users.Add(user);

            var forum = new Forum
            {
                Name = "Member Forum",
                Description = "A nice forum",
                MaxCapacity = 15,
                OwnerId = "user-1",
                CreatedAt = DateTime.UtcNow,
            };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "user-1",
                Role = MemberRole.Owner,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        var result = await controller.Show(forumId);

        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ForumDetailViewModel>(view.Model);
        Assert.Equal("Member Forum", vm.Name);
        Assert.Equal("A nice forum", vm.Description);
        Assert.Equal(15, vm.MaxCapacity);
        Assert.Equal(1, vm.MemberCount);
    }

    [Fact]
    public async Task Show_WhenForumHasMessages_ReturnsMessagesOrderedByCreatedAt()
    {
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        var t1 = new DateTime(2025, 1, 1, 10, 0, 0, DateTimeKind.Utc);
        var t2 = new DateTime(2025, 1, 1, 11, 0, 0, DateTimeKind.Utc);

        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" };
            arrange.Users.Add(user);

            var forum = new Forum
            {
                Name = "Chat Forum",
                MaxCapacity = 10,
                OwnerId = "user-1",
                CreatedAt = DateTime.UtcNow,
            };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "user-1",
                Role = MemberRole.Owner,
                JoinedAt = DateTime.UtcNow,
            });
            // Insert messages out of order to verify sorting
            arrange.Messages.Add(new Message
            {
                ForumId = forumId,
                SenderId = "user-1",
                Content = "Second message",
                CreatedAt = t2,
            });
            arrange.Messages.Add(new Message
            {
                ForumId = forumId,
                SenderId = "user-1",
                Content = "First message",
                CreatedAt = t1,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        var result = await controller.Show(forumId);

        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ForumDetailViewModel>(view.Model);
        Assert.Equal(2, vm.Messages.Count);
        Assert.Equal("First message", vm.Messages[0].Content);
        Assert.Equal("Second message", vm.Messages[1].Content);
        Assert.Equal("Alice", vm.Messages[0].SenderDisplayName);
    }

    [Fact]
    public async Task Show_WhenForumHasNoMessages_ReturnsEmptyMessageList()
    {
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1" };
            arrange.Users.Add(user);

            var forum = new Forum
            {
                Name = "Empty Forum",
                MaxCapacity = 10,
                OwnerId = "user-1",
                CreatedAt = DateTime.UtcNow,
            };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "user-1",
                Role = MemberRole.Owner,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var controller = BuildController(act, userId: "user-1");

        var result = await controller.Show(forumId);

        var view = Assert.IsType<ViewResult>(result);
        var vm = Assert.IsType<ForumDetailViewModel>(view.Model);
        Assert.Empty(vm.Messages);
    }
}

// =============================================================================
// ChatHub tests — UC-05
// =============================================================================

public class ChatHubTests
{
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

    private static ChatHub BuildChatHub(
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

        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, userId) };
        var identity = new ClaimsIdentity(claims, "Test");
        context.User.Returns(new ClaimsPrincipal(identity));

        hub.Context = context;

        return hub;
    }

    // -----------------------------------------------------------------------
    // SendMessage — expected behavior
    // -----------------------------------------------------------------------

    [Fact]
    public async Task SendMessage_WithValidContent_SavesMessageToDb()
    {
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" };
            arrange.Users.Add(user);

            var forum = new Forum
            {
                Name = "Hub Forum",
                MaxCapacity = 10,
                OwnerId = "user-1",
                CreatedAt = DateTime.UtcNow,
            };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.Add(new ForumMember
            {
                ForumId = forumId,
                UserId = "user-1",
                Role = MemberRole.Owner,
                JoinedAt = DateTime.UtcNow,
            });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1", new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
        var hub = BuildChatHub(act, userManager, "user-1");

        await hub.SendMessage(forumId, "Hello, world!");

        using var assert = database.CreateContext();
        var message = assert.Messages.Single();
        Assert.Equal("Hello, world!", message.Content);
        Assert.Equal("user-1", message.SenderId);
        Assert.Equal(forumId, message.ForumId);
    }

    [Fact]
    public async Task SendMessage_WithEmptyContent_DoesNotSaveMessage()
    {
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            var forum = new Forum { Name = "F", MaxCapacity = 10, OwnerId = "user-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            arrange.ForumMembers.Add(new ForumMember { ForumId = forum.Id, UserId = "user-1", Role = MemberRole.Owner, JoinedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var hub = BuildChatHub(act, BuildUserManager(), "user-1");

        await hub.SendMessage(1, "");

        using var assert = database.CreateContext();
        Assert.Empty(assert.Messages);
    }

    [Fact]
    public async Task SendMessage_WithWhitespaceContent_DoesNotSaveMessage()
    {
        using var database = new SqliteInMemoryDatabase();

        using (var arrange = database.CreateContext())
        {
            arrange.Users.Add(new ApplicationUser { Id = "user-1", UserName = "u1" });
            var forum = new Forum { Name = "F", MaxCapacity = 10, OwnerId = "user-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            arrange.ForumMembers.Add(new ForumMember { ForumId = forum.Id, UserId = "user-1", Role = MemberRole.Owner, JoinedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var hub = BuildChatHub(act, BuildUserManager(), "user-1");

        await hub.SendMessage(1, "   ");

        using var assert = database.CreateContext();
        Assert.Empty(assert.Messages);
    }

    [Fact]
    public async Task SendMessage_WhenUserIsNotMember_DoesNotSaveMessage()
    {
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var owner = new ApplicationUser { Id = "owner-1", UserName = "owner" };
            var outsider = new ApplicationUser { Id = "outsider-1", UserName = "outsider" };
            arrange.Users.AddRange(owner, outsider);

            var forum = new Forum { Name = "F", MaxCapacity = 10, OwnerId = "owner-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.Add(new ForumMember { ForumId = forumId, UserId = "owner-1", Role = MemberRole.Owner, JoinedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var hub = BuildChatHub(act, BuildUserManager("outsider-1"), "outsider-1");

        await hub.SendMessage(forumId, "I should not be able to send this");

        using var assert = database.CreateContext();
        Assert.Empty(assert.Messages);
    }

    [Fact]
    public async Task SendMessage_WithValidContent_BroadcastsToForumGroup()
    {
        using var database = new SqliteInMemoryDatabase();

        int forumId;
        using (var arrange = database.CreateContext())
        {
            var user = new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" };
            arrange.Users.Add(user);

            var forum = new Forum { Name = "F", MaxCapacity = 10, OwnerId = "user-1", CreatedAt = DateTime.UtcNow };
            arrange.Forums.Add(forum);
            await arrange.SaveChangesAsync();
            forumId = forum.Id;

            arrange.ForumMembers.Add(new ForumMember { ForumId = forumId, UserId = "user-1", Role = MemberRole.Owner, JoinedAt = DateTime.UtcNow });
            await arrange.SaveChangesAsync();
        }

        using var act = database.CreateContext();
        var userManager = BuildUserManager("user-1", new ApplicationUser { Id = "user-1", UserName = "u1", DisplayName = "Alice" });
        var hub = BuildChatHub(act, userManager, "user-1");

        await hub.SendMessage(forumId, "Broadcast test");

        await hub.Clients.Group($"forum-{forumId}").Received(1)
            .SendCoreAsync("ReceiveMessage", Arg.Any<object?[]>(), Arg.Any<CancellationToken>());
    }

    // -----------------------------------------------------------------------
    // JoinForum — expected behavior
    // -----------------------------------------------------------------------

    [Fact]
    public async Task JoinForum_AddsConnectionToGroup()
    {
        using var database = new SqliteInMemoryDatabase();
        using var db = database.CreateContext();

        var hub = BuildChatHub(db, BuildUserManager(), "user-1");

        await hub.JoinForum(42);

        await hub.Groups.Received(1).AddToGroupAsync("test-connection", "forum-42", Arg.Any<CancellationToken>());
    }
}
