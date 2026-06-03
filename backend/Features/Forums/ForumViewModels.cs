using System.ComponentModel.DataAnnotations;

namespace Wavelengths.Features.Forums;

public class ForumSummaryViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public int MemberCount { get; init; }
    public int MaxCapacity { get; init; }
    public IReadOnlyList<string> GenreNames { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public bool IsOwner { get; init; }
    public bool IsJoined { get; init; }
    public int PendingRequestCount { get; init; }
    public bool HasPendingRequest { get; init; }
}

public class BrowseForumsViewModel
{
    public IReadOnlyList<ForumSummaryViewModel> Forums { get; init; } = [];
    public IReadOnlyList<Genre> Genres { get; init; } = [];
    public string? SearchName { get; init; }
    public int? SelectedGenreId { get; init; }
}

public class CreateForumViewModel
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [Required, Range(1, 50, ErrorMessage = "Max capacity must be between 1 and 50.")]
    public int? MaxCapacity { get; set; }

    public List<int> SelectedGenreIds { get; set; } = [];
    public IReadOnlyList<Genre> AvailableGenres { get; set; } = [];
}

public class EditForumViewModel
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [Required, Range(1, 50, ErrorMessage = "Max capacity must be between 1 and 50.")]
    public int? MaxCapacity { get; set; }

    public List<int> SelectedGenreIds { get; set; } = [];
    public IReadOnlyList<Genre> AvailableGenres { get; set; } = [];
}

public class ForumDetailViewModel
{
    public int Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public int MemberCount { get; init; }
    public int MaxCapacity { get; init; }
    public IReadOnlyList<string> GenreNames { get; init; } = [];
    public IReadOnlyList<MessageViewModel> Messages { get; init; } = [];
    public DateTime CreatedAt { get; init; }
    public bool IsOwner { get; init; }
    public int PendingRequestCount { get; init; }
    public string CurrentUserId { get; init; } = string.Empty;
}

public class SharedSongViewModel
{
    public string SpotifyTrackId { get; init; } = string.Empty;
    public string TrackName { get; init; } = string.Empty;
    public string ArtistName { get; init; } = string.Empty;
    public string? AlbumArtUrl { get; init; }
    public string? SpotifyUrl { get; init; }
}

public class MessageViewModel
{
    public int Id { get; init; }
    public string SenderId { get; init; } = string.Empty;
    public required string SenderDisplayName { get; init; }
    public required string Content { get; init; }
    public MessageType Type { get; init; }
    public DateTime CreatedAt { get; init; }
    public SharedSongViewModel? Song { get; init; }
}

public class MembersViewModel
{
    public int ForumId { get; init; }
    public required string ForumName { get; init; }
    public IReadOnlyList<MemberViewModel> Members { get; init; } = [];
    public bool IsCurrentUserOwner { get; init; }
}

public class MemberViewModel
{
    public string UserId { get; init; } = string.Empty;
    public string UserName { get; init; } = string.Empty;
    public required string DisplayName { get; init; }
    public MemberRole Role { get; init; }
    public DateTime JoinedAt { get; init; }
}

public class PendingRequestsViewModel
{
    public int ForumId { get; init; }
    public required string ForumName { get; init; }
    public IReadOnlyList<JoinRequestItemViewModel> Requests { get; init; } = [];
}

public class JoinRequestItemViewModel
{
    public int Id { get; init; }
    public string UserId { get; init; } = string.Empty;
    public required string UserDisplayName { get; init; }
    public DateTime CreatedAt { get; init; }
}

public class InviteViewModel
{
    public int ForumId { get; init; }
    public required string ForumName { get; init; }
    public required string Code { get; init; }
    public required string InviteUrl { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public bool IsOwner { get; init; }
}

public class JoinConfirmViewModel
{
    public required string Code { get; init; }
    public required string ForumName { get; init; }
    public int MemberCount { get; init; }
    public int MaxCapacity { get; init; }
    public IReadOnlyList<string> GenreNames { get; init; } = [];
}

public class JoinResultViewModel
{
    public bool Success { get; init; }
    public required string Message { get; init; }
}
