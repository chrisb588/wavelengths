using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Wavelengths.Core.Data;

namespace Wavelengths.Tests.Infrastructure;

// A real SQLite database held entirely in memory, for fast tests that still
// honour relational constraints — unique indexes, composite keys, and FK
// delete rules (Cascade/Restrict) all behave as they do in production. This is
// what makes the EXCEPTION-path tests (duplicate membership, capacity, etc.)
// trustworthy; the EF Core InMemory provider would silently let them pass.
//
// The connection must stay open for the lifetime of the database: an in-memory
// SQLite database is dropped the moment its last connection closes. Several
// AppDbContext instances created via CreateContext() share the same data while
// this object is alive — useful for asserting that a write through one context
// is visible through another.
//
// Usage:
//   using var database = new SqliteInMemoryDatabase();
//   using (var arrange = database.CreateContext()) { /* seed */ }
//   using var act = database.CreateContext();        // fresh context, same data
public sealed class SqliteInMemoryDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;

    public SqliteInMemoryDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        // Build the schema once from the EF model (mirrors migrations).
        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public AppDbContext CreateContext() => new(_options);

    public void Dispose() => _connection.Dispose();
}
