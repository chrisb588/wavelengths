using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Data;
using Wavelengths.Core.Identity;
using Wavelengths.Core.Services;

namespace Wavelengths.Features.Forums;

[Authorize]
public class ForumsController(
    AppDbContext db,
    UserManager<ApplicationUser> userManager,
    IHubContext<ChatHub> hubContext,
    ISpotifyService spotify) : Controller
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
                PendingRequestCount = f.OwnerId == userId
                    ? f.JoinRequests.Count(jr => jr.Status == JoinRequestStatus.Pending)
                    : 0,
            })
            .ToListAsync();

        return View(forums);
    }

    // GET /Forums/Browse?name=&genreId=
    public async Task<IActionResult> Browse(string? name, int? genreId)
    {
        var userId = userManager.GetUserId(User)!;

        var query = db.Forums.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(name))
            query = query.Where(f => f.Name.Contains(name));

        if (genreId.HasValue)
            query = query.Where(f => f.ForumGenres.Any(fg => fg.GenreId == genreId.Value));

        var forums = await query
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
                IsJoined = f.Members.Any(m => m.UserId == userId),
                HasPendingRequest = f.JoinRequests
                    .Any(jr => jr.UserId == userId && jr.Status == JoinRequestStatus.Pending),
            })
            .ToListAsync();

        // Unjoined forums first, then joined
        var sorted = forums.OrderBy(f => f.IsJoined).ThenBy(f => f.Name).ToList();

        var genres = await db.Genres.AsNoTracking().OrderBy(g => g.Name).ToListAsync();

        return View(new BrowseForumsViewModel
        {
            Forums = sorted,
            Genres = genres,
            SearchName = name,
            SelectedGenreId = genreId,
        });
    }

    // POST /Forums/RequestJoin/{id}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestJoin(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .Include(f => f.Members)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();

        if (forum.Members.Any(m => m.UserId == userId))
            return RedirectToAction(nameof(Show), new { id });

        if (forum.Members.Count >= forum.MaxCapacity)
        {
            TempData["Error"] = "This forum has reached its maximum capacity.";
            return RedirectToAction(nameof(Browse));
        }

        var hasPending = await db.JoinRequests.AnyAsync(jr =>
            jr.ForumId == id && jr.UserId == userId && jr.Status == JoinRequestStatus.Pending);

        if (hasPending)
        {
            TempData["Info"] = "Your request is already pending approval.";
            return RedirectToAction(nameof(Browse));
        }

        db.JoinRequests.Add(new JoinRequest
        {
            ForumId = id,
            UserId = userId,
            Status = JoinRequestStatus.Pending,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        TempData["Success"] = "Your join request has been sent.";
        return RedirectToAction(nameof(Browse));
    }

    // GET /Forums/PendingRequests/{id}
    public async Task<IActionResult> PendingRequests(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();
        if (forum.OwnerId != userId) return Forbid();

        var requests = await db.JoinRequests
            .AsNoTracking()
            .Include(jr => jr.User)
            .Where(jr => jr.ForumId == id && jr.Status == JoinRequestStatus.Pending)
            .OrderBy(jr => jr.CreatedAt)
            .Select(jr => new JoinRequestItemViewModel
            {
                Id = jr.Id,
                UserId = jr.UserId,
                UserDisplayName = jr.User.DisplayName ?? jr.User.UserName ?? "Unknown",
                CreatedAt = jr.CreatedAt,
            })
            .ToListAsync();

        return View(new PendingRequestsViewModel
        {
            ForumId = id,
            ForumName = forum.Name,
            Requests = requests,
        });
    }

    // POST /Forums/ApproveRequest/{requestId}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveRequest(int requestId)
    {
        var userId = userManager.GetUserId(User)!;

        var request = await db.JoinRequests
            .Include(jr => jr.Forum).ThenInclude(f => f.Members)
            .FirstOrDefaultAsync(jr => jr.Id == requestId);

        if (request is null) return NotFound();
        if (request.Forum.OwnerId != userId) return Forbid();
        if (request.Status != JoinRequestStatus.Pending)
            return RedirectToAction(nameof(PendingRequests), new { id = request.ForumId });

        if (request.Forum.Members.Count >= request.Forum.MaxCapacity)
        {
            TempData["Error"] = "Cannot approve: this forum has reached its maximum capacity.";
            return RedirectToAction(nameof(PendingRequests), new { id = request.ForumId });
        }

        request.Status = JoinRequestStatus.Approved;
        db.ForumMembers.Add(new ForumMember
        {
            ForumId = request.ForumId,
            UserId = request.UserId,
            Role = MemberRole.Member,
            JoinedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var approvedUser = await userManager.FindByIdAsync(request.UserId);
        var approvedDisplayName = approvedUser?.DisplayName ?? approvedUser?.UserName ?? "Unknown";
        await hubContext.Clients.Group($"forum-{request.ForumId}").SendAsync("MemberJoined", new
        {
            forumId = request.ForumId,
            userId = request.UserId,
            displayName = approvedDisplayName,
            memberCount = request.Forum.Members.Count + 1,
        });
        await BroadcastSystemMessageAsync(request.ForumId, request.UserId, $"{approvedDisplayName} joined the forum.");

        return RedirectToAction(nameof(PendingRequests), new { id = request.ForumId });
    }

    // POST /Forums/DeclineRequest/{requestId}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeclineRequest(int requestId)
    {
        var userId = userManager.GetUserId(User)!;

        var request = await db.JoinRequests
            .Include(jr => jr.Forum)
            .FirstOrDefaultAsync(jr => jr.Id == requestId);

        if (request is null) return NotFound();
        if (request.Forum.OwnerId != userId) return Forbid();
        if (request.Status != JoinRequestStatus.Pending)
            return RedirectToAction(nameof(PendingRequests), new { id = request.ForumId });

        request.Status = JoinRequestStatus.Declined;
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(PendingRequests), new { id = request.ForumId });
    }

    // GET /Forums/Invite/{id} — any member can view/share invite
    public async Task<IActionResult> Invite(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .Include(f => f.Members)
            .Include(f => f.Invites)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();
        if (!forum.Members.Any(m => m.UserId == userId)) return Forbid();

        var invite = forum.Invites
            .FirstOrDefault(i => i.ExpiresAt == null || i.ExpiresAt > DateTime.UtcNow);

        if (invite is null)
        {
            invite = new Invite
            {
                ForumId = id,
                Code = GenerateInviteCode(),
                CreatedAt = DateTime.UtcNow,
            };
            db.Invites.Add(invite);
            await db.SaveChangesAsync();
        }

        return View(new InviteViewModel
        {
            ForumId = id,
            ForumName = forum.Name,
            Code = invite.Code,
            InviteUrl = Url.Action("Join", "Forums", new { code = invite.Code }, Request.Scheme)!,
            ExpiresAt = invite.ExpiresAt,
            IsOwner = forum.OwnerId == userId,
        });
    }

    // POST /Forums/RegenerateInvite/{id} — owner only
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RegenerateInvite(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .Include(f => f.Invites)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();
        if (forum.OwnerId != userId) return Forbid();

        db.Invites.RemoveRange(forum.Invites);
        db.Invites.Add(new Invite
        {
            ForumId = id,
            Code = GenerateInviteCode(),
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        return RedirectToAction(nameof(Invite), new { id });
    }

    // GET /Forums/Join/{code} — confirmation page
    [HttpGet("Forums/Join/{code}")]
    public async Task<IActionResult> Join(string code)
    {
        var userId = userManager.GetUserId(User)!;

        var invite = await db.Invites
            .AsNoTracking()
            .Include(i => i.Forum).ThenInclude(f => f.Members)
            .Include(i => i.Forum).ThenInclude(f => f.ForumGenres).ThenInclude(fg => fg.Genre)
            .FirstOrDefaultAsync(i => i.Code == code);

        if (invite is null || (invite.ExpiresAt.HasValue && invite.ExpiresAt < DateTime.UtcNow))
            return View("JoinResult", new JoinResultViewModel
            {
                Success = false,
                Message = "This invite link is invalid or has expired.",
            });

        if (invite.Forum.Members.Any(m => m.UserId == userId))
            return RedirectToAction(nameof(Show), new { id = invite.ForumId });

        if (invite.Forum.Members.Count >= invite.Forum.MaxCapacity)
            return View("JoinResult", new JoinResultViewModel
            {
                Success = false,
                Message = "This forum has reached its maximum capacity.",
            });

        return View(new JoinConfirmViewModel
        {
            Code = code,
            ForumName = invite.Forum.Name,
            MemberCount = invite.Forum.Members.Count,
            MaxCapacity = invite.Forum.MaxCapacity,
            GenreNames = invite.Forum.ForumGenres.Select(fg => fg.Genre.Name).ToList(),
        });
    }

    // POST /Forums/Join/{code} — actually joins
    [HttpPost("Forums/Join/{code}")]
    [ActionName("Join")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> JoinPost(string code)
    {
        var userId = userManager.GetUserId(User)!;

        var invite = await db.Invites
            .Include(i => i.Forum).ThenInclude(f => f.Members)
            .FirstOrDefaultAsync(i => i.Code == code);

        if (invite is null || (invite.ExpiresAt.HasValue && invite.ExpiresAt < DateTime.UtcNow))
            return View("JoinResult", new JoinResultViewModel
            {
                Success = false,
                Message = "This invite link is invalid or has expired.",
            });

        if (invite.Forum.Members.Any(m => m.UserId == userId))
            return RedirectToAction(nameof(Show), new { id = invite.ForumId });

        if (invite.Forum.Members.Count >= invite.Forum.MaxCapacity)
            return View("JoinResult", new JoinResultViewModel
            {
                Success = false,
                Message = "This forum has reached its maximum capacity.",
            });

        db.ForumMembers.Add(new ForumMember
        {
            ForumId = invite.ForumId,
            UserId = userId,
            Role = MemberRole.Member,
            JoinedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();

        var joiningUser = await userManager.FindByIdAsync(userId);
        var joiningDisplayName = joiningUser?.DisplayName ?? joiningUser?.UserName ?? "Unknown";
        await hubContext.Clients.Group($"forum-{invite.ForumId}").SendAsync("MemberJoined", new
        {
            forumId = invite.ForumId,
            userId,
            displayName = joiningDisplayName,
            memberCount = invite.Forum.Members.Count + 1,
        });
        await BroadcastSystemMessageAsync(invite.ForumId, userId, $"{joiningDisplayName} joined the forum.");

        return RedirectToAction(nameof(Show), new { id = invite.ForumId });
    }

    // GET /Forums/Members/{id}
    public async Task<IActionResult> Members(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .AsNoTracking()
            .Include(f => f.Members).ThenInclude(m => m.User)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();
        if (!forum.Members.Any(m => m.UserId == userId)) return Forbid();

        var currentUserId = userManager.GetUserId(User)!;

        return View(new MembersViewModel
        {
            ForumId = id,
            ForumName = forum.Name,
            IsCurrentUserOwner = forum.OwnerId == currentUserId,
            Members = forum.Members
                .OrderBy(m => m.Role)
                .ThenBy(m => m.JoinedAt)
                .Select(m => new MemberViewModel
                {
                    UserId = m.UserId,
                    UserName = m.User.UserName ?? string.Empty,
                    DisplayName = m.User.DisplayName ?? m.User.UserName ?? "Unknown",
                    Role = m.Role,
                    JoinedAt = m.JoinedAt,
                })
                .ToList(),
        });
    }

    // POST /Forums/RemoveMember/{forumId}?userId={userId}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveMember(int forumId, string userId)
    {
        var currentUserId = userManager.GetUserId(User)!;

        var forum = await db.Forums.FirstOrDefaultAsync(f => f.Id == forumId);
        if (forum is null) return NotFound();
        if (forum.OwnerId != currentUserId) return Forbid();

        if (userId == currentUserId)
        {
            TempData["Error"] = "You cannot remove yourself from the forum.";
            return RedirectToAction(nameof(Members), new { id = forumId });
        }

        var member = await db.ForumMembers
            .FirstOrDefaultAsync(m => m.ForumId == forumId && m.UserId == userId);

        if (member is not null)
        {
            var removedUser = await userManager.FindByIdAsync(userId);
            var removedDisplayName = removedUser?.DisplayName ?? removedUser?.UserName ?? "Unknown";
            var newMemberCount = forum.Members.Count - 1;

            db.ForumMembers.Remove(member);
            await db.SaveChangesAsync();

            await hubContext.Clients.Group($"forum-{forumId}").SendAsync("MemberRemoved", new
            {
                forumId,
                removedUserId = userId,
                displayName = removedDisplayName,
                memberCount = newMemberCount,
            });
            await BroadcastSystemMessageAsync(forumId, userId, $"{removedDisplayName} was removed from the forum.");
        }

        return RedirectToAction(nameof(Members), new { id = forumId });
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
            .Include(f => f.Messages).ThenInclude(m => m.Song)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();

        var userId = userManager.GetUserId(User)!;
        if (!forum.Members.Any(m => m.UserId == userId))
        {
            TempData["Error"] = "You are not a member of that forum.";
            return RedirectToAction(nameof(Index));
        }

        var isOwner = forum.OwnerId == userId;
        var pendingCount = isOwner
            ? await db.JoinRequests.CountAsync(jr =>
                jr.ForumId == id && jr.Status == JoinRequestStatus.Pending)
            : 0;

        return View(new ForumDetailViewModel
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
                    SenderId = m.SenderId,
                    SenderDisplayName = m.Sender.DisplayName ?? m.Sender.UserName ?? "Unknown",
                    Content = m.Content ?? string.Empty,
                    Type = m.Type,
                    CreatedAt = m.CreatedAt,
                    Song = m.Song == null ? null : new SharedSongViewModel
                    {
                        SpotifyTrackId = m.Song.SpotifyTrackId,
                        TrackName = m.Song.TrackName,
                        ArtistName = m.Song.ArtistName,
                        AlbumArtUrl = m.Song.AlbumArtUrl,
                        SpotifyUrl = m.Song.SpotifyUrl,
                    },
                })
                .ToList(),
            CreatedAt = forum.CreatedAt,
            IsOwner = isOwner,
            PendingRequestCount = pendingCount,
            CurrentUserId = userId,
        });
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

        var genreNames = vm.SelectedGenreIds.Count > 0
            ? await db.Genres
                .Where(g => vm.SelectedGenreIds.Contains(g.Id))
                .Select(g => g.Name)
                .ToListAsync()
            : (List<string>)[];

        await hubContext.Clients.Group($"forum-{id}").SendAsync("ForumUpdated", new
        {
            forumId = id,
            name = forum.Name,
            description = forum.Description,
            memberCount = forum.Members.Count,
            maxCapacity = forum.MaxCapacity,
            genres = genreNames,
        });
        await BroadcastSystemMessageAsync(id, userId, "Forum details were updated.");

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

    // POST /Forums/LeaveForum/{id}
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LeaveForum(int id)
    {
        var userId = userManager.GetUserId(User)!;

        var forum = await db.Forums
            .Include(f => f.Members)
            .FirstOrDefaultAsync(f => f.Id == id);

        if (forum is null) return NotFound();

        if (forum.OwnerId == userId)
        {
            TempData["Error"] = "You cannot leave a forum you own. Delete it instead.";
            return RedirectToAction(nameof(Show), new { id });
        }

        var member = forum.Members.FirstOrDefault(m => m.UserId == userId);
        if (member is null)
            return RedirectToAction(nameof(Index));

        var user = await userManager.FindByIdAsync(userId);
        var displayName = user?.DisplayName ?? user?.UserName ?? "Unknown";
        var newMemberCount = forum.Members.Count - 1;

        db.ForumMembers.Remove(member);
        await db.SaveChangesAsync();

        await hubContext.Clients.Group($"forum-{id}").SendAsync("MemberLeft", new
        {
            forumId = id,
            userId,
            displayName,
            memberCount = newMemberCount,
        });
        await BroadcastSystemMessageAsync(id, userId, $"{displayName} left the forum.");

        TempData["Success"] = $"You have left \"{forum.Name}\".";
        return RedirectToAction(nameof(Index));
    }

    // GET /Forums/SearchSongs?q=&forumId= — UC-09: search Spotify for a song
    [HttpGet]
    public async Task<IActionResult> SearchSongs(string? q, int forumId)
    {
        if (string.IsNullOrWhiteSpace(q))
            return Json(new { tracks = Array.Empty<object>() });

        var userId = userManager.GetUserId(User)!;
        var isMember = await db.ForumMembers
            .AnyAsync(m => m.ForumId == forumId && m.UserId == userId);
        if (!isMember) return Forbid();

        var user = await userManager.GetUserAsync(User);
        var accessToken = await userManager.GetAuthenticationTokenAsync(user!, "Spotify", "access_token");

        if (string.IsNullOrEmpty(accessToken))
            return Json(new { error = "Spotify is not connected to your account." });

        try
        {
            var results = await spotify.SearchTracksAsync(accessToken, q, 5);
            return Json(new
            {
                tracks = results.Select(t => new
                {
                    spotifyTrackId = t.SpotifyTrackId,
                    trackName = t.TrackName,
                    artistName = t.ArtistName,
                    albumArtUrl = t.AlbumArtUrl,
                    spotifyUrl = t.SpotifyUrl,
                }),
            });
        }
        catch (HttpRequestException)
        {
            return Json(new { error = "Spotify is unavailable. Please try again." });
        }
    }

    private static string GenerateInviteCode() => Guid.NewGuid().ToString("N");

    private async Task BroadcastSystemMessageAsync(int forumId, string actorUserId, string text)
    {
        db.Messages.Add(new Message
        {
            ForumId   = forumId,
            SenderId  = actorUserId,
            Type      = MessageType.System,
            Content   = text,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        await hubContext.Clients.Group($"forum-{forumId}").SendAsync("SystemMessage", new { text });
    }
}
