using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Identity;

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
}
