using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Services;
using TabletopMuster.ViewModels;

namespace TabletopMuster.Pages;

/// <summary>
/// Base class for the logged-in pages that work inside one game system.
/// The chosen system travels in the query string (?system=1) and drives the picker in the navbar.
/// The last chosen system is remembered in a cookie and used when ?system is missing.
/// </summary>
public abstract class SystemScopedPageModel : PageModel
{
    public const string SystemCookie = "tm.system";

    private readonly IGameSystemRepository _systems;

    protected SystemScopedPageModel(IGameSystemRepository systems)
    {
        _systems = systems;
    }

    [BindProperty(Name = "system", SupportsGet = true)]
    public int? SystemId { get; set; }

    public List<GameSystemVm> Systems { get; set; } = new();
    public GameSystemVm SelectedSystem { get; set; } = new();

    /// <summary>False on pages where switching system would throw away work (the list editor).</summary>
    public virtual bool AllowSystemSwitch => true;

    /// <summary>Id of the logged-in user (all scoped pages require login).</summary>
    protected string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("This page requires a logged-in user.");

    protected async Task LoadSystemsAsync()
    {
        Systems = (await _systems.GetAllAsync()).Select(VmMapper.ToVm).ToList();

        var wanted = SystemId ?? ReadSystemCookie();
        SelectedSystem = Systems.FirstOrDefault(s => s.Id == wanted)
            ?? Systems.FirstOrDefault()
            ?? new GameSystemVm { Name = "No game systems" };
        SystemId = Systems.Count > 0 ? SelectedSystem.Id : null;

        if (SystemId is not null)
        {
            Response.Cookies.Append(SystemCookie, SystemId.Value.ToString(CultureInfo.InvariantCulture), new CookieOptions
            {
                HttpOnly = true,
                IsEssential = true,
                SameSite = SameSiteMode.Lax,
                Expires = DateTimeOffset.UtcNow.AddYears(1),
            });
        }
    }

    private int? ReadSystemCookie() =>
        int.TryParse(Request.Cookies[SystemCookie], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : null;
}
