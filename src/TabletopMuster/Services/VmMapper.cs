using System.Text.Json;
using TabletopMuster.Models;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Services;

/// <summary>Maps EF entities to the view models the pages display (see ViewModels.cs).</summary>
public static class VmMapper
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static GameSystemVm ToVm(GameSystem s) => new()
    {
        Id = s.Id,
        Name = s.Name,
        Genre = s.Genre,
        Categories = ParseJson<List<string>>(s.CategoriesJson) ?? new(),
        Stats = ParseJson<List<StatDefinitionVm>>(s.StatDefinitionsJson) ?? new(),
    };

    public static FactionVm ToVm(Faction f) => new()
    {
        Id = f.Id,
        SystemId = f.GameSystemId,
        Name = f.Name,
    };

    public static UnitVm ToVm(Unit u) => new()
    {
        Id = u.Id,
        FactionId = u.FactionId,
        FactionName = u.Faction?.Name ?? string.Empty,
        Name = u.Name,
        Category = u.Category,
        Points = u.Points,
        ImageUrl = u.Image is { Length: > 0 } ? UnitImageUrl(u.Id) : null,
        Stats = ParseStats(u.StatsJson),
        Rules = u.Rules,
        IsCustom = u.AuthorId is not null,
        AuthorName = u.AuthorId is null ? null : u.Author?.UserName,
    };

    public static ArmyListSummaryVm ToSummaryVm(ArmyList l) => new()
    {
        Id = l.Id,
        Name = l.Name,
        FactionId = l.FactionId,
        FactionName = l.Faction?.Name ?? string.Empty,
        PointsLimit = l.PointsLimit,
        PointsTotal = ArmyListService.CalculatePoints(l.Entries),
        UnitCount = l.Entries.Count,
        UpdatedAt = ToLocal(l.UpdatedAt),
        IsImported = l.IsImported,
    };

    public static ArmyListInput ToInput(ArmyList l) => new()
    {
        Name = l.Name,
        FactionId = l.FactionId,
        PointsLimit = l.PointsLimit,
        Entries = l.Entries
            .OrderBy(e => e.Id)
            .Select(e => new ArmyListEntryInput { UnitId = e.UnitId, ModelCount = e.ModelCount })
            .ToList(),
    };

    public static string UnitImageUrl(int unitId) => $"/units/{unitId}/image";

    public static Dictionary<string, string> ParseStats(string? json) =>
        ParseJson<Dictionary<string, string>>(json) ?? new();

    public static string SerializeStats(Dictionary<string, string> stats) => JsonSerializer.Serialize(stats, Json);

    /// <summary>Dates are stored in UTC; pages show server-local time.</summary>
    public static DateTime ToLocal(DateTime stored) =>
        DateTime.SpecifyKind(stored, DateTimeKind.Utc).ToLocalTime();

    private static T? ParseJson<T>(string? json) where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(json, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
