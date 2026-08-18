using CarShowroom.Application.Abstractions;
using CarShowroom.Data;
using CarShowroom.Helpers;
using CarShowroom.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CarShowroom.Infrastructure
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("DefaultConnection");

            services.AddDbContextFactory<ApplicationDbContext>(options =>
            {
                options.UseSqlServer(connectionString, sql =>
                {
                    sql.EnableRetryOnFailure(maxRetryCount: 3);
                    sql.CommandTimeout(60);
                });
            });

            services.AddScoped(sp =>
                sp.GetRequiredService<IDbContextFactory<ApplicationDbContext>>().CreateDbContext());
            services.AddScoped<IApplicationDbContext>(sp =>
                sp.GetRequiredService<ApplicationDbContext>());

            services.AddIdentity<ApplicationUser, IdentityRole>(options =>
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

            services.AddScoped<IDashboardStatsService, DashboardStatsService>();
            services.AddScoped<IBusinessInsightsService, BusinessInsightsService>();
            services.AddScoped<IEntertainmentHubService, EntertainmentHubService>();
            services.AddScoped<IBackupService, BackupService>();
            services.AddHostedService<BackupDailyHostedService>();
            services.AddSingleton<IMlPredictionService, MlPredictionService>();
            services.AddSingleton<TelegramHttpOptions>();
            services.AddSingleton<TelegramPublicWebSync>();
            services.AddSingleton<ITelegramSocialService, TelegramSocialService>();
            services.AddHostedService<TelegramSocialSyncHostedService>();

            return services;
        }
    }
}
