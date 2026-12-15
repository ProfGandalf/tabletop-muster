using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TabletopMuster.Models;

namespace TabletopMuster.Data;

/// <summary>
/// Applies pending migrations and fills an empty database with the built-in catalogue:
/// two game systems, their factions and units (T-02). Seeding runs only when there are no game systems yet,
/// so it never overwrites data that is already there.
/// </summary>
public static class DbSeeder
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TabletopContext>();

        EnsureSqliteDirectory(context);
        await context.Database.MigrateAsync();
        await SeedAsync(context);
    }

    public static async Task SeedAsync(TabletopContext context)
    {
        if (await context.GameSystems.AnyAsync())
        {
            return;
        }

        foreach (var system in BuildCatalogue())
        {
            context.GameSystems.Add(system);
        }

        await context.SaveChangesAsync();
    }

    // "Data Source=database/tabletop.db" needs the database/ folder to exist.
    private static void EnsureSqliteDirectory(TabletopContext context)
    {
        var dataSource = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(
            context.Database.GetConnectionString()).DataSource;
        var dir = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    private static List<GameSystem> BuildCatalogue()
    {
        var ironCrusade = System("Iron Crusade", "Sci-fi battles",
            new[] { "HQ", "Troops", "Elites", "Fast Attack", "Heavy Support" },
            new[] { ("M", "Movement"), ("T", "Toughness"), ("Sv", "Save"), ("W", "Wounds"), ("Ld", "Leadership"), ("OC", "Objective Control") });

        var ironLegion = Faction(ironCrusade, "Iron Legion");
        Unit(ironCrusade, ironLegion, "Legion Castellan", "HQ", 95, "6\"|4|2+|5|6+|1",
            "Leader: can join a Legionnaire Squad.\nIron Will: once per battle, re-roll a failed Leadership test.");
        Unit(ironCrusade, ironLegion, "Legionnaire Squad", "Troops", 90, "6\"|4|3+|2|6+|2",
            "Hold the Line: +1 to saves while within range of an objective.");
        Unit(ironCrusade, ironLegion, "Breacher Team", "Elites", 130, "5\"|5|2+|3|6+|1",
            "Breaching Charges: ignore cover when attacking units in buildings.");
        Unit(ironCrusade, ironLegion, "Outrider Bikes", "Fast Attack", 110, "12\"|5|3+|3|6+|2",
            "Turbo Boost: can advance and still shoot.");
        Unit(ironCrusade, ironLegion, "Siege Walker", "Heavy Support", 160, "8\"|9|2+|10|7+|4",
            "Walking Fortress: cannot be pinned.\nSiege Cannon: double damage against vehicles.");

        var kharak = Faction(ironCrusade, "Kharak Swarm");
        Unit(ironCrusade, kharak, "Hive Overseer", "HQ", 120, "8\"|6|4+|7|7+|1",
            "Synapse: friendly Swarm units within 6\" never fall back.");
        Unit(ironCrusade, kharak, "Swarmling Brood", "Troops", 60, "6\"|3|6+|1|8+|2",
            "Endless Swarm: once per battle, return D3 destroyed models.");
        Unit(ironCrusade, kharak, "Spitter Beasts", "Elites", 75, "6\"|5|4+|3|8+|1",
            "Acid Spray: attacks ignore armour on a 6.");
        Unit(ironCrusade, kharak, "Skitter Swarm", "Fast Attack", 50, "10\"|3|6+|2|8+|0",
            "Fast: may move again after shooting.");
        Unit(ironCrusade, kharak, "Burrowing Maw", "Heavy Support", 185, "7\"|10|3+|12|8+|3",
            "Tunnel: arrives from reserves anywhere on the battlefield.");

        var ashen = Faction(ironCrusade, "Ashen Covenant");
        Unit(ironCrusade, ashen, "Pyre Priest", "HQ", 70, "6\"|3|5+|4|7+|1",
            "Sermon of Flame: friendly units within 6\" re-roll charge rolls.");
        Unit(ironCrusade, ashen, "Cinder Cultists", "Troops", 55, "6\"|3|6+|1|7+|2", null);
        Unit(ironCrusade, ashen, "Ashwalkers", "Elites", 100, "5\"|4|5+|2|6+|1",
            "Smoulder: enemies within 3\" get -1 to hit.");
        Unit(ironCrusade, ashen, "Ember Chariot", "Heavy Support", 140, "10\"|8|3+|9|7+|3",
            "Firestorm: deals D3 damage to every unit it moves over.");

        var realm = System("Realm of Embers", "Fantasy battles",
            new[] { "Hero", "Infantry", "Cavalry", "Monster", "War Machine" },
            new[] { ("Move", "Move"), ("Save", "Save"), ("Health", "Health"), ("Control", "Control") });

        var emberguard = Faction(realm, "Emberguard");
        Unit(realm, emberguard, "Ember Knight-Captain", "Hero", 140, "5\"|3+|6|2",
            "Rally: once per turn, return D3 slain models to a nearby Infantry unit.");
        Unit(realm, emberguard, "Hearthguard Spears", "Infantry", 110, "5\"|4+|1|1",
            "Spear Wall: +1 to hit against Cavalry.");
        Unit(realm, emberguard, "Flamehoof Riders", "Cavalry", 180, "10\"|4+|3|2", null);
        Unit(realm, emberguard, "Forge Ballista", "War Machine", 120, "3\"|5+|5|0",
            "Long Range: can target units up to 36\" away.");

        var hollow = Faction(realm, "Hollow Court");
        Unit(realm, hollow, "Hollow King", "Hero", 200, "5\"|3+|8|2",
            "Crown of Dust: enemy Heroes within 9\" get -1 to hit.");
        Unit(realm, hollow, "Grave Wardens", "Infantry", 100, "4\"|5+|1|1", null);
        Unit(realm, hollow, "Bone Wyrm", "Monster", 320, "12\"|4+|14|5",
            "Fly.\nTerror: enemy units within 6\" cannot use Rally.");

        return new() { ironCrusade, realm };
    }

    private static GameSystem System(string name, string genre, string[] categories, (string Key, string Name)[] stats) => new()
    {
        Name = name,
        Genre = genre,
        CategoriesJson = JsonSerializer.Serialize(categories, Json),
        StatDefinitionsJson = JsonSerializer.Serialize(stats.Select(s => new { key = s.Key, name = s.Name }), Json),
    };

    private static Faction Faction(GameSystem system, string name)
    {
        var faction = new Faction { Name = name, GameSystem = system };
        system.Factions.Add(faction);
        return faction;
    }

    // stats: values separated by "|", in the order of the system's stat definitions.
    private static void Unit(GameSystem system, Faction faction, string name, string category, int points, string stats, string? rules)
    {
        var keys = JsonSerializer.Deserialize<List<StatKey>>(system.StatDefinitionsJson, Json)!.Select(k => k.Key);
        var values = keys.Zip(stats.Split('|')).ToDictionary(p => p.First, p => p.Second);
        faction.Units.Add(new Unit
        {
            Name = name,
            Category = category,
            Points = points,
            Rules = rules,
            StatsJson = JsonSerializer.Serialize(values, Json),
        });
    }

    private record StatKey(string Key, string Name);
}
