using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TabletopMuster.Data;
using TabletopMuster.Data.Repositories;
using TabletopMuster.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<TabletopContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentity<IdentityUser, IdentityRole>(options => {
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<TabletopContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options => {
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<IGameSystemRepository, GameSystemRepository>();
builder.Services.AddScoped<IFactionRepository, FactionRepository>();
builder.Services.AddScoped<IUnitRepository, UnitRepository>();
builder.Services.AddScoped<IArmyListRepository, ArmyListRepository>();
builder.Services.AddScoped<ArmyListService>();

builder.Services.AddRazorPages();

var app = builder.Build();

// Creates the SQLite file, applies migrations and seeds the built-in catalogue on first start.
await DbSeeder.InitializeAsync(app.Services);

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

// Unit pictures. Catalogue pictures are visible to every logged-in user, custom ones only to their author.
app.MapGet("/units/{id:int}/image", async (int id, ClaimsPrincipal user, IUnitRepository units) =>
{
    var userId = user.FindFirstValue(ClaimTypes.NameIdentifier)!;
    var unit = await units.GetVisibleUnitAsync(id, userId);
    if (unit?.Image is not { Length: > 0 } image || UnitImage.DetectContentType(image) is not { } contentType)
    {
        return Results.NotFound();
    }

    return Results.File(image, contentType);
}).RequireAuthorization();

app.Run();

// Lets integration tests start the app with WebApplicationFactory<Program>.
public partial class Program { }
