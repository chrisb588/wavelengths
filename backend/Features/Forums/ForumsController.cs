using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Data;
using Wavelengths.Core.Identity;

namespace Wavelengths.Features.Forums;

[Authorize]
public class ForumsController(
    AppDbContext db,
    UserManager<ApplicationUser> userManager) : Controller
{
    // GET /Forums — list all forums with member count and genre tags
    public async Task<IActionResult> Index()
    {
        var forums = await db.Forums
            .AsNoTracking()
            .Select(f => new ForumSummaryViewModel
            {
                Id = f.Id,
                Name = f.Name,
                Description = f.Description,
                MemberCount = f.Members.Count,
                MaxCapacity = f.MaxCapacity,
                GenreNames = f.ForumGenres
                    .Select(fg => fg.Genre.Name)
                    .ToList(),
                CreatedAt = f.CreatedAt,
            })
            .ToListAsync();

        return View(forums);
    }

    // GET /Forums/Create — show empty create form
    public async Task<IActionResult> Create()
    {
        var genres = await db.Genres.AsNoTracking().OrderBy(g => g.Name).ToListAsync();
        return View(new CreateForumViewModel { AvailableGenres = genres });
    }

    // POST /Forums/Create — validate, persist, redirect
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateForumViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.AvailableGenres = await db.Genres.AsNoTracking().OrderBy(g => g.Name).ToListAsync();
            return View(vm);
        }

        var userId = userManager.GetUserId(User)!;

        var forum = new Forum
        {
            Name = vm.Name,
            Description = vm.Description,
            MaxCapacity = vm.MaxCapacity!.Value,
            OwnerId = userId,
            CreatedAt = DateTime.UtcNow,
        };

        // Attach selected genres
        if (vm.SelectedGenreIds.Count > 0)
        {
            forum.ForumGenres = vm.SelectedGenreIds
                .Select(gid => new ForumGenre { GenreId = gid })
                .ToList();
        }

        db.Forums.Add(forum);
        await db.SaveChangesAsync();

        // Add creator as Owner member
        db.ForumMembers.Add(new ForumMember
        {
            ForumId = forum.Id,
            UserId = userId,
            Role = MemberRole.Owner,
            JoinedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }
}
