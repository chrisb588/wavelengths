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

public class MessageViewModel
{
    public int Id { get; init; }
    public required string SenderDisplayName { get; init; }
    public required string Content { get; init; }
    public DateTime CreatedAt { get; init; }
}
