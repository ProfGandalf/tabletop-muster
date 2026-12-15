using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Models;
using TabletopMuster.Services;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Pages.Units;

// Custom (homebrew) unit form (US-08). /Units/Edit?system=1 creates a unit, /Units/Edit?id=7 edits one of the user's own units.
// A saved unit shows up in the catalogue and in the army list editor of its faction — only for its author.
[Authorize]
public class EditModel : SystemScopedPageModel
{
    private readonly IFactionRepository _factions;
    private readonly IUnitRepository _units;

    public EditModel(IGameSystemRepository systems, IFactionRepository factions, IUnitRepository units)
        : base(systems)
    {
        _factions = factions;
        _units = units;
    }

    [BindProperty(SupportsGet = true)]
    public int? Id { get; set; }

    [BindProperty]
    public UnitInput Input { get; set; } = new();

    public List<FactionVm> Factions { get; set; } = new();
    public bool IsNew => Id is null;
    public bool HasImage { get; set; }
    public string? ImageUrl => HasImage && Id is not null ? VmMapper.UnitImageUrl(Id.Value) : null;
    public override bool AllowSystemSwitch => IsNew;

    public class UnitInput
    {
        [Required(ErrorMessage = "Give the unit a name.")]
        [StringLength(80, ErrorMessage = "Keep the name under 80 characters.")]
        [Display(Name = "Unit name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Choose a faction.")]
        [Display(Name = "Faction")]
        public int? FactionId { get; set; }

        [Required(ErrorMessage = "Enter the points cost.")]
        [Range(0, 10000, ErrorMessage = "The points cost must be between 0 and 10,000.")]
        [Display(Name = "Points cost")]
        public int? Points { get; set; }

        [Required(ErrorMessage = "Choose a category.")]
        [StringLength(40, ErrorMessage = "Keep the category under 40 characters.")]
        [Display(Name = "Category")]
        public string Category { get; set; } = string.Empty;

        /// <summary>Stat values keyed by the system's stat keys (Input.Stats[M], Input.Stats[T], ...).</summary>
        public Dictionary<string, string?> Stats { get; set; } = new();

        [StringLength(4000, ErrorMessage = "Keep the rules under 4,000 characters.")]
        [Display(Name = "Rules and abilities")]
        public string? Rules { get; set; }

        [Display(Name = "Picture (optional)")]
        public IFormFile? Image { get; set; }

        [Display(Name = "Remove the current picture")]
        public bool RemoveImage { get; set; }
    }

    public async Task<IActionResult> OnGetAsync()
    {
        if (Id is not null)
        {
            var unit = await _units.GetOwnedUnitAsync(Id.Value, CurrentUserId);
            if (unit is null)
            {
                return NotFound();
            }

            SystemId = unit.Faction.GameSystemId;
            HasImage = unit.Image is { Length: > 0 };
            Input = new UnitInput
            {
                Name = unit.Name,
                FactionId = unit.FactionId,
                Points = unit.Points,
                Category = unit.Category,
                Rules = unit.Rules,
                Stats = VmMapper.ParseStats(unit.StatsJson).ToDictionary(p => p.Key, p => (string?)p.Value),
            };
        }

        await LoadPageDataAsync();
        if (IsNew && Input.Category.Length == 0)
        {
            Input.Category = SelectedSystem.Categories.FirstOrDefault() ?? string.Empty;
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        Unit? unit = null;
        if (Id is not null)
        {
            unit = await _units.GetOwnedUnitAsync(Id.Value, CurrentUserId);
            if (unit is null)
            {
                return NotFound();
            }

            SystemId = unit.Faction.GameSystemId;
            HasImage = unit.Image is { Length: > 0 };
        }

        await LoadPageDataAsync();

        var faction = Input.FactionId is null ? null : await _factions.GetByIdAsync(Input.FactionId.Value);
        if (Input.FactionId is not null && (faction is null || faction.GameSystemId != SystemId))
        {
            ModelState.AddModelError("Input.FactionId", "Choose a faction from this game system.");
        }

        byte[]? image = null;
        if (Input.Image is { Length: > 0 })
        {
            if (Input.Image.Length > UnitImage.MaxBytes)
            {
                ModelState.AddModelError("Input.Image", "The picture must be 1 MB or smaller.");
            }
            else
            {
                using var ms = new MemoryStream();
                await Input.Image.CopyToAsync(ms);
                image = ms.ToArray();
                if (UnitImage.DetectContentType(image) is null)
                {
                    ModelState.AddModelError("Input.Image", "Upload a PNG, JPEG, GIF or WebP picture.");
                }
            }
        }

        // Only keep the stats this system defines; values are short free text ("6\"", "3+", "D6").
        var stats = new Dictionary<string, string>();
        foreach (var def in SelectedSystem.Stats)
        {
            var value = Input.Stats.GetValueOrDefault(def.Key)?.Trim();
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            if (value.Length > 10)
            {
                ModelState.AddModelError(string.Empty, $"{def.Name} must be 10 characters or fewer.");
            }

            stats[def.Key] = value;
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        if (unit is null)
        {
            unit = new Unit { AuthorId = CurrentUserId };
            await _units.AddUnitAsync(unit);
        }

        unit.Name = Input.Name.Trim();
        unit.FactionId = faction!.Id;
        unit.Points = Input.Points!.Value;
        unit.Category = Input.Category.Trim();
        unit.Rules = string.IsNullOrWhiteSpace(Input.Rules) ? null : Input.Rules.Trim();
        unit.StatsJson = VmMapper.SerializeStats(stats);
        if (image is not null)
        {
            unit.Image = image;
        }
        else if (Input.RemoveImage)
        {
            unit.Image = null;
        }

        await _units.SaveChangesAsync();
        TempData["StatusMessage"] = $"Saved custom unit \"{unit.Name}\". You can now add it to {faction.Name} army lists.";
        return RedirectToPage("/Home", null, new { system = SystemId }, "catalogue");
    }

    public async Task<IActionResult> OnPostDeleteAsync()
    {
        if (Id is null)
        {
            return NotFound();
        }

        var unit = await _units.GetOwnedUnitAsync(Id.Value, CurrentUserId);
        if (unit is null)
        {
            return NotFound();
        }

        var systemId = unit.Faction.GameSystemId;
        if (await _units.IsUsedInArmyListsAsync(unit.Id))
        {
            TempData["StatusMessage"] = $"\"{unit.Name}\" is used in an army list. Remove it from your lists before deleting it.";
            return RedirectToPage("/Units/Edit", new { id = unit.Id });
        }

        _units.RemoveUnit(unit);
        await _units.SaveChangesAsync();
        TempData["StatusMessage"] = $"Deleted custom unit \"{unit.Name}\".";
        return RedirectToPage("/Home", null, new { system = systemId }, "catalogue");
    }

    private async Task LoadPageDataAsync()
    {
        await LoadSystemsAsync();
        if (SystemId is not null)
        {
            Factions = (await _factions.GetBySystemAsync(SystemId.Value)).Select(VmMapper.ToVm).ToList();
        }
    }
}
