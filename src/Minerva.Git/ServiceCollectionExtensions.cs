using Microsoft.Extensions.DependencyInjection;
using Minerva.Core.Interfaces;
using Minerva.Git.AzureDevOps;
using Minerva.Git.GitHub;

namespace Minerva.Git;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMinervaGit(this IServiceCollection services)
    {
        services.AddHttpClient("github");
        services.AddHttpClient("azuredevops");
        services.AddHttpClient("clickup");

        services.AddSingleton<GitCommandRunner>();
        services.AddScoped<IGitService, GitService>();
        services.AddScoped<GitHubPrService>();
        services.AddScoped<AzureDevOpsPrService>();
        services.AddSingleton<IPrPollingService, PrPollingService>();
        services.AddScoped<ITicketService, TicketLookupService>();
        services.AddScoped<IPrBodyGenerator, PrBodyGenerator>();
        services.AddSingleton<DailyDigestService>();

        // Register the list of PR providers for polling/aggregation
        services.AddScoped<IEnumerable<IPullRequestService>>(sp => [
            sp.GetRequiredService<GitHubPrService>(),
            sp.GetRequiredService<AzureDevOpsPrService>()
        ]);

        return services;
    }
}
