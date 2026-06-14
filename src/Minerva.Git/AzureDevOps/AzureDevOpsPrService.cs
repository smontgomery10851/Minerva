using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Git.AzureDevOps;

public class AzureDevOpsPrService : IPullRequestService
{
    private readonly HttpClient _http;
    private readonly AppSettings _settings;
    private readonly ILogger<AzureDevOpsPrService> _logger;

    public string Provider => "AzureDevOps";
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsToken) &&
        !string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsOrg);

    public AzureDevOpsPrService(IHttpClientFactory factory, AppSettings settings, ILogger<AzureDevOpsPrService> logger)
    {
        _http = factory.CreateClient("azuredevops");
        _settings = settings;
        _logger = logger;

        if (IsConfigured)
        {
            var encoded = Convert.ToBase64String(
                Encoding.ASCII.GetBytes($":{settings.Git.AzureDevOpsToken}"));
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Basic", encoded);
            _http.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }
    }

    public async Task<OperationResult<IReadOnlyList<PullRequest>>> GetOpenPrsForAuthorAsync(string author)
    {
        if (!IsConfigured)
            return OperationResult<IReadOnlyList<PullRequest>>.Fail("Azure DevOps PAT not configured.");

        var org = _settings.Git.AzureDevOpsOrg;
        var project = _settings.Git.AzureDevOpsProject;

        try
        {
            var url = $"https://dev.azure.com/{org}/{project}/_apis/git/pullrequests" +
                      $"?searchCriteria.creatorId={Uri.EscapeDataString(author)}" +
                      $"&searchCriteria.status=active&api-version=7.1";

            var response = await _http.GetAsync(url);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);

            var prs = new List<PullRequest>();
            if (doc.RootElement.TryGetProperty("value", out var value))
                foreach (var item in value.EnumerateArray())
                {
                    var pr = MapAdoPr(item, org!, project);
                    if (pr is not null) prs.Add(pr);
                }

            return OperationResult<IReadOnlyList<PullRequest>>.Ok(prs);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Azure DevOps PR fetch failed");
            return OperationResult<IReadOnlyList<PullRequest>>.Fail(ex.Message);
        }
    }

    public async Task<OperationResult<PullRequest>> GetPrDetailAsync(string repoId, string prId)
    {
        if (!IsConfigured)
            return OperationResult<PullRequest>.Fail("Azure DevOps PAT not configured.");

        var org = _settings.Git.AzureDevOpsOrg;
        var project = _settings.Git.AzureDevOpsProject;

        try
        {
            var url = $"https://dev.azure.com/{org}/{project}/_apis/git/repositories/{repoId}/pullrequests/{prId}?api-version=7.1";
            var response = await _http.GetAsync(url);
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var pr = MapAdoPr(doc.RootElement, org!, project);
            return pr is null
                ? OperationResult<PullRequest>.Fail("PR not found")
                : OperationResult<PullRequest>.Ok(pr);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Azure DevOps PR detail fetch failed");
            return OperationResult<PullRequest>.Fail(ex.Message);
        }
    }

    private static PullRequest? MapAdoPr(JsonElement item, string org, string? project)
    {
        var sourceBranch = NormalizeBranch(TryGetString(item, "sourceRefName"));
        var targetBranch = NormalizeBranch(TryGetString(item, "targetRefName"));
        var prId = item.GetProperty("pullRequestId").GetInt32().ToString();
        var repoName = TryGetString(item, "repository", "name") ?? string.Empty;
        var ticketId = ExtractTicketId(sourceBranch);

        var status = TryGetString(item, "status") switch
        {
            "active" => PullRequestStatus.Open,
            "completed" => PullRequestStatus.Merged,
            "abandoned" => PullRequestStatus.Closed,
            _ => PullRequestStatus.Open
        };

        var isDraft = item.TryGetProperty("isDraft", out var d) && d.GetBoolean();
        if (isDraft) status = PullRequestStatus.Draft;

        return new PullRequest
        {
            ExternalId = prId,
            Title = TryGetString(item, "title") ?? string.Empty,
            Body = TryGetString(item, "description"),
            SourceBranch = sourceBranch,
            TargetBranch = targetBranch,
            Author = TryGetString(item, "createdBy", "uniqueName") ?? string.Empty,
            Status = status,
            Url = $"https://dev.azure.com/{org}/{project}/_git/{repoName}/pullrequest/{prId}",
            Provider = "AzureDevOps",
            LinkedTicketId = ticketId,
            Reviewers = MapAdoReviewers(item),
            ReviewRequestedUtc = item.TryGetProperty("creationDate", out var cd) ? cd.GetDateTime().ToUniversalTime() : null,
            CreatedUtc = item.TryGetProperty("creationDate", out var crd) ? crd.GetDateTime().ToUniversalTime() : DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow
        };
    }

    private static List<string> MapAdoReviewers(JsonElement item)
    {
        var list = new List<string>();
        if (!item.TryGetProperty("reviewers", out var reviewers)) return list;
        foreach (var r in reviewers.EnumerateArray())
            if (r.TryGetProperty("uniqueName", out var name))
                list.Add(name.GetString() ?? string.Empty);
        return list;
    }

    private static string NormalizeBranch(string? refName) =>
        refName?.Replace("refs/heads/", string.Empty) ?? string.Empty;

    private static string? ExtractTicketId(string branchName)
    {
        var match = System.Text.RegularExpressions.Regex.Match(
            branchName, @"([A-Z]+-\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success ? match.Groups[1].Value.ToUpperInvariant() : null;
    }

    private static string? TryGetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var p) && p.ValueKind != JsonValueKind.Null
            ? p.GetString() : null;

    private static string? TryGetString(JsonElement el, string p1, string p2)
    {
        if (!el.TryGetProperty(p1, out var a)) return null;
        if (!a.TryGetProperty(p2, out var b)) return null;
        return b.ValueKind == JsonValueKind.Null ? null : b.GetString();
    }
}
