using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.Services;

public sealed class GitHubActionsService : IDeploymentService, IDisposable
{
    private readonly AppSettings _settings;
    private readonly HttpClient _http;

    public string Provider => "GitHub";
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.Git.GitHubToken) &&
        _settings.Git.WatchedRepoPaths.Count > 0;

    public GitHubActionsService(AppSettings settings)
    {
        _settings = settings;
        _http = new HttpClient();
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Minerva", "1.0"));
    }

    public async Task<OperationResult<IReadOnlyList<DeploymentRun>>> GetRecentRunsAsync(int count = 30)
    {
        if (!IsConfigured)
            return OperationResult<IReadOnlyList<DeploymentRun>>.Ok([]);

        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", _settings.Git.GitHubToken);

        var allRuns = new List<DeploymentRun>();

        foreach (var repoPath in _settings.Git.WatchedRepoPaths)
        {
            var ownerRepo = await GetOwnerRepoAsync(repoPath);
            if (ownerRepo is null) continue;

            try
            {
                var url = $"https://api.github.com/repos/{ownerRepo}/actions/runs?per_page={count}";
                using var response = await _http.GetAsync(url);
                if (!response.IsSuccessStatusCode) continue;

                var json = await response.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;

                if (!root.TryGetProperty("workflow_runs", out var runsEl)) continue;

                var repoName = ownerRepo.Split('/').Last();

                foreach (var run in runsEl.EnumerateArray())
                {
                    allRuns.Add(MapRun(run, repoName));
                }
            }
            catch { /* non-fatal per repo */ }
        }

        var sorted = allRuns
            .OrderByDescending(r => r.StartedUtc)
            .Take(count)
            .ToList();

        return OperationResult<IReadOnlyList<DeploymentRun>>.Ok(sorted);
    }

    private static DeploymentRun MapRun(JsonElement run, string repoName)
    {
        var status     = run.GetStringOrDefault("status") ?? "";
        var conclusion = run.GetStringOrDefault("conclusion");

        var startedStr = run.GetStringOrDefault("run_started_at")
                      ?? run.GetStringOrDefault("created_at")
                      ?? run.GetStringOrDefault("updated_at");

        DateTime.TryParse(run.GetStringOrDefault("updated_at"), out var finishedUtc);
        DateTime.TryParse(startedStr, out var startedUtc);

        return new DeploymentRun
        {
            Id           = run.TryGetProperty("id", out var idEl) ? idEl.GetInt64().ToString() : "",
            PipelineName = run.GetStringOrDefault("name") ?? "Workflow",
            Provider     = "GitHub",
            RepoName     = repoName,
            Status       = MapStatus(status, conclusion),
            Branch       = run.GetStringOrDefault("head_branch") ?? "",
            TriggeredBy  = run.TryGetProperty("actor", out var actor)
                               ? actor.GetStringOrDefault("login") : null,
            CommitMessage = run.TryGetProperty("head_commit", out var hc)
                               ? hc.GetStringOrDefault("message")?.Split('\n')[0] : null,
            StartedUtc   = startedUtc,
            FinishedUtc  = status == "completed" ? finishedUtc : null,
            Url          = run.GetStringOrDefault("html_url"),
        };
    }

    private static DeploymentStatus MapStatus(string status, string? conclusion) => status switch
    {
        "queued"      => DeploymentStatus.Queued,
        "in_progress" => DeploymentStatus.InProgress,
        "completed"   => conclusion switch
        {
            "success"            => DeploymentStatus.Success,
            "failure"            => DeploymentStatus.Failed,
            "timed_out"          => DeploymentStatus.Failed,
            "action_required"    => DeploymentStatus.Failed,
            "cancelled"          => DeploymentStatus.Cancelled,
            "skipped"            => DeploymentStatus.Cancelled,
            _                    => DeploymentStatus.Unknown,
        },
        _ => DeploymentStatus.Unknown,
    };

    private static async Task<string?> GetOwnerRepoAsync(string repoPath)
    {
        try
        {
            var psi = new ProcessStartInfo("git",
                $"-C \"{repoPath}\" remote get-url origin")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi)!;
            var output = await proc.StandardOutput.ReadToEndAsync();
            await proc.WaitForExitAsync();
            return ParseOwnerRepo(output.Trim());
        }
        catch { return null; }
    }

    private static string? ParseOwnerRepo(string remoteUrl)
    {
        if (!remoteUrl.Contains("github.com")) return null;
        var m = Regex.Match(remoteUrl, @"github\.com[:/]([^/]+)/([^\s/\.]+)");
        return m.Success ? $"{m.Groups[1].Value}/{m.Groups[2].Value}" : null;
    }

    public void Dispose() => _http.Dispose();
}

file static class JsonElementExtensions
{
    public static string? GetStringOrDefault(this JsonElement el, string property)
    {
        if (el.ValueKind != JsonValueKind.Object) return null;
        return el.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() : null;
    }
}
