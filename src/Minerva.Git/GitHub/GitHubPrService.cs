using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Git.GitHub;

public class GitHubPrService : IPullRequestService
{
    private readonly HttpClient _http;
    private readonly AppSettings _settings;
    private readonly ILogger<GitHubPrService> _logger;

    public string Provider => "GitHub";
    public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.Git.GitHubToken);

    public GitHubPrService(IHttpClientFactory factory, AppSettings settings, ILogger<GitHubPrService> logger)
    {
        _http = factory.CreateClient("github");
        _settings = settings;
        _logger = logger;

        if (IsConfigured)
        {
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", settings.Git.GitHubToken);
            _http.DefaultRequestHeaders.Add("User-Agent", "Minerva/1.0");
            _http.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }
    }

    public async Task<OperationResult<IReadOnlyList<PullRequest>>> GetOpenPrsForAuthorAsync(string author)
    {
        if (!IsConfigured)
            return OperationResult<IReadOnlyList<PullRequest>>.Fail("GitHub token not configured.");

        try
        {
            // Search all open PRs authored by user across all repos the token can see
            var query = Uri.EscapeDataString($"type:pr state:open author:{author}");
            var response = await _http.GetAsync(
                $"https://api.github.com/search/issues?q={query}&per_page=50");

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            var prs = new List<PullRequest>();
            foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
            {
                var pr = MapSearchItem(item);
                if (pr is not null) prs.Add(pr);
            }

            return OperationResult<IReadOnlyList<PullRequest>>.Ok(prs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GitHub PR fetch failed");
            return OperationResult<IReadOnlyList<PullRequest>>.Fail(ex.Message);
        }
    }

    public async Task<OperationResult<PullRequest>> GetPrDetailAsync(string repoId, string prId)
    {
        if (!IsConfigured)
            return OperationResult<PullRequest>.Fail("GitHub token not configured.");

        try
        {
            var response = await _http.GetAsync(
                $"https://api.github.com/repos/{repoId}/pulls/{prId}");

            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var pr = MapPrDetail(doc.RootElement);
            return pr is null
                ? OperationResult<PullRequest>.Fail("PR not found")
                : OperationResult<PullRequest>.Ok(pr);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "GitHub PR detail fetch failed");
            return OperationResult<PullRequest>.Fail(ex.Message);
        }
    }

    private static PullRequest? MapSearchItem(JsonElement item)
    {
        if (!item.TryGetProperty("pull_request", out _)) return null; // skip issues

        var htmlUrl = item.GetProperty("html_url").GetString() ?? string.Empty;
        // Extract owner/repo/number from URL: https://github.com/{owner}/{repo}/pull/{number}
        var parts = htmlUrl.Split('/');
        var ticketId = ExtractTicketId(item.GetProperty("head").ValueKind == JsonValueKind.Undefined
            ? string.Empty
            : TryGetString(item, "head", "ref") ?? string.Empty);

        return new PullRequest
        {
            ExternalId = item.GetProperty("number").GetInt32().ToString(),
            Title = item.GetProperty("title").GetString() ?? string.Empty,
            Body = TryGetString(item, "body"),
            Author = TryGetString(item, "user", "login") ?? string.Empty,
            Status = MapState(item.GetProperty("state").GetString()),
            Url = htmlUrl,
            Provider = "GitHub",
            LinkedTicketId = ticketId,
            ReviewRequestedUtc = null,
            SourceBranch = string.Empty,
            TargetBranch = string.Empty,
            CreatedUtc = item.TryGetProperty("created_at", out var ca) && ca.ValueKind != JsonValueKind.Null
                ? ca.GetDateTime().ToUniversalTime() : DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
    }

    private static PullRequest? MapPrDetail(JsonElement root)
    {
        var sourceBranch = TryGetString(root, "head", "ref") ?? string.Empty;
        var ticketId = ExtractTicketId(sourceBranch);

        return new PullRequest
        {
            ExternalId = root.GetProperty("number").GetInt32().ToString(),
            Title = root.GetProperty("title").GetString() ?? string.Empty,
            Body = TryGetString(root, "body"),
            SourceBranch = sourceBranch,
            TargetBranch = TryGetString(root, "base", "ref") ?? string.Empty,
            Author = TryGetString(root, "user", "login") ?? string.Empty,
            Status = MapState(root.GetProperty("state").GetString()),
            Url = root.GetProperty("html_url").GetString(),
            Provider = "GitHub",
            LinkedTicketId = ticketId,
            MergedUtc = root.TryGetProperty("merged_at", out var ma) && ma.ValueKind != JsonValueKind.Null
                ? ma.GetDateTime().ToUniversalTime() : null,
            ClosedUtc = root.TryGetProperty("closed_at", out var cla) && cla.ValueKind != JsonValueKind.Null
                ? cla.GetDateTime().ToUniversalTime() : null,
            Reviewers = MapReviewers(root),
            ReviewRequestedUtc = root.TryGetProperty("created_at", out var cra) ? cra.GetDateTime().ToUniversalTime() : null,
            CreatedUtc = root.TryGetProperty("created_at", out var cr) ? cr.GetDateTime().ToUniversalTime() : DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
    }

    private static List<string> MapReviewers(JsonElement root)
    {
        var list = new List<string>();
        if (root.TryGetProperty("requested_reviewers", out var rr))
            foreach (var r in rr.EnumerateArray())
                if (r.TryGetProperty("login", out var login))
                    list.Add(login.GetString() ?? string.Empty);
        return list;
    }

    private static PullRequestStatus MapState(string? state) => state switch
    {
        "open" => PullRequestStatus.Open,
        "closed" => PullRequestStatus.Closed,
        _ => PullRequestStatus.Open
    };

    private static string? ExtractTicketId(string branchName)
    {
        // Matches patterns like ENG-15318, PROJ-42, ABC-123
        var match = System.Text.RegularExpressions.Regex.Match(
            branchName, @"([A-Z]+-\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    private static string? TryGetString(JsonElement el, string prop1, string prop2)
    {
        if (!el.TryGetProperty(prop1, out var p1)) return null;
        if (!p1.TryGetProperty(prop2, out var p2)) return null;
        return p2.ValueKind == JsonValueKind.Null ? null : p2.GetString();
    }

    private static string? TryGetString(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var p)) return null;
        return p.ValueKind == JsonValueKind.Null ? null : p.GetString();
    }
}
