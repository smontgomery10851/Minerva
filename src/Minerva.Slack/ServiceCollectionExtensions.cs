using Microsoft.Extensions.DependencyInjection;
using Minerva.Core.Interfaces;

namespace Minerva.Slack;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMinervaSlack(this IServiceCollection services)
    {
        services.AddHttpClient("slack");
        services.AddScoped<ISlackService, SlackService>();
        return services;
    }
}
