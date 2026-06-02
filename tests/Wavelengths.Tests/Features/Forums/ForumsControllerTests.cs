using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Wavelengths.Core.Identity;
using Wavelengths.Features.Forums;
using Wavelengths.Tests.Infrastructure;
using System.Security.Claims;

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

    private static ForumsController BuildController(
        Wavelengths.Core.Data.AppDbContext db,
        UserManager<ApplicationUser>? userManager = null,
        string userId = "user-1")
    {
        userManager ??= BuildUserManager(userId);

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, userId)], "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var controller = new ForumsController(db, userManager)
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
    public async Task CreatePost_ValidInput_RedirectsToIndex()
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
        Assert.Equal(nameof(ForumsController.Index), redirect.ActionName);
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
}
