using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Minerva.Core.DTOs;

namespace Minerva.App.Services;

/// <summary>
/// Fetches a PR's diff text from GitHub (unified diff via API media type)
/// or Azure DevOps (iterations/changes API, reconstructed as a summary).
/// </summary>
public sealed class PrDiffService : IDisposable
{
    private readonly AppSettings _settings;
    private readonly HttpClient _http;

    public PrDiffService(AppSettings settings)
    {
        _settings = settings;
        _http = new HttpClient();
        _http.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue("Minerva", "1.0"));
    }

    /// <returns>Diff text, or null if unavailable.</returns>
    public Task<string?> GetDiffAsync(string provider, string? url, string? externalId) =>
        provider == "GitHub"
            ? GetGitHubDiffAsync(url)
            : GetAdoDiffAsync(url, externalId);

    // ── GitHub ────────────────────────────────────────────────────────

    private async Task<string?> GetGitHubDiffAsync(string? url)
    {
        var token = _settings.Git.GitHubToken;
        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(url))
            return null;

        // Parse: https://github.com/{owner}/{repo}/pull/{number}
        var m = Regex.Match(url, @"github\.com/([^/]+)/([^/]+)/pull/(\d+)");
        if (!m.Success) return null;

        var owner  = m.Groups[1].Value;
        var repo   = m.Groups[2].Value;
        var number = m.Groups[3].Value;

        var apiUrl = $"https://api.github.com/repos/{owner}/{repo}/pulls/{number}";

        using var req = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.Accept.Clear();
        // Request unified diff format directly
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github.v3.diff"));

        try
        {
            using var resp = await _http.SendAsync(req);
            if (!resp.IsSuccessStatusCode) return null;
            var diff = await resp.Content.ReadAsStringAsync();
            // Truncate to ~6000 chars so Mens doesn't overflow
            return diff.Length > 6000 ? diff[..6000] + "\n[diff truncated]" : diff;
        }
        catch { return null; }
    }

    // ── Azure DevOps ──────────────────────────────────────────────────

    private async Task<string?> GetAdoDiffAsync(string? url, string? externalId)
    {
        var token = _settings.Git.AzureDevOpsToken;
        if (string.IsNullOrWhiteSpace(token)) return null;

        // Parse: https://dev.azure.com/{org}/{project}/_git/{repo}/pullrequest/{id}
        var m = url is not null
            ? Regex.Match(url,
                @"dev\.azure\.com/([^/]+)/([^/]+)/_git/([^/]+)/pullrequest/(\d+)",
                RegexOptions.IgnoreCase)
            : Match.Empty;

        string org, project, repo, prId;
        if (m.Success)
        {
            org     = m.Groups[1].Value;
            project = Uri.EscapeDataString(m.Groups[2].Value);
            repo    = m.Groups[3].Value;
            prId    = m.Groups[4].Value;
        }
        else
        {
            // Fall back: use settings org/project, external ID as PR id, no repo name
            if (string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsOrg) ||
                string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsProject) ||
                string.IsNullOrWhiteSpace(externalId))
                return null;
            org     = _settings.Git.AzureDevOpsOrg!;
            project = Uri.EscapeDataString(_settings.Git.AzureDevOpsProject!);
            repo    = _settings.Git.AzureDevOpsProject!; // best guess
            prId    = externalId!;
        }

        var encoded = Convert.ToBase64String(Encoding.ASCII.GetBytes($":{token}"));
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Basic", encoded);

        try
        {
            // Step 1: get latest iteration id
            var iterUrl = $"https://dev.azure.com/{org}/{project}/_apis/git/repositories/{repo}" +
                          $"/pullRequests/{prId}/iterations?api-version=7.0";
            using var iterResp = await _http.GetAsync(iterUrl);
            if (!iterResp.IsSuccessStatusCode) return null;

            var iterJson = await iterResp.Content.ReadAsStringAsync();
            using var iterDoc = JsonDocument.Parse(iterJson);
            var iterations = iterDoc.RootElement.GetProperty("value").EnumerateArray().ToList();
            if (iterations.Count == 0) return null;

            var latestIterId = iterations[^1].GetProperty("id").GetInt32();

            // Step 2: get changed files for that iteration
            var changesUrl = $"https://dev.azure.com/{org}/{project}/_apis/git/repositories/{repo}" +
                             $"/pullRequests/{prId}/iterations/{latestIterId}/changes?api-version=7.0";
            using var changesResp = await _http.GetAsync(changesUrl);
            if (!changesResp.IsSuccessStatusCode) return null;

            var changesJson = await changesResp.Content.ReadAsStringAsync();
            using var changesDoc = JsonDocument.Parse(changesJson);

            var sb = new StringBuilder();
            sb.AppendLine($"PR #{prId} — changed files:");
            foreach (var change in changesDoc.RootElement.GetProperty("changeEntries").EnumerateArray())
            {
                var changeType = change.TryGetProperty("changeType", out var ct) ? ct.GetString() : "edit";
                var path = change.TryGetProperty("item", out var item) &&
                           item.TryGetProperty("path", out var p) ? p.GetString() : "unknown";
                sb.AppendLine($"  [{changeType}] {path}");
            }

            var result = sb.ToString();
            return result.Length > 4000 ? result[..4000] + "\n[truncated]" : result;
        }
        catch { return null; }
    }

    public void Dispose() => _http.Dispose();
}
