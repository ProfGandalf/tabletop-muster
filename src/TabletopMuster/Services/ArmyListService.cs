using System.Text.Json;
using System.Text.Json.Serialization;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Models;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Services;

/// <summary>
/// Army list rules: saving (with server-side validation and point calculation), copying,
/// deleting, export and import. Every method only touches lists owned by <c>userId</c>.
/// </summary>
public class ArmyListService
{
    public const int MaxEntries = 300;
    public const int MaxNameLength = 80;
    public const int MaxImportBytes = 512 * 1024;
    public const string ExportFormat = "tabletop-muster/army-list";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly IArmyListRepository _lists;
    private readonly IFactionRepository _factions;
    private readonly IUnitRepository _units;
    private readonly TimeProvider _clock;

    public ArmyListService(IArmyListRepository lists, IFactionRepository factions, IUnitRepository units, TimeProvider clock)
    {
        _lists = lists;
        _factions = factions;
        _units = units;
        _clock = clock;
    }

    /// <summary>Points total of a list: the sum of each squad's unit cost (US-06).</summary>
    public static int CalculatePoints(IEnumerable<ArmyListEntry> entries) =>
        entries.Sum(e => e.Unit?.Points ?? 0);

    /// <summary>A readable status line, e.g. "1150 / 1000 pts, 150 points over the limit." (US-07).</summary>
    public static string DescribePoints(int total, int limit) => total > limit
        ? $"{total} / {limit} pts, {total - limit} points over the limit."
        : $"{total} / {limit} pts, {limit - total} points left.";

    public async Task<List<ArmyListSummaryVm>> GetSummariesAsync(string userId, int systemId)
    {
        var lists = await _lists.GetForUserAsync(userId, systemId);
        return lists.Select(VmMapper.ToSummaryVm).ToList();
    }

    /// <summary>
    /// Creates a new list (<paramref name="id"/> null) or replaces list <paramref name="id"/>.
    /// The faction must belong to <paramref name="systemId"/> and every unit to that faction
    /// (catalogue or the user's own). Going over the points limit is allowed.
    /// </summary>
    public async Task<ServiceResult<ArmyList>> SaveAsync(string userId, int systemId, int? id, ArmyListInput input)
    {
        ArmyList? list = null;
        if (id is not null)
        {
            list = await _lists.GetOwnedAsync(id.Value, userId);
            if (list is null)
            {
                return ServiceResult<ArmyList>.Missing();
            }

            // An existing list stays in its own system, whatever the query string says.
            systemId = list.Faction.GameSystemId;
        }

        var result = new ServiceResult<ArmyList>();
        var name = (input.Name ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            result.AddError("Input.Name", "Give your army list a name.");
        }
        else if (name.Length > MaxNameLength)
        {
            result.AddError("Input.Name", $"Keep the name under {MaxNameLength} characters.");
        }

        if (input.PointsLimit is < 1 or > 100000)
        {
            result.AddError("Input.PointsLimit", "The points limit must be between 1 and 100,000.");
        }

        var faction = input.FactionId is null ? null : await _factions.GetByIdAsync(input.FactionId.Value);
        if (faction is null || faction.GameSystemId != systemId)
        {
            result.AddError("Input.FactionId", "Choose a faction from this game system.");
            return result;
        }

        var entries = input.Entries ?? new();
        if (entries.Count > MaxEntries)
        {
            result.AddError(string.Empty, $"An army list can have at most {MaxEntries} units.");
        }

        if (entries.Any(e => e.ModelCount is < 1 or > 100))
        {
            result.AddError(string.Empty, "A squad must have between 1 and 100 models.");
        }

        var available = (await _units.GetAvailableForFactionAsync(faction.Id, userId)).ToDictionary(u => u.Id);
        if (entries.Any(e => !available.ContainsKey(e.UnitId)))
        {
            result.AddError(string.Empty, $"Some units can't be used in {faction.Name} army lists. Remove them and try again.");
        }

        if (!result.Succeeded)
        {
            return result;
        }

        if (list is null)
        {
            list = new ArmyList { OwnerId = userId };
            await _lists.AddAsync(list);
        }
        else
        {
            _lists.RemoveEntries(list.Entries);
            list.Entries.Clear();
        }

        list.Name = name;
        list.FactionId = faction.Id;
        list.PointsLimit = input.PointsLimit;
        list.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        list.Entries.AddRange(entries.Select(e => new ArmyListEntry
        {
            UnitId = e.UnitId,
            Unit = available[e.UnitId],
            ModelCount = e.ModelCount,
        }));

        await _lists.SaveChangesAsync();
        return ServiceResult.Ok(list);
    }

    public async Task<ServiceResult<ArmyList>> DeleteAsync(string userId, int id)
    {
        var list = await _lists.GetOwnedAsync(id, userId);
        if (list is null)
        {
            return ServiceResult<ArmyList>.Missing();
        }

        _lists.Remove(list);
        await _lists.SaveChangesAsync();
        return ServiceResult.Ok(list);
    }

    /// <summary>Copies a list as "&lt;name&gt; (copy)" (US-11). The copy counts as created by the user.</summary>
    public async Task<ServiceResult<ArmyList>> CopyAsync(string userId, int id)
    {
        var source = await _lists.GetOwnedAsync(id, userId);
        if (source is null)
        {
            return ServiceResult<ArmyList>.Missing();
        }

        const string suffix = " (copy)";
        var name = source.Name.Length + suffix.Length > MaxNameLength
            ? source.Name[..(MaxNameLength - suffix.Length)] + suffix
            : source.Name + suffix;

        var copy = new ArmyList
        {
            OwnerId = userId,
            Name = name,
            FactionId = source.FactionId,
            PointsLimit = source.PointsLimit,
            UpdatedAt = _clock.GetUtcNow().UtcDateTime,
            IsImported = false,
            Entries = source.Entries
                .OrderBy(e => e.Id)
                .Select(e => new ArmyListEntry { UnitId = e.UnitId, ModelCount = e.ModelCount })
                .ToList(),
        };

        await _lists.AddAsync(copy);
        await _lists.SaveChangesAsync();
        return ServiceResult.Ok(copy);
    }

    /// <summary>Exports a list as JSON that <see cref="ImportAsync"/> can read back.</summary>
    public async Task<ServiceResult<(string FileName, string Json)>> ExportAsync(string userId, int id)
    {
        var list = await _lists.GetOwnedAsync(id, userId);
        if (list is null)
        {
            return ServiceResult<(string, string)>.Missing();
        }

        var doc = new ExportDocument
        {
            Format = ExportFormat,
            Version = 1,
            System = list.Faction.GameSystem.Name,
            Faction = list.Faction.Name,
            Name = list.Name,
            PointsLimit = list.PointsLimit,
            PointsTotal = CalculatePoints(list.Entries),
            Units = list.Entries
                .OrderBy(e => e.Id)
                .Select(e => new ExportUnit
                {
                    Name = e.Unit.Name,
                    Category = e.Unit.Category,
                    Points = e.Unit.Points,
                    Models = e.ModelCount,
                })
                .ToList(),
        };

        var safeName = new string(list.Name.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
        var fileName = (safeName.Length == 0 ? "army-list" : safeName) + ".json";
        return ServiceResult.Ok((fileName, JsonSerializer.Serialize(doc, Json)));
    }

    /// <summary>
    /// Imports a list exported by <see cref="ExportAsync"/> into <paramref name="systemId"/> and marks it as imported.
    /// The faction and units are matched by name; units must be in the catalogue or be the user's own.
    /// </summary>
    public async Task<ServiceResult<ArmyList>> ImportAsync(string userId, int systemId, string systemName, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return ServiceResult<ArmyList>.Fail(string.Empty, "Choose a file or paste an exported army list.");
        }

        if (text.Length > MaxImportBytes)
        {
            return ServiceResult<ArmyList>.Fail(string.Empty, "That file is too large to be an army list.");
        }

        ExportDocument? doc;
        try
        {
            doc = JsonSerializer.Deserialize<ExportDocument>(text, Json);
        }
        catch (JsonException)
        {
            doc = null;
        }

        if (doc is null || string.IsNullOrWhiteSpace(doc.Faction) || doc.Units is null)
        {
            return ServiceResult<ArmyList>.Fail(string.Empty,
                "Couldn't read that army list. Import a file exported from Tabletop Muster.");
        }

        if (!string.IsNullOrWhiteSpace(doc.System) && !doc.System.Trim().Equals(systemName, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult<ArmyList>.Fail(string.Empty,
                $"This list is for {doc.System.Trim()}. Switch to that game system to import it.");
        }

        var faction = (await _factions.GetBySystemAsync(systemId))
            .FirstOrDefault(f => f.Name.Equals(doc.Faction.Trim(), StringComparison.OrdinalIgnoreCase));
        if (faction is null)
        {
            return ServiceResult<ArmyList>.Fail(string.Empty,
                $"There is no faction called \"{doc.Faction.Trim()}\" in {systemName}.");
        }

        // Catalogue units win over custom units with the same name.
        var byName = (await _units.GetAvailableForFactionAsync(faction.Id, userId))
            .OrderBy(u => u.AuthorId is null ? 0 : 1)
            .GroupBy(u => u.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var missing = doc.Units
            .Select(u => (u.Name ?? string.Empty).Trim())
            .Where(n => !byName.ContainsKey(n))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (missing.Count > 0)
        {
            var shown = string.Join(", ", missing.Take(5).Select(n => n.Length == 0 ? "(no name)" : n));
            return ServiceResult<ArmyList>.Fail(string.Empty,
                $"Units not found in {faction.Name}: {shown}{(missing.Count > 5 ? ", …" : "")}. Add them as custom units first.");
        }

        var name = string.IsNullOrWhiteSpace(doc.Name) ? "Imported army list" : doc.Name.Trim();
        var input = new ArmyListInput
        {
            Name = name.Length > MaxNameLength ? name[..MaxNameLength] : name,
            FactionId = faction.Id,
            PointsLimit = doc.PointsLimit ?? 2000,
            Entries = doc.Units
                .Select(u => new ArmyListEntryInput
                {
                    UnitId = byName[(u.Name ?? string.Empty).Trim()].Id,
                    ModelCount = Math.Clamp(u.Models ?? 1, 1, 100),
                })
                .ToList(),
        };

        var result = await SaveAsync(userId, systemId, null, input);
        if (result.Succeeded)
        {
            result.Value!.IsImported = true;
            await _lists.SaveChangesAsync();
        }

        return result;
    }

    private class ExportDocument
    {
        public string? Format { get; set; }
        public int? Version { get; set; }
        public string? System { get; set; }
        public string? Faction { get; set; }
        public string? Name { get; set; }
        public int? PointsLimit { get; set; }
        public int? PointsTotal { get; set; }
        public List<ExportUnit>? Units { get; set; }
    }

    private class ExportUnit
    {
        public string? Name { get; set; }
        public string? Category { get; set; }
        public int? Points { get; set; }
        public int? Models { get; set; }
    }
}
