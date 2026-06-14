using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.Services;

/// <summary>
/// Background service that Slack-pings a reviewer when a PR has been open
/// longer than ReviewNudgeAfterHours without receiving a review.
/// Nudge cooldown: 24 hours per PR to avoid repeated pings.
/// </summary>
public sealed class ReviewNudgeService
{
    private readonly IPullRequestStore _store;
    private readonly ISlackService _slack;
    private readonly AppSettings _settings;
    private readonly ILogger<ReviewNudgeService> _logger;

    // key = PR URL (or ExternalId), value = when we last sent a nudge
    private readonly Dictionary<string, DateTime> _nudgedAt = new();

    private bool _started;
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan NudgeCooldown = TimeSpan.FromHours(24);

    public ReviewNudgeService(
        IPullRequestStore store,
        ISlackService slack,
        AppSettings settings,
        ILogger<ReviewNudgeService> logger)
    {
        _store = store;
        _slack = slack;
        _settings = settings;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        if (_started) return;
        _started = true;

        _ = Task.Run(async () =>
        {
            // Wait a few minutes after startup before first check
            await Task.Delay(TimeSpan.FromMinutes(3), ct);

            while (!ct.IsCancellationRequested)
            {
                try { await CheckAndNudgeAsync(); }
                catch (Exception ex) { _logger.LogWarning(ex, "Review nudge check failed"); }

                await Task.Delay(CheckInterval, ct);
            }
        }, ct);
    }

    private async Task CheckAndNudgeAsync()
    {
        if (!_settings.Git.ReviewNudgeEnabled) return;
        if (!_slack.IsConfigured) return;

        var reviewerHandle = _settings.Git.ReviewerSlackHandle;
        if (string.IsNullOrWhiteSpace(reviewerHandle)) return;

        var thresholdHours = _settings.Git.ReviewNudgeAfterHours;
        var threshold = TimeSpan.FromHours(thresholdHours);
        var now = DateTime.UtcNow;

        IReadOnlyList<PullRequest> prs;
        try { prs = await _store.GetOpenAsync(); }
        catch { return; }

        foreach (var pr in prs)
        {
            // Only nudge for truly open (awaiting review) PRs
            if (pr.Status != PullRequestStatus.Open) continue;

            var age = now - pr.CreatedUtc;
            if (age < threshold) continue;

            var key = pr.Url ?? $"{pr.Provider}:{pr.ExternalId}";

            // Respect cooldown — don't ping more than once per 24h per PR
            if (_nudgedAt.TryGetValue(key, out var lastNudge) &&
                now - lastNudge < NudgeCooldown)
                continue;

            var result = await _slack.SendReviewNudgeAsync(pr, reviewerHandle);
            if (result.Success)
            {
                _nudgedAt[key] = now;
                _logger.LogInformation(
                    "Review nudge sent for PR '{Title}' (age {Hours:0.0}h)",
                    pr.Title, age.TotalHours);
            }
        }

        // Prune stale entries for closed PRs
        var activePrKeys = prs
            .Select(p => p.Url ?? $"{p.Provider}:{p.ExternalId}")
            .ToHashSet();
        foreach (var key in _nudgedAt.Keys.Where(k => !activePrKeys.Contains(k)).ToList())
            _nudgedAt.Remove(key);
    }
}
