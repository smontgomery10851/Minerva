using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.Services;

public sealed class AzurePipelinesService : IDeploymentService, IDisposable
{
    private readonly AppSettings _settings;
    private readonly HttpClient _http;

    public string Provider => "AzureDevOps";
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsToken) &&
        !string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsOrg) &&
        !string.IsNullOrWhiteSpace(_settings.Git.AzureDevOpsProject);

    public AzurePipelinesService(AppSettings settings)
    {
        _settings = settings;
        _http = new HttpClient();

        if (!string.IsNullOrWhiteSpace(settings.Git.AzureDevOpsToken))
        {
            var encoded = Convert.ToBase64String(
                Encoding.ASCII.GetBytes($":{settings.Git.AzureDevOpsToken}"));
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Basic", encoded);
        }
    }

    public async Task<OperationResult<IReadOnlyList<DeploymentRun>>> GetRecentRunsAsync(int count = 30)
    {
        if (!IsConfigured)
            return OperationResult<IReadOnlyList<DeploymentRun>>.Ok([]);

        var org     = _settings.Git.AzureDevOpsOrg!;
        var project = Uri.EscapeDataString(_settings.Git.AzureDevOpsProject!);
        var url     = $"https://dev.azure.com/{org}/{project}/_apis/build/builds?$top={count}&api-version=7.0";

        try
        {
            using var response = await _http.GetAsync(url);
            if (!response.IsSuccessStatusCode)
                return OperationResult<IReadOnlyList<DeploymentRun>>.Fail(
                    $"ADO API returned {(int)response.StatusCode}");

            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("value", out var buildsEl))
                return OperationResult<IReadOnlyList<DeploymentRun>>.Ok([]);

            var runs = buildsEl.EnumerateArray()
                .Select(MapBuild)
                .OrderByDescending(r => r.StartedUtc)
                .ToList();

            return OperationResult<IReadOnlyList<DeploymentRun>>.Ok(runs);
        }
        catch (Exception ex)
        {
            return OperationResult<IReadOnlyList<DeploymentRun>>.Fail(ex.Message);
        }
    }

    private static DeploymentRun MapBuild(JsonElement build)
    {
        var status = build.GetStringOrDefault("status") ?? "";
        var result = build.GetStringOrDefault("result");

        DateTime.TryParse(build.GetStringOrDefault("startTime"), out var startedUtc);
        DateTime.TryParse(build.GetStringOrDefault("finishTime"), out var finishedUtc);

        var branch = (build.GetStringOrDefault("sourceBranch") ?? "")
            .Replace("refs/heads/", "");

        var pipelineName = build.TryGetProperty("definition", out var def)
            ? def.GetStringOrDefault("name") ?? "Pipeline"
            : "Pipeline";

        var repoName = build.TryGetProperty("repository", out var repo)
            ? repo.GetStringOrDefault("name") ?? ""
            : "";

        var triggeredBy = build.TryGetProperty("requestedBy", out var req)
            ? req.GetStringOrDefault("displayName")
            : null;

        string? commitMsg = null;
        if (build.TryGetProperty("triggerInfo", out var trigger))
            commitMsg = trigger.GetStringOrDefault("ci.message");

        string? webUrl = null;
        if (build.TryGetProperty("_links", out var links) &&
            links.TryGetProperty("web", out var web))
            webUrl = web.GetStringOrDefault("href");

        return new DeploymentRun
        {
            Id           = build.TryGetProperty("id", out var idEl) ? idEl.GetInt32().ToString() : "",
            PipelineName = pipelineName,
            Provider     = "AzureDevOps",
            RepoName     = repoName,
            Status       = MapStatus(status, result),
            Branch       = branch,
            TriggeredBy  = triggeredBy,
            CommitMessage = commitMsg,
            StartedUtc   = startedUtc,
            FinishedUtc  = status == "completed" ? finishedUtc : null,
            Url          = webUrl,
        };
    }

    private static DeploymentStatus MapStatus(string status, string? result) => status switch
    {
        "notStarted" => DeploymentStatus.Queued,
        "inProgress" => DeploymentStatus.InProgress,
        "cancelling" => DeploymentStatus.InProgress,
        "completed"  => result switch
        {
            "succeeded"          => DeploymentStatus.Success,
            "partiallySucceeded" => DeploymentStatus.Success,
            "failed"             => DeploymentStatus.Failed,
            "canceled"           => DeploymentStatus.Cancelled,
            _                    => DeploymentStatus.Unknown,
        },
        _ => DeploymentStatus.Unknown,
    };

    public void Dispose() => _http.Dispose();
}

file static class AzureJsonElementExtensions
{
    public static string? GetStringOrDefault(this System.Text.Json.JsonElement el, string property)
    {
        if (el.ValueKind != System.Text.Json.JsonValueKind.Object) return null;
        return el.TryGetProperty(property, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.String
            ? v.GetString() : null;
    }
}
