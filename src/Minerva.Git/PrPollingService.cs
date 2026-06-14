using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Git;

public class PrPollingService : IPrPollingService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AppSettings _settings;
    private readonly ILogger<PrPollingService> _logger;

    private CancellationTokenSource? _cts;
    private Task? _loopTask;

    public bool IsRunning => _loopTask is { IsCompleted: false };
    public event EventHandler? PrsRefreshed;

    public PrPollingService(
        IServiceScopeFactory scopeFactory,
        AppSettings settings,
        ILogger<PrPollingService> logger)
    {
        _scopeFactory = scopeFactory;
        _settings = settings;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken ct = default)
    {
        if (IsRunning) return Task.CompletedTask;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _loopTask = RunLoopAsync(_cts.Token);
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        if (_cts is null) return;
        await _cts.CancelAsync();
        if (_loopTask is not null)
            await _loopTask.ConfigureAwait(false);
    }

    public async Task RefreshNowAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        await FetchAndPersistAsync(scope.ServiceProvider);
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        _logger.LogInformation("PR polling started");
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await FetchAndPersistAsync(scope.ServiceProvider);
                var interval = TimeSpan.FromSeconds(Math.Max(30, _settings.Git.PrPollIntervalSeconds));
                await Task.Delay(interval, ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "PR poll cycle failed");
                try { await Task.Delay(TimeSpan.FromSeconds(30), ct); } catch { break; }
            }
        }
        _logger.LogInformation("PR polling stopped");
    }

    private async Task FetchAndPersistAsync(IServiceProvider sp)
    {
        var providers = sp.GetRequiredService<IEnumerable<IPullRequestService>>();
        var store = sp.GetRequiredService<IPullRequestStore>();
        var notifications = sp.GetRequiredService<INotificationService>();
        var slack = sp.GetRequiredService<ISlackService>();

        foreach (var provider in providers)
        {
            if (!provider.IsConfigured) continue;

            var author = provider.Provider == "GitHub"
                ? _settings.Git.GitHubUsername
                : _settings.Git.AzureDevOpsUsername;

            if (string.IsNullOrWhiteSpace(author))
            {
                _logger.LogWarning("{Provider} username not configured — skipping PR poll", provider.Provider);
                continue;
            }

            var result = await provider.GetOpenPrsForAuthorAsync(author);
            if (!result.Success)
            {
                _logger.LogWarning("PR fetch from {Provider} failed: {Error}", provider.Provider, result.Error);
                continue;
            }

            foreach (var pr in result.Data ?? [])
                await UpsertWithChangeDetectionAsync(pr, store, notifications, slack);
        }

        PrsRefreshed?.Invoke(this, EventArgs.Empty);
    }

    private static async Task UpsertWithChangeDetectionAsync(
        PullRequest incoming, IPullRequestStore store,
        INotificationService notifications, ISlackService slack)
    {
        var existing = await store.GetByExternalIdAsync(incoming.ExternalId, incoming.Provider);

        if (existing is not null && existing.Status != incoming.Status)
            await FireStatusChangeNotificationAsync(existing, incoming, notifications, slack);

        await store.UpsertAsync(incoming);
    }

    private static async Task FireStatusChangeNotificationAsync(
        PullRequest previous, PullRequest current,
        INotificationService notifications, ISlackService slack)
    {
        var (level, message) = current.Status switch
        {
            PullRequestStatus.Approved =>
                (NotificationLevel.Info, $"PR approved: {current.Title}"),
            PullRequestStatus.ChangesRequested =>
                (NotificationLevel.Warning, $"Changes requested on: {current.Title}"),
            PullRequestStatus.Merged =>
                (NotificationLevel.Info, $"PR merged: {current.Title}"),
            PullRequestStatus.Closed =>
                (NotificationLevel.Info, $"PR closed: {current.Title}"),
            _ =>
                (NotificationLevel.Info, $"PR status changed to {current.Status}: {current.Title}")
        };

        await notifications.AddAsync(new Notification
        {
            Title = $"[{current.Provider}] PR Update",
            Message = message,
            Level = level,
            Category = NotificationCategory.PullRequest,
            SourceId = $"{current.Provider}:{current.ExternalId}:{current.Status}",
            ActionUrl = current.Url
        });

        // Arachne — fire Slack notification
        await slack.SendPrNotificationAsync(current, message);
    }
}
