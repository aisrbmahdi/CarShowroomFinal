using CarShowroom.Application.Abstractions;
using CarShowroom.Helpers;
using Microsoft.Extensions.DependencyInjection;

namespace CarShowroom.Application
{
    public static class DependencyInjection
    {
        public static IServiceCollection AddApplication(this IServiceCollection services)
        {
            services.AddScoped<IParkedCarsCounter, ParkedCarsCounter>();
            services.AddScoped<IListCountCache, ListCountCache>();
            return services;
        }
    }
}
