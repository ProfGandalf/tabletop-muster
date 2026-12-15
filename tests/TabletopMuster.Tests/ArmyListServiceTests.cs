using Microsoft.EntityFrameworkCore;
using TabletopMuster.Models;
using TabletopMuster.Services;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Tests;

public class ArmyListServiceTests : IDisposable
{
    private readonly TestDb _db = new();

    public void Dispose() => _db.Dispose();

    private ArmyListInput Input(string faction, int limit, params string[] units) => new()
    {
        Name = "Test list",
        FactionId = _db.Faction(faction).Id,
        PointsLimit = limit,
        Entries = units.Select(u => new ArmyListEntryInput { UnitId = _db.Unit(u).Id }).ToList(),
    };

    private int IronCrusade => _db.System("Iron Crusade").Id;

    [Fact]
    public void Seed_creates_two_systems_five_factions_and_21_catalogue_units()
    {
        Assert.Equal(2, _db.Context.GameSystems.Count());
        Assert.Equal(5, _db.Context.Factions.Count());
        Assert.Equal(21, _db.Context.Units.Count());
        Assert.All(_db.Context.Units, u => Assert.Null(u.AuthorId));
    }

    [Fact]
    public async Task Save_calculates_points_as_sum_of_squads()
    {
        var result = await _db.Service().SaveAsync(TestDb.Alice, IronCrusade, null,
            Input("Iron Legion", 2000, "Legion Castellan", "Legionnaire Squad", "Legionnaire Squad"));

        Assert.True(result.Succeeded);
        Assert.Equal(95 + 90 + 90, ArmyListService.CalculatePoints(result.Value!.Entries));
    }

    [Fact]
    public async Task Save_allows_going_over_the_limit()
    {
        var result = await _db.Service().SaveAsync(TestDb.Alice, IronCrusade, null,
            Input("Iron Legion", 100, "Siege Walker"));

        Assert.True(result.Succeeded);
        Assert.Equal("160 / 100 pts, 60 points over the limit.", ArmyListService.DescribePoints(160, 100));
    }

    [Fact]
    public async Task Save_rejects_units_from_another_faction()
    {
        var result = await _db.Service().SaveAsync(TestDb.Alice, IronCrusade, null,
            Input("Iron Legion", 2000, "Hive Overseer"));

        Assert.False(result.Succeeded);
        Assert.Empty(_db.Context.ArmyLists);
    }

    [Fact]
    public async Task Save_rejects_faction_from_another_system()
    {
        var result = await _db.Service().SaveAsync(TestDb.Alice, IronCrusade, null, Input("Emberguard", 2000));

        Assert.False(result.Succeeded);
        Assert.Contains(result.Errors, e => e.Key == "Input.FactionId");
    }

    [Fact]
    public async Task Custom_units_are_usable_only_by_their_author()
    {
        var custom = new Unit { Name = "Homebrew", Category = "Elites", Points = 50, FactionId = _db.Faction("Iron Legion").Id, AuthorId = TestDb.Alice };
        _db.Context.Units.Add(custom);
        await _db.Context.SaveChangesAsync();

        var forAlice = await _db.Service().SaveAsync(TestDb.Alice, IronCrusade, null, Input("Iron Legion", 2000, "Homebrew"));
        var forBob = await _db.Service().SaveAsync(TestDb.Bob, IronCrusade, null, Input("Iron Legion", 2000, "Homebrew"));

        Assert.True(forAlice.Succeeded);
        Assert.False(forBob.Succeeded);
    }

    [Fact]
    public async Task Update_replaces_entries_and_keeps_model_counts()
    {
        var service = _db.Service();
        var created = await service.SaveAsync(TestDb.Alice, IronCrusade, null, Input("Iron Legion", 2000, "Legion Castellan"));
        var input = Input("Iron Legion", 1000, "Legionnaire Squad", "Legionnaire Squad");
        input.Entries[0].ModelCount = 10;
        input.Entries[1].ModelCount = 5;

        var updated = await service.SaveAsync(TestDb.Alice, IronCrusade, created.Value!.Id, input);

        Assert.True(updated.Succeeded);
        using var fresh = _db.NewContext();
        var entries = fresh.ArmyListEntries.Where(e => e.ArmyListId == created.Value.Id).OrderBy(e => e.Id).ToList();
        Assert.Equal(new[] { 10, 5 }, entries.Select(e => e.ModelCount));
        Assert.Equal(1000, fresh.ArmyLists.Single().PointsLimit);
    }

    [Fact]
    public async Task Other_users_cannot_update_delete_copy_or_export_a_list()
    {
        var service = _db.Service();
        var list = (await service.SaveAsync(TestDb.Alice, IronCrusade, null, Input("Iron Legion", 2000, "Legion Castellan"))).Value!;

        Assert.True((await service.SaveAsync(TestDb.Bob, IronCrusade, list.Id, Input("Iron Legion", 2000))).NotFound);
        Assert.True((await service.DeleteAsync(TestDb.Bob, list.Id)).NotFound);
        Assert.True((await service.CopyAsync(TestDb.Bob, list.Id)).NotFound);
        Assert.True((await service.ExportAsync(TestDb.Bob, list.Id)).NotFound);
        Assert.Empty(await service.GetSummariesAsync(TestDb.Bob, IronCrusade));
    }

    [Fact]
    public async Task Copy_duplicates_entries_with_copy_suffix()
    {
        var service = _db.Service();
        var list = (await service.SaveAsync(TestDb.Alice, IronCrusade, null, Input("Iron Legion", 2000, "Legion Castellan", "Siege Walker"))).Value!;

        var copy = await service.CopyAsync(TestDb.Alice, list.Id);

        Assert.True(copy.Succeeded);
        Assert.Equal("Test list (copy)", copy.Value!.Name);
        Assert.Equal(2, copy.Value.Entries.Count);
        Assert.Equal(2, await _db.Context.ArmyLists.CountAsync());
    }

    [Fact]
    public async Task Delete_removes_list_and_entries()
    {
        var service = _db.Service();
        var list = (await service.SaveAsync(TestDb.Alice, IronCrusade, null, Input("Iron Legion", 2000, "Legion Castellan"))).Value!;

        Assert.True((await service.DeleteAsync(TestDb.Alice, list.Id)).Succeeded);
        Assert.Empty(_db.Context.ArmyLists);
        Assert.Empty(_db.Context.ArmyListEntries);
    }

    [Fact]
    public async Task Export_then_import_round_trips_as_imported_list()
    {
        var service = _db.Service();
        var input = Input("Kharak Swarm", 500, "Hive Overseer", "Swarmling Brood");
        input.Entries[1].ModelCount = 20;
        var list = (await service.SaveAsync(TestDb.Alice, IronCrusade, null, input)).Value!;
        var json = (await service.ExportAsync(TestDb.Alice, list.Id)).Value.Json;

        var imported = await service.ImportAsync(TestDb.Bob, IronCrusade, "Iron Crusade", json);

        Assert.True(imported.Succeeded, string.Join(" ", imported.Errors.Select(e => e.Message)));
        Assert.True(imported.Value!.IsImported);
        Assert.Equal(TestDb.Bob, imported.Value.OwnerId);
        Assert.Equal(180, ArmyListService.CalculatePoints(imported.Value.Entries));
        Assert.Contains(imported.Value.Entries, e => e.ModelCount == 20);
    }

    [Fact]
    public async Task Import_rejects_other_system_garbage_and_unknown_units()
    {
        var service = _db.Service();
        var realm = _db.System("Realm of Embers").Id;

        Assert.False((await service.ImportAsync(TestDb.Alice, IronCrusade, "Iron Crusade", "not json")).Succeeded);
        Assert.False((await service.ImportAsync(TestDb.Alice, realm, "Realm of Embers",
            """{"system":"Iron Crusade","faction":"Iron Legion","units":[]}""")).Succeeded);
        var unknown = await service.ImportAsync(TestDb.Alice, IronCrusade, "Iron Crusade",
            """{"faction":"Iron Legion","units":[{"name":"Nope"}]}""");
        Assert.Contains("Nope", unknown.Errors.Single().Message);
        Assert.Empty(_db.Context.ArmyLists);
    }

    [Fact]
    public void Unit_image_detection_accepts_only_pictures()
    {
        Assert.Equal("image/png", UnitImage.DetectContentType(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0 }));
        Assert.Equal("image/jpeg", UnitImage.DetectContentType(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }));
        Assert.Null(UnitImage.DetectContentType("<svg></svg>"u8));
    }
}
