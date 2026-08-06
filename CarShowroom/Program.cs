using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using CarShowroom.Helpers;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// Factory is Singleton with its own options; scoped DbContext is created per request from the factory.
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
{
    options.UseSqlServer(connectionString, sql =>
    {
        sql.EnableRetryOnFailure(maxRetryCount: 3);
        sql.CommandTimeout(60);
    });
});
builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});

// Keep relaxed password rules so existing admin "4070" continues to work
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.SignIn.RequireConfirmedAccount = false;
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 4;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 8;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultUI()
.AddDefaultTokenProviders();

builder.Services.AddMemoryCache();
builder.Services.AddHttpClient();
builder.Services.AddScoped<IParkedCarsCounter, ParkedCarsCounter>();
builder.Services.AddScoped<IListCountCache, ListCountCache>();
builder.Services.AddScoped<IDashboardStatsService, DashboardStatsService>();
builder.Services.AddScoped<IBusinessInsightsService, BusinessInsightsService>();
builder.Services.AddScoped<IEntertainmentHubService, EntertainmentHubService>();
builder.Services.AddScoped<IBackupService, BackupService>();
builder.Services.AddHostedService<BackupDailyHostedService>();
builder.Services.AddSingleton<IMlPredictionService, MlPredictionService>();

builder.Services.AddControllersWithViews(options =>
{
    // Require login by default; anonymous only where explicitly allowed
    var policy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.Filters.Add(new AuthorizeFilter(policy));
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Home/Login";
    options.AccessDeniedPath = "/Home/AccessDenied";
    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});

var app = builder.Build();

EntertainmentCultureLibrary.Initialize(app.Environment.ContentRootPath);

// Usage: dotnet run -- --bulk-seed 1000000
if (args.Any(a => string.Equals(a, "--bulk-seed", StringComparison.OrdinalIgnoreCase)))
{
    var idx = Array.FindIndex(args, a => string.Equals(a, "--bulk-seed", StringComparison.OrdinalIgnoreCase));
    var count = 1_000_000;
    if (idx >= 0 && idx + 1 < args.Length && int.TryParse(args[idx + 1], out var parsed) && parsed > 0)
        count = parsed;

    var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("BulkDataSeeder");
    Console.WriteLine($"Starting bulk seed for ~{count:N0} rows per main table (Persian sample data)…");
    Console.WriteLine("This can take a long time and use several GB of disk. Do not stop mid-run if possible.");
    await BulkDataSeeder.SeedAsync(app.Services, count, logger);
    return;
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseResponseCompression();
app.UseStaticFiles();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    await DbInitializer.InitializeAsync(services);
}

app.Run();
