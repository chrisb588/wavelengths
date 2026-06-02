using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Identity;
using Wavelengths.Features.Forums;

namespace Wavelengths.Core.Data;

// Single application DbContext. Identity tables come from the base class.
// Feature entities (forums, messages, memberships, etc.) get added as
// DbSets here as each feature is built.
public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Forum> Forums => Set<Forum>();
    public DbSet<ForumMember> ForumMembers => Set<ForumMember>();
    public DbSet<Genre> Genres => Set<Genre>();
    public DbSet<ForumGenre> ForumGenres => Set<ForumGenre>();
    public DbSet<Message> Messages => Set<Message>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Forum
        builder.Entity<Forum>(e =>
        {
            e.Property(f => f.Name).HasMaxLength(100).IsRequired();
            e.Property(f => f.Description).HasMaxLength(500);

            e.HasOne(f => f.Owner)
                .WithMany()
                .HasForeignKey(f => f.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(f => f.Members)
                .WithOne(m => m.Forum)
                .HasForeignKey(m => m.ForumId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(f => f.Messages)
                .WithOne(m => m.Forum)
                .HasForeignKey(m => m.ForumId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasMany(f => f.ForumGenres)
                .WithOne(fg => fg.Forum)
                .HasForeignKey(fg => fg.ForumId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ForumMember
        builder.Entity<ForumMember>(e =>
        {
            e.HasIndex(m => new { m.ForumId, m.UserId }).IsUnique();

            e.HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // ForumGenre — composite PK
        builder.Entity<ForumGenre>(e =>
        {
            e.HasKey(fg => new { fg.ForumId, fg.GenreId });
        });

        // Genre
        builder.Entity<Genre>(e =>
        {
            e.Property(g => g.Name).HasMaxLength(50).IsRequired();
            e.HasIndex(g => g.Name).IsUnique();
        });

        // Message
        builder.Entity<Message>(e =>
        {
            e.Property(m => m.Content).HasMaxLength(2000);

            e.HasOne(m => m.Sender)
                .WithMany()
                .HasForeignKey(m => m.SenderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Seed genres
        builder.Entity<Genre>().HasData(
            new Genre { Id = 1, Name = "Pop" },
            new Genre { Id = 2, Name = "Rock" },
            new Genre { Id = 3, Name = "Hip-Hop" },
            new Genre { Id = 4, Name = "Jazz" },
            new Genre { Id = 5, Name = "Electronic" },
            new Genre { Id = 6, Name = "R&B" },
            new Genre { Id = 7, Name = "Classical" },
            new Genre { Id = 8, Name = "Metal" },
            new Genre { Id = 9, Name = "Indie" },
            new Genre { Id = 10, Name = "Lo-fi" }
        );
    }
}
