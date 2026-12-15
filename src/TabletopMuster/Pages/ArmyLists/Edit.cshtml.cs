using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Services;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Pages.ArmyLists;

// The army list editor. /ArmyLists/Edit?system=1 creates a new list, /ArmyLists/Edit?id=5 edits an existing one.
// The browser keeps the points total up to date; on save the whole list arrives in Input
// (one Input.Entries item per squad) and the server validates it and recalculates the points.
[Authorize]
public class EditModel : SystemScopedPageModel
{
    private readonly IArmyListRepository _lists;
    private readonly IFactionRepository _factions;
    private readonly IUnitRepository _units;
    private readonly ArmyListService _armyLists;

    public EditModel(IGameSystemRepository systems, IArmyListRepository lists, IFactionRepository factions,
        IUnitRepository units, ArmyListService armyLists)
        : base(systems)
    {
        _lists = lists;
        _factions = factions;
        _units = units;
        _armyLists = armyLists;
    }

    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    [BindProperty]
    public ArmyListInput Input { get; set; } = new();

    public List<FactionVm> Factions { get; set; } = new();

    /// <summary>Units the user can add: the selected system's catalogue plus their own custom units.</summary>
    public List<UnitVm> Units { get; set; } = new();

    public bool IsNew => Id is null;

    // Switching system in the middle of editing would lose the list, so the navbar shows it as text.
    public override bool AllowSystemSwitch => false;

    public async Task<IActionResult> OnGetAsync()
    {
        if (Id is not null)
        {
            // Only the owner can open a list; anyone else gets 404.
            var list = await _lists.GetOwnedAsync(Id.Value, CurrentUserId);
            if (list is null)
            {
                return NotFound();
            }

            SystemId = list.Faction.GameSystemId;
            Input = VmMapper.ToInput(list);
        }

        await LoadPageDataAsync();
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (Id is not null)
        {
            var list = await _lists.GetOwnedAsync(Id.Value, CurrentUserId);
            if (list is null)
            {
                return NotFound();
            }

            SystemId = list.Faction.GameSystemId;
        }

        await LoadPageDataAsync();
        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (SystemId is null)
        {
            ModelState.AddModelError(string.Empty, "There is no game system to build an army list in.");
            return Page();
        }

        var result = await _armyLists.SaveAsync(CurrentUserId, SystemId.Value, Id, Input);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (!result.Succeeded)
        {
            foreach (var (key, message) in result.Errors)
            {
                ModelState.AddModelError(key, message);
            }

            return Page();
        }

        var saved = result.Value!;
        TempData["StatusMessage"] = $"Saved \"{saved.Name}\": " +
            ArmyListService.DescribePoints(ArmyListService.CalculatePoints(saved.Entries), saved.PointsLimit);
        return RedirectToPage("/Home", null, new { system = SystemId }, "lists");
    }

    private async Task LoadPageDataAsync()
    {
        await LoadSystemsAsync();
        if (SystemId is null)
        {
            return;
        }

        Factions = (await _factions.GetBySystemAsync(SystemId.Value)).Select(VmMapper.ToVm).ToList();
        Units = (await _units.GetAvailableForSystemAsync(SystemId.Value, CurrentUserId)).Select(VmMapper.ToVm).ToList();
    }
}
