using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Services;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Pages;

// The main page after login: the user's army lists and the unit catalogue of the chosen system.
[Authorize]
public class HomeModel : SystemScopedPageModel
{
    private readonly IFactionRepository _factions;
    private readonly IUnitRepository _units;
    private readonly ArmyListService _armyLists;

    public HomeModel(IGameSystemRepository systems, IFactionRepository factions, IUnitRepository units, ArmyListService armyLists)
        : base(systems)
    {
        _factions = factions;
        _units = units;
        _armyLists = armyLists;
    }

    public List<FactionVm> Factions { get; set; } = new();

    /// <summary>All units of the selected system: the built-in catalogue plus the current user's custom units.</summary>
    public List<UnitVm> Units { get; set; } = new();

    /// <summary>The current user's army lists in the selected system (created and imported), newest first.</summary>
    public List<ArmyListSummaryVm> ArmyLists { get; set; } = new();

    [BindProperty]
    public IFormFile? ImportFile { get; set; }

    [BindProperty]
    public string? ImportText { get; set; }

    public async Task OnGetAsync()
    {
        await LoadPageDataAsync();
    }

    public async Task<IActionResult> OnPostImportAsync()
    {
        await LoadSystemsAsync();
        if (SystemId is null)
        {
            return BackToLists("There is no game system to import into.");
        }

        string? text = ImportText;
        if (ImportFile is { Length: > 0 })
        {
            if (ImportFile.Length > ArmyListService.MaxImportBytes)
            {
                return BackToLists("That file is too large to be an army list.");
            }

            using var reader = new StreamReader(ImportFile.OpenReadStream(), Encoding.UTF8);
            text = await reader.ReadToEndAsync();
        }

        var result = await _armyLists.ImportAsync(CurrentUserId, SystemId.Value, SelectedSystem.Name, text);
        if (!result.Succeeded)
        {
            return BackToLists("Import failed: " + string.Join(" ", result.Errors.Select(e => e.Message)));
        }

        var list = result.Value!;
        return BackToLists($"Imported \"{list.Name}\": " +
            ArmyListService.DescribePoints(ArmyListService.CalculatePoints(list.Entries), list.PointsLimit));
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        var result = await _armyLists.DeleteAsync(CurrentUserId, id);
        return BackToLists(result.Succeeded
            ? $"Deleted \"{result.Value!.Name}\"."
            : "That army list doesn't exist or isn't yours.");
    }

    public async Task<IActionResult> OnPostCopyAsync(int id)
    {
        var result = await _armyLists.CopyAsync(CurrentUserId, id);
        return BackToLists(result.Succeeded
            ? $"Created \"{result.Value!.Name}\"."
            : "That army list doesn't exist or isn't yours.");
    }

    /// <summary>Downloads a list as JSON; the file can be imported again (Import list).</summary>
    public async Task<IActionResult> OnGetExportAsync(int id)
    {
        var result = await _armyLists.ExportAsync(CurrentUserId, id);
        if (!result.Succeeded)
        {
            return NotFound();
        }

        var (fileName, json) = result.Value;
        return File(Encoding.UTF8.GetBytes(json), "application/json", fileName);
    }

    private IActionResult BackToLists(string message)
    {
        TempData["StatusMessage"] = message;
        return RedirectToPage("/Home", null, new { system = SystemId }, "lists");
    }

    private async Task LoadPageDataAsync()
    {
        await LoadSystemsAsync();
        if (SystemId is null)
        {
            return;
        }

        var userId = CurrentUserId;
        Factions = (await _factions.GetBySystemAsync(SystemId.Value)).Select(VmMapper.ToVm).ToList();
        Units = (await _units.GetAvailableForSystemAsync(SystemId.Value, userId)).Select(VmMapper.ToVm).ToList();
        ArmyLists = await _armyLists.GetSummariesAsync(userId, SystemId.Value);
    }
}
