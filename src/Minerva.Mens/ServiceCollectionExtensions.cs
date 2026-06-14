using Microsoft.Extensions.DependencyInjection;
using Minerva.Core.Interfaces;

namespace Minerva.Mens;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the real MensService (Semantic Kernel + OpenAI).
    /// Checks the API key dynamically on each call — no restart required after Settings save.
    /// </summary>
    public static IServiceCollection AddMinervaAi(this IServiceCollection services)
    {
        services.AddSingleton<IMensService, MensService>();
        return services;
    }
}
