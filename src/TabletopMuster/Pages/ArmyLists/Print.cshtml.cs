using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.Security.Claims;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Services;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Pages.ArmyLists;

/// <summary>Printer-friendly view of one army list (US-12): /ArmyLists/Print?id=5.</summary>
[Authorize]
public class PrintModel : PageModel
{
    private readonly IArmyListRepository _lists;

    public PrintModel(IArmyListRepository lists)
    {
        _lists = lists;
    }

    public ArmyListSummaryVm List { get; set; } = new();
    public GameSystemVm System { get; set; } = new();

    /// <summary>Squads grouped by unit (same unit + same model count = one row), in the system's category order.</summary>
    public List<PrintRow> Rows { get; set; } = new();

    public record PrintRow(UnitVm Unit, int Squads, int ModelsPerSquad, int Points);

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var list = await _lists.GetOwnedAsync(id, userId);
        if (list is null)
        {
            return NotFound();
        }

        System = VmMapper.ToVm(list.Faction.GameSystem);
        List = VmMapper.ToSummaryVm(list);

        var order = System.Categories;
        Rows = list.Entries
            .GroupBy(e => (e.UnitId, e.ModelCount))
            .Select(g =>
            {
                var unit = g.First().Unit;
                unit.Faction = list.Faction;
                return new PrintRow(VmMapper.ToVm(unit), g.Count(), g.Key.ModelCount, g.Count() * unit.Points);
            })
            .OrderBy(r => order.IndexOf(r.Unit.Category) is var i && i < 0 ? int.MaxValue : i)
            .ThenBy(r => r.Unit.Name)
            .ThenBy(r => r.ModelsPerSquad)
            .ToList();

        return Page();
    }
}
