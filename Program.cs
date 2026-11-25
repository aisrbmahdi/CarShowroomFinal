using System.IO.Compression;
using CarShowroom.Data;
using CarShowroom.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using CarShowroom.Helpers;

/// <summary>
/// جهان خودرو (CarShowroom) — ASP.NET Core 8 MVC entry point.
/// Wires SQL Server, Identity (login required by default), caches, ML, Telegram, and daily backup.
/// </summary>
var builder = WebApplication.CreateBuilder(args);

// EPPlus 8+ requires license before any ExcelPackage use (set once at startup).
OfficeOpenXml.ExcelPackage.License.SetNonCommercialPersonal("CarShowroom");

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

// Factory is Singleton with its own options; scoped DbContext is created per request from the factory.
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
{
    options.UseSqlServer(connectionString, sql =>
    {
        sql.EnableRetryOnFailure(maxRetryCount: 3);
        // Large inventory still uses the same business queries; allow slower cold plans.
        sql.CommandTimeout(180);
    });
});
builder.Services.AddScoped(sp =>
    sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[]
    {
        "application/javascript",
        "application/json",
        "text/css",
        "text/html",
        "image/svg+xml",
        "font/woff2",
        "application/font-woff2"
    });
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o =>
{
    o.Level = CompressionLevel.Fastest;
});
builder.Services.Configure<GzipCompressionProviderOptions>(o =>
{
    o.Level = CompressionLevel.Fastest;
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
builder.Services.AddSingleton<TelegramHttpOptions>();
builder.Services.AddSingleton<TelegramPublicWebSync>();
builder.Services.AddSingleton<ITelegramSocialService, TelegramSocialService>();
builder.Services.AddHostedService<TelegramSocialSyncHostedService>();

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

// On ≤16GB PCs, stop SQL Server from eating all RAM (default max memory is unlimited).
await SqlServerHostTuning.ApplyAsync(connectionString, app.Logger);

EntertainmentCultureLibrary.Initialize(app.Environment.ContentRootPath);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseResponseCompression();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Fingerprinted URLs (?v= from asp-append-version) are safe to cache long-term.
        if (ctx.Context.Request.Query.ContainsKey("v"))
            ctx.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        else
            ctx.Context.Response.Headers.CacheControl = "public,max-age=604800";
    }
});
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

// Opt-in bulk scale load (never seeds Notes unless CARSHOWROOM_BULK_INCLUDE_NOTES=1).
// Per-table: set CARSHOWROOM_BULK_EACH=10000000 (tops Customers/Cars/Links/Documents each to that count).
// Combined: set CARSHOWROOM_BULK_TARGET=12000000 then start the app once.
var includeNotes = string.Equals(
    Environment.GetEnvironmentVariable("CARSHOWROOM_BULK_INCLUDE_NOTES"),
    "1",
    StringComparison.OrdinalIgnoreCase);
var bulkEachRaw = Environment.GetEnvironmentVariable("CARSHOWROOM_BULK_EACH");
var bulkTargetRaw = Environment.GetEnvironmentVariable("CARSHOWROOM_BULK_TARGET");
var ranBulk = false;
if (long.TryParse(bulkEachRaw, out var bulkEach) && bulkEach > 0)
{
    Console.WriteLine($"CARSHOWROOM_BULK_EACH={bulkEach:N0} includeNotes={includeNotes}");
    await BulkScaleSeeder.TopUpEachTableToAsync(app.Services, bulkEach, includeNotes);
    ranBulk = true;
}
else if (long.TryParse(bulkTargetRaw, out var bulkTarget) && bulkTarget > 0)
{
    Console.WriteLine($"CARSHOWROOM_BULK_TARGET={bulkTarget:N0} includeNotes={includeNotes}");
    await BulkScaleSeeder.TopUpToAsync(app.Services, bulkTarget, includeNotes);
    ranBulk = true;
}

if (ranBulk &&
    string.Equals(
        Environment.GetEnvironmentVariable("CARSHOWROOM_BULK_EXIT_AFTER"),
        "1",
        StringComparison.OrdinalIgnoreCase))
{
    Console.WriteLine("CARSHOWROOM_BULK_EXIT_AFTER=1 — exiting without hosting.");
    return;
}

// Warm list totals instantly from partition metadata on mega DBs, then delay the
// heavy dashboard COUNT storm so early Cars→Customers navigation keeps the SQL pool.
_ = Task.Run(async () =>
{
    try
    {
        await Task.Delay(TimeSpan.FromSeconds(1));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var mem = scope.ServiceProvider.GetRequiredService<IMemoryCache>();
            var counts = scope.ServiceProvider.GetRequiredService<IListCountCache>();
            var approxCars = await DbScaleHints.GetApproxTableCountAsync(db, "Cars", mem);
            if (approxCars >= PerformanceDefaults.HugeDbCarThreshold)
            {
                var approxCust = await DbScaleHints.GetApproxTableCountAsync(db, "Customers", mem);
                var approxDocs = await DbScaleHints.GetApproxTableCountAsync(db, "Documents", mem);
                var ttl = PerformanceDefaults.ListCountCacheSeconds(approxCars);
                var carsN = (int)Math.Min(int.MaxValue, approxCars);
                var custN = (int)Math.Min(int.MaxValue, approxCust);
                var docsN = (int)Math.Min(int.MaxValue, approxDocs);
                await counts.GetOrCreateAsync(ListCountKeys.CarsAll, () => Task.FromResult(carsN), ttl);
                await counts.GetOrCreateAsync(ListCountKeys.CustomersAll, () => Task.FromResult(custN), ttl);
                await counts.GetOrCreateAsync(ListCountKeys.DocumentsAll, () => Task.FromResult(docsN), ttl);

                // Touch first-page seeks so Cars/Customers don't pay cold buffer-pool on first click.
                _ = await db.Customers.AsNoTracking()
                    .OrderByDescending(c => c.CreateAt).ThenByDescending(c => c.Id)
                    .Select(c => c.Id).Take(12).ToListAsync();
                _ = await db.Cars.AsNoTracking()
                    .Where(c => c.CarPositionId == 1)
                    .OrderByDescending(c => c.CreateAt).ThenByDescending(c => c.ChassisNumber)
                    .Select(c => c.ChassisNumber).Take(12).ToListAsync();
                _ = await db.Documents.AsNoTracking()
                    .OrderByDescending(d => d.Id).Select(d => d.Id).Take(12).ToListAsync();
            }
        }

        // Give interactive requests the buffer pool / connections first.
        await Task.Delay(TimeSpan.FromSeconds(45));
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var dash = scope.ServiceProvider.GetRequiredService<IDashboardStatsService>();
            await dash.GetAsync();
        }

        await DbInitializer.BackfillAsync(app.Services);
        await DbInitializer.EnsureScaleIndexesBackgroundAsync(app.Services);
    }
    catch
    {
        // Logged inside helpers; never crash the host.
    }
});

app.Run();
