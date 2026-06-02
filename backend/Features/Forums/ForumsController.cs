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
    // GET /Forums — forums the current user has joined or owns
    public async Task<IActionResult> Index()
    {
        var userId = userManager.GetUserId(User)!;

        var forums = await db.Forums
            .AsNoTracking()
            .Where(f => f.Members.Any(m => m.UserId == userId))
            .Select(f => new ForumSummaryViewModel
            {
                Id = f.Id,
                Name = f.Name,
                Description = f.Description,
                MemberCount = f.Members.Count,
                MaxCapacity = f.MaxCapacity,
                GenreNames = f.ForumGenres.Select(fg => fg.Genre.Name).ToList(),
                CreatedAt = f.CreatedAt,
                IsOwner = f.OwnerId == userId,
            })
            .ToListAsync();

        return View(forums);
    }

    // GET /Forums/Browse — all forums the current user has not joined
    public async Task<IActionResult> Browse()
    {
        var userId = userManager.GetUserId(User)!;

        var forums = await db.Forums
            .AsNoTracking()
            .Where(f => !f.Members.Any(m => m.UserId == userId))
            .Select(f => new ForumSummaryViewModel
            {
                Id = f.Id,
                Name = f.Name,
                Description = f.Description,
                MemberCount = f.Members.Count,
                MaxCapacity = f.MaxCapacity,
                GenreNames = f.ForumGenres.Select(fg => fg.Genre.Name).ToList(),
                CreatedAt = f.CreatedAt,
                IsOwner = false,
            })
            .ToListAsync();

        return View(forums);
    }

    // GET /Forums/Create
    public async Task<IActionResult> Create()
    {
        var genres = await db.Genres.AsNoTracking().OrderBy(g => g.Name).ToListAsync();
        return View(new CreateForumViewModel { AvailableGenres = genres });
    }

    // POST /Forums/Create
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

        if (vm.SelectedGenreIds.Count > 0)
        {
            forum.ForumGenres = vm.SelectedGenreIds
                .Select(gid => new ForumGenre { GenreId = gid })
                .ToList();
        }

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

        return RedirectToAction(nameof(Show), new { id = forum.Id });
    }

    // GET /Forums/Show/{id}
    public async Task<IActionResult> Show(int id)
    {
        var forum = await db.Forums
            .AsNoTracking()
            .Include(f => f.ForumGenres).ThenInclude(fg => fg.Genre)
            .Include(f => f.Members)
            .Include(f => f.Messages).ThenInclude(m => m.Sender)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();

        var userId = userManager.GetUserId(User)!;
        var isMember = forum.Members.Any(m => m.UserId == userId);
        if (!isMember) return Forbid();

        var vm = new ForumDetailViewModel
        {
            Id = forum.Id,
            Name = forum.Name,
            Description = forum.Description,
            MemberCount = forum.Members.Count,
            MaxCapacity = forum.MaxCapacity,
            GenreNames = forum.ForumGenres.Select(fg => fg.Genre.Name).ToList(),
            Messages = forum.Messages
                .OrderBy(m => m.CreatedAt)
                .Select(m => new MessageViewModel
                {
                    Id = m.Id,
                    SenderDisplayName = m.Sender.DisplayName ?? m.Sender.UserName ?? "Unknown",
                    Content = m.Content ?? string.Empty,
                    CreatedAt = m.CreatedAt,
                })
                .ToList(),
            CreatedAt = forum.CreatedAt,
            IsOwner = forum.OwnerId == userId,
        };

        return View(vm);
    }

    // GET /Forums/Edit/{id}
    public async Task<IActionResult> Edit(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .Include(f => f.ForumGenres)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();
        if (forum.OwnerId != userId) return Forbid();

        var genres = await db.Genres.AsNoTracking().OrderBy(g => g.Name).ToListAsync();

        return View(new EditForumViewModel
        {
            Id = forum.Id,
            Name = forum.Name,
            Description = forum.Description,
            MaxCapacity = forum.MaxCapacity,
            SelectedGenreIds = forum.ForumGenres.Select(fg => fg.GenreId).ToList(),
            AvailableGenres = genres,
        });
    }

    // POST /Forums/Edit/{id}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditForumViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            vm.AvailableGenres = await db.Genres.AsNoTracking().OrderBy(g => g.Name).ToListAsync();
            return View(vm);
        }

        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .Include(f => f.ForumGenres)
            .Include(f => f.Members)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();
        if (forum.OwnerId != userId) return Forbid();

        if (vm.MaxCapacity!.Value < forum.Members.Count)
        {
            ModelState.AddModelError(nameof(vm.MaxCapacity),
                $"Max capacity cannot be less than the current member count ({forum.Members.Count}).");
            vm.AvailableGenres = await db.Genres.AsNoTracking().OrderBy(g => g.Name).ToListAsync();
            return View(vm);
        }

        forum.Name = vm.Name;
        forum.Description = vm.Description;
        forum.MaxCapacity = vm.MaxCapacity.Value;

        db.ForumGenres.RemoveRange(forum.ForumGenres);
        if (vm.SelectedGenreIds.Count > 0)
        {
            db.ForumGenres.AddRange(vm.SelectedGenreIds
                .Select(gid => new ForumGenre { ForumId = forum.Id, GenreId = gid }));
        }

        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Show), new { id = forum.Id });
    }

    // POST /Forums/Delete/{id}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .Include(f => f.Members)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();
        if (forum.OwnerId != userId) return Forbid();

        if (forum.Members.Count > 1)
        {
            TempData["Error"] = "You can only delete a forum when you are the only member.";
            return RedirectToAction(nameof(Show), new { id });
        }

        db.Forums.Remove(forum);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
