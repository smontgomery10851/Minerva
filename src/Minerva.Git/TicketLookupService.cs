using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Git;

/// <summary>
/// Resolves ticket IDs (e.g. "ENG-15318") to TicketSummary by checking ClickUp then Azure DevOps.
/// Results are cached in memory for the process lifetime to avoid hammering APIs.
/// </summary>
public class TicketLookupService : ITicketService
{
    private readonly AppSettings _settings;
    private readonly IHttpClientFactory _factory;
    private readonly ILogger<TicketLookupService> _logger;
    private readonly Dictionary<string, TicketSummary?> _cache = new(StringComparer.OrdinalIgnoreCase);

    public TicketLookupService(AppSettings settings, IHttpClientFactory factory, ILogger<TicketLookupService> logger)
    {
        _settings = settings;
        _factory = factory;
        _logger = logger;
    }

    public async Task<TicketSummary?> GetByIdAsync(string ticketId)
    {
        if (string.IsNullOrWhiteSpace(ticketId)) return null;

        if (_cache.TryGetValue(ticketId, out var cached)) return cached;

        var result = await ResolveAsync(ticketId);
        _cache[ticketId] = result;
        return result;
    }

    private async Task<TicketSummary?> ResolveAsync(string ticketId)
    {
        // Try ClickUp if prefix matches configured prefix
        if (ShouldTryClickUp(ticketId))
        {
            var cu = await TryClickUpAsync(ticketId);
            if (cu is not null) return cu;
        }

        // Try ADO if the ID contains a number part
        if (ShouldTryAdo())
        {
            var adoId = ExtractNumericId(ticketId);
            if (adoId is not null)
            {
                var ado = await TryAdoWorkItemAsync(adoId);
                if (ado is not null) return ado;
            }
        }

        return null;
    }

    private bool ShouldTryClickUp(string ticketId)
    {
        if (!_settings.ClickUp.IsConfigured()) return false;
        var prefix = _settings.ClickUp.TaskIdPrefix;
        if (string.IsNullOrWhiteSpace(prefix)) return false;
        return ticketId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private bool ShouldTryAdo() =>
        !string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsToken) &&
        !string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsOrg);

    private async Task<TicketSummary?> TryClickUpAsync(string ticketId)
    {
        try
        {
            var http = _factory.CreateClient("clickup");
            http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", _settings.ClickUp.PersonalApiToken);

            // ClickUp custom task ID lookup: GET /task/{custom_id}?custom_task_ids=true&team_id={team_id}
            var teamId = _settings.ClickUp.TeamId;
            var url = $"https://api.clickup.com/api/v2/task/{Uri.EscapeDataString(ticketId)}" +
                      $"?custom_task_ids=true&team_id={teamId}";

            var response = await http.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var name = TryGetString(root, "name") ?? ticketId;
            var status = TryGetString(root, "status", "status") ?? string.Empty;
            var taskUrl = TryGetString(root, "url");
            var description = TryGetString(root, "description");

            var ac = new List<string>();
            if (root.TryGetProperty("custom_fields", out var fields))
                foreach (var f in fields.EnumerateArray())
                    if (TryGetString(f, "name")?.Contains("acceptance", StringComparison.OrdinalIgnoreCase) == true &&
                        f.TryGetProperty("value", out var val) && val.ValueKind == JsonValueKind.String)
                        ac.AddRange(val.GetString()?.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? []);

            return new TicketSummary
            {
                TicketId = ticketId,
                Title = name,
                Description = description,
                Status = status,
                Url = taskUrl,
                Provider = "ClickUp",
                AcceptanceCriteria = ac
            };
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "ClickUp lookup failed for {TicketId}", ticketId);
            return null;
        }
    }

    private async Task<TicketSummary?> TryAdoWorkItemAsync(string workItemId)
    {
        try
        {
            var http = _factory.CreateClient("azuredevops");
            var encoded = Convert.ToBase64String(
                Encoding.ASCII.GetBytes($":{_settings.Git.AzureDevOpsToken}"));
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", encoded);
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var org = _settings.Git.AzureDevOpsOrg;
            var project = _settings.Git.AzureDevOpsProject;
            var url = $"https://dev.azure.com/{org}/{project}/_apis/wit/workitems/{workItemId}" +
                      "?$expand=all&api-version=7.1";

            var response = await http.GetAsync(url);
            if (!response.IsSuccessStatusCode) return null;

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("fields", out var fields)) return null;

            var title = TryGetString(fields, "System.Title") ?? workItemId;
            var state = TryGetString(fields, "System.State") ?? string.Empty;
            var description = TryGetString(fields, "System.Description")
                ?? TryGetString(fields, "Microsoft.VSTS.Common.AcceptanceCriteria");

            // Strip HTML from description
            description = description is not null ? StripHtml(description) : null;

            var ac = new List<string>();
            var acRaw = TryGetString(fields, "Microsoft.VSTS.Common.AcceptanceCriteria");
            if (!string.IsNullOrWhiteSpace(acRaw))
                ac.AddRange(StripHtml(acRaw)
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(l => l.Length > 2));

            var wiUrl = $"https://dev.azure.com/{org}/{project}/_workitems/edit/{workItemId}";

            return new TicketSummary
            {
                TicketId = workItemId,
                Title = title,
                Description = description,
                Status = state,
                Url = wiUrl,
                Provider = "AzureDevOps",
                AcceptanceCriteria = ac
            };
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "ADO work item lookup failed for {WorkItemId}", workItemId);
            return null;
        }
    }

    private static string? ExtractNumericId(string ticketId)
    {
        var m = Regex.Match(ticketId, @"\d+$");
        return m.Success ? m.Value : null;
    }

    private static string StripHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return html;
        var result = Regex.Replace(html, @"<br\s*/?>", "\n", RegexOptions.IgnoreCase);
        result = Regex.Replace(result, @"</p>", "\n", RegexOptions.IgnoreCase);
        result = Regex.Replace(result, @"<[^>]+>", string.Empty);
        result = System.Net.WebUtility.HtmlDecode(result);
        return result.Trim();
    }

    private static string? TryGetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static string? TryGetString(JsonElement el, string p1, string p2)
    {
        if (!el.TryGetProperty(p1, out var a)) return null;
        return a.TryGetProperty(p2, out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() : null;
    }
}

internal static class ClickUpSettingsExtensions
{
    public static bool IsConfigured(this ClickUpSettings s) =>
        !string.IsNullOrWhiteSpace(s.PersonalApiToken) && !string.IsNullOrWhiteSpace(s.TeamId);
}
