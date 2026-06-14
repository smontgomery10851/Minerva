using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Git;

/// <summary>
/// Quinquatria — sends the morning PR digest to Slack each day.
/// Fires once at the configured time (default 08:30) if Slack is configured.
/// </summary>
public class DailyDigestService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly AppSettings _settings;
    private readonly ILogger<DailyDigestService> _logger;

    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private DateOnly _lastFired = DateOnly.MinValue;

    public DailyDigestService(
        IServiceScopeFactory scopeFactory,
        AppSettings settings,
        ILogger<DailyDigestService> logger)
    {
        _scopeFactory = scopeFactory;
        _settings = settings;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken ct = default)
    {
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

    private async Task RunLoopAsync(CancellationToken ct)
    {
        _logger.LogInformation("Daily digest service started");
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var now = DateTime.Now;
                var digestTime = new TimeOnly(8, 30); // 08:30 local time
                var today = DateOnly.FromDateTime(now);
                var currentTime = TimeOnly.FromDateTime(now);

                if (today > _lastFired && currentTime >= digestTime)
                {
                    _lastFired = today;
                    await SendDigestAsync();
                }

                // Check every 5 minutes
                await Task.Delay(TimeSpan.FromMinutes(5), ct);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Daily digest error");
                await Task.Delay(TimeSpan.FromMinutes(10), ct).ConfigureAwait(false);
            }
        }
    }

    private async Task SendDigestAsync()
    {
        using var scope = _scopeFactory.CreateScope();
        var slack = scope.ServiceProvider.GetRequiredService<ISlackService>();
        if (!slack.IsConfigured) return;

        var store = scope.ServiceProvider.GetRequiredService<IPullRequestStore>();
        var prs = await store.GetOpenAsync();

        var open = prs.Count;
        var awaitingReview = prs.Count(p => p.Status == PullRequestStatus.Open);
        var changesRequested = prs.Count(p => p.Status == PullRequestStatus.ChangesRequested);
        var approved = prs.Count(p => p.Status == PullRequestStatus.Approved);

        _logger.LogInformation(
            "Sending daily digest: {Open} open, {Approved} approved, {Changes} changes",
            open, approved, changesRequested);

        await slack.SendDailyDigestAsync(open, awaitingReview, changesRequested, approved);
    }
}
