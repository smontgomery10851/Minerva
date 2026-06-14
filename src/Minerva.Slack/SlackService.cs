using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Slack;

/// <summary>
/// Arachne — the weaver who connects threads outward.
/// Sends notifications to Slack via incoming webhooks (primary) or bot token (fallback).
/// </summary>
public class SlackService : ISlackService
{
    private readonly HttpClient _http;
    private readonly AppSettings _settings;
    private readonly ILogger<SlackService> _logger;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.Slack.WebhookUrl) ||
        !string.IsNullOrWhiteSpace(_settings.Slack.BotToken);

    public SlackService(IHttpClientFactory factory, AppSettings settings, ILogger<SlackService> logger)
    {
        _http = factory.CreateClient("slack");
        _settings = settings;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(settings.Slack.BotToken))
        {
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", settings.Slack.BotToken);
        }
    }

    public async Task<OperationResult> SendMessageAsync(string channel, string text)
    {
        if (!IsConfigured)
            return OperationResult.Fail("Slack not configured.");

        return await PostAsync(channel, text, blocks: null);
    }

    public async Task<OperationResult> SendPrNotificationAsync(PullRequest pr, string eventDescription)
    {
        if (!IsConfigured) return OperationResult.Ok();

        var channel = _settings.Slack.DefaultChannel ?? "#general";
        var statusEmoji = pr.Status switch
        {
            PullRequestStatus.Approved => ":white_check_mark:",
            PullRequestStatus.ChangesRequested => ":x:",
            PullRequestStatus.Merged => ":merged:",
            PullRequestStatus.Closed => ":no_entry:",
            PullRequestStatus.Draft => ":pencil:",
            _ => ":pull-request:"
        };

        var ticketRef = pr.LinkedTicketId is not null ? $"[{pr.LinkedTicketId}] " : string.Empty;
        var urlText = pr.Url is not null ? $"<{pr.Url}|View PR>" : string.Empty;

        var text = $"{statusEmoji} *{eventDescription}*\n" +
                   $"*{ticketRef}{pr.Title}*\n" +
                   $"`{pr.SourceBranch}` → `{pr.TargetBranch}` — {pr.Provider}\n" +
                   urlText;

        return await PostAsync(channel, text, blocks: null);
    }

    public async Task<OperationResult> SendReviewNudgeAsync(PullRequest pr, string reviewerHandle)
    {
        if (!IsConfigured) return OperationResult.Ok();

        var channel = _settings.Slack.DefaultChannel ?? "#general";
        var ticketRef = pr.LinkedTicketId is not null ? $"[{pr.LinkedTicketId}] " : string.Empty;
        var urlText = pr.Url is not null ? $" <{pr.Url}|Review PR>" : string.Empty;
        var text = $":hourglass_flowing_sand: {reviewerHandle} — review requested: " +
                   $"*{ticketRef}{pr.Title}*{urlText}";

        return await PostAsync(channel, text, blocks: null);
    }

    public async Task<OperationResult> SendClickUpAlertAsync(ClickUpTask task, string changeDescription)
    {
        if (!IsConfigured) return OperationResult.Ok();

        var channel = _settings.Slack.DefaultChannel ?? "#general";
        var urlText = task.Url is not null ? $" <{task.Url}|View Task>" : string.Empty;
        var text = $":clickup: *ClickUp update* — {changeDescription}\n*{task.Name}*{urlText}";

        return await PostAsync(channel, text, blocks: null);
    }

    public async Task<OperationResult> SendDailyDigestAsync(
        int openPrs, int awaitingReview, int changesRequested, int readyToMerge)
    {
        if (!IsConfigured) return OperationResult.Ok();

        var channel = _settings.Slack.DefaultChannel ?? "#general";
        var sb = new StringBuilder();
        sb.AppendLine(":owl: *Minerva — Daily PR Digest*");
        sb.AppendLine();
        sb.AppendLine($":pull-request:  Open PRs: *{openPrs}*");
        if (awaitingReview > 0) sb.AppendLine($":eyes:  Awaiting review: *{awaitingReview}*");
        if (changesRequested > 0) sb.AppendLine($":x:  Changes requested: *{changesRequested}*");
        if (readyToMerge > 0) sb.AppendLine($":white_check_mark:  Ready to merge: *{readyToMerge}*");

        return await PostAsync(channel, sb.ToString(), blocks: null);
    }

    private async Task<OperationResult> PostAsync(string channel, string text, object? blocks)
    {
        try
        {
            // Prefer webhook (no channel param needed)
            if (!string.IsNullOrWhiteSpace(_settings.Slack.WebhookUrl))
            {
                var payload = JsonSerializer.Serialize(new { text });
                var content = new StringContent(payload, Encoding.UTF8, "application/json");
                var resp = await _http.PostAsync(_settings.Slack.WebhookUrl, content);
                if (!resp.IsSuccessStatusCode)
                {
                    var body = await resp.Content.ReadAsStringAsync();
                    _logger.LogWarning("Slack webhook returned {Status}: {Body}", resp.StatusCode, body);
                    return OperationResult.Fail($"Slack webhook error: {resp.StatusCode}");
                }
                return OperationResult.Ok();
            }

            // Bot token fallback: POST /api/chat.postMessage
            if (!string.IsNullOrWhiteSpace(_settings.Slack.BotToken))
            {
                var payload = JsonSerializer.Serialize(new { channel, text });
                var content = new StringContent(payload, Encoding.UTF8, "application/json");
                var resp = await _http.PostAsync("https://slack.com/api/chat.postMessage", content);
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
                {
                    var err = doc.RootElement.TryGetProperty("error", out var e) ? e.GetString() : "unknown";
                    _logger.LogWarning("Slack API error: {Error}", err);
                    return OperationResult.Fail($"Slack API error: {err}");
                }
                return OperationResult.Ok();
            }

            return OperationResult.Fail("No Slack transport configured.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Slack send failed");
            return OperationResult.Fail(ex.Message);
        }
    }
}
