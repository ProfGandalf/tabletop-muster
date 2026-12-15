using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TabletopMuster.Data;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Models;
using TabletopMuster.Services;

namespace TabletopMuster.Tests;

/// <summary>An in-memory SQLite database with the seeded catalogue and two users.</summary>
public sealed class TestDb : IDisposable
{
    public const string Alice = "alice-id";
    public const string Bob = "bob-id";

    private readonly SqliteConnection _connection;

    public TestDb()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        Context = NewContext();
        Context.Database.Migrate();
        DbSeeder.SeedAsync(Context).GetAwaiter().GetResult();
        Context.Users.AddRange(
            new IdentityUser { Id = Alice, UserName = "alice" },
            new IdentityUser { Id = Bob, UserName = "bob" });
        Context.SaveChanges();
    }

    public TabletopContext Context { get; }

    public TabletopContext NewContext() =>
        new(new DbContextOptionsBuilder<TabletopContext>().UseSqlite(_connection).Options);

    public ArmyListService Service(TabletopContext? context = null)
    {
        var c = context ?? Context;
        return new ArmyListService(new ArmyListRepository(c), new FactionRepository(c), new UnitRepository(c), TimeProvider.System);
    }

    public GameSystem System(string name) => Context.GameSystems.Single(s => s.Name == name);
    public Faction Faction(string name) => Context.Factions.Single(f => f.Name == name);
    public Unit Unit(string name) => Context.Units.Single(u => u.Name == name);

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
