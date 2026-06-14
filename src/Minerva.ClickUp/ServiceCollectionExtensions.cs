using Microsoft.Extensions.DependencyInjection;
using Minerva.Core.Interfaces;

namespace Minerva.ClickUp;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMinervaClickUp(this IServiceCollection services)
    {
        services.AddHttpClient("clickup");
        services.AddScoped<IClickUpService, ClickUpService>();
        return services;
    }
}
