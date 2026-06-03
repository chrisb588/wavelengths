using System.ComponentModel.DataAnnotations;
using Wavelengths.Core.Identity;

namespace Wavelengths.Features.Forums;

public class Forum
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    public int MaxCapacity { get; set; }

    public string OwnerId { get; set; } = string.Empty;
    public ApplicationUser Owner { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public ICollection<ForumMember> Members { get; set; } = [];
    public ICollection<ForumGenre> ForumGenres { get; set; } = [];
    public ICollection<Message> Messages { get; set; } = [];
    public ICollection<Invite> Invites { get; set; } = [];
    public ICollection<JoinRequest> JoinRequests { get; set; } = [];
}

public enum MemberRole
{
    Owner = 0,
    Member = 1,
}

public class ForumMember
{
    public int Id { get; set; }

    public int ForumId { get; set; }
    public Forum Forum { get; set; } = null!;

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public MemberRole Role { get; set; }

    public DateTime JoinedAt { get; set; }
}

public class Genre
{
    public int Id { get; set; }

    [Required, MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    public ICollection<ForumGenre> ForumGenres { get; set; } = [];
}

public class ForumGenre
{
    public int ForumId { get; set; }
    public Forum Forum { get; set; } = null!;

    public int GenreId { get; set; }
    public Genre Genre { get; set; } = null!;
}

public class Invite
{
    public int Id { get; set; }

    public int ForumId { get; set; }
    public Forum Forum { get; set; } = null!;

    [Required, MaxLength(32)]
    public string Code { get; set; } = string.Empty;

    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public enum JoinRequestStatus
{
    Pending = 0,
    Approved = 1,
    Declined = 2,
}

public class JoinRequest
{
    public int Id { get; set; }

    public int ForumId { get; set; }
    public Forum Forum { get; set; } = null!;

    public string UserId { get; set; } = string.Empty;
    public ApplicationUser User { get; set; } = null!;

    public JoinRequestStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
}

public enum MessageType
{
    Text = 0,
    Song = 1,
    System = 2,
}

public class Message
{
    public int Id { get; set; }

    public int ForumId { get; set; }
    public Forum Forum { get; set; } = null!;

    public string SenderId { get; set; } = string.Empty;
    public ApplicationUser Sender { get; set; } = null!;

    public MessageType Type { get; set; }

    [MaxLength(2000)]
    public string? Content { get; set; }

    public DateTime CreatedAt { get; set; }

    public SharedSong? Song { get; set; }
}

public class SharedSong
{
    public int Id { get; set; }

    public int MessageId { get; set; }
    public Message Message { get; set; } = null!;

    public string SpotifyTrackId { get; set; } = string.Empty;
    public string TrackName { get; set; } = string.Empty;
    public string ArtistName { get; set; } = string.Empty;
    public string? AlbumArtUrl { get; set; }
    public string? SpotifyUrl { get; set; }
}
