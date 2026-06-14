using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.ClickUp;

public class ClickUpService : IClickUpService
{
    private readonly HttpClient _http;
    private readonly AppSettings _settings;
    private readonly ILogger<ClickUpService> _logger;

    private static readonly JsonSerializerOptions _json = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_settings.ClickUp.PersonalApiToken) &&
        !string.IsNullOrWhiteSpace(_settings.ClickUp.TeamId);

    public ClickUpService(IHttpClientFactory factory, AppSettings settings, ILogger<ClickUpService> logger)
    {
        _http = factory.CreateClient("clickup");
        _http.BaseAddress = new Uri("https://api.clickup.com/api/v2/");
        _settings = settings;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(settings.ClickUp.PersonalApiToken))
        {
            _http.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", settings.ClickUp.PersonalApiToken);
            _http.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }
    }

    public async Task<OperationResult<IReadOnlyList<ClickUpTask>>> GetAssignedTasksAsync()
    {
        if (!IsConfigured)
            return OperationResult<IReadOnlyList<ClickUpTask>>.Fail("ClickUp not configured.");

        try
        {
            // GET /team/{team_id}/task — all tasks assigned to the configured user
            var assignee = _settings.ClickUp.AssigneeId;
            var url = $"team/{_settings.ClickUp.TeamId}/task" +
                      $"?assignees[]={assignee}&include_closed=false&subtasks=false";

            var json = await GetJsonAsync(url);
            if (json is null) return OperationResult<IReadOnlyList<ClickUpTask>>.Fail("Empty response from ClickUp.");

            using var doc = JsonDocument.Parse(json);
            var tasks = new List<ClickUpTask>();

            if (!doc.RootElement.TryGetProperty("tasks", out var tasksEl))
                return OperationResult<IReadOnlyList<ClickUpTask>>.Ok(tasks);

            foreach (var t in tasksEl.EnumerateArray())
                tasks.Add(MapTask(t));

            return OperationResult<IReadOnlyList<ClickUpTask>>.Ok(tasks);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClickUp GetAssignedTasks failed");
            return OperationResult<IReadOnlyList<ClickUpTask>>.Fail(ex.Message);
        }
    }

    public async Task<OperationResult<ClickUpTask>> GetTaskAsync(string taskId)
    {
        if (!IsConfigured)
            return OperationResult<ClickUpTask>.Fail("ClickUp not configured.");

        try
        {
            var json = await GetJsonAsync($"task/{taskId}");
            if (json is null) return OperationResult<ClickUpTask>.Fail("Task not found.");

            using var doc = JsonDocument.Parse(json);
            return OperationResult<ClickUpTask>.Ok(MapTask(doc.RootElement));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClickUp GetTask failed for {TaskId}", taskId);
            return OperationResult<ClickUpTask>.Fail(ex.Message);
        }
    }

    public async Task<OperationResult<IReadOnlyList<ClickUpComment>>> GetCommentsAsync(string taskId)
    {
        if (!IsConfigured)
            return OperationResult<IReadOnlyList<ClickUpComment>>.Fail("ClickUp not configured.");

        try
        {
            var json = await GetJsonAsync($"task/{taskId}/comment");
            if (json is null) return OperationResult<IReadOnlyList<ClickUpComment>>.Ok([]);

            using var doc = JsonDocument.Parse(json);
            var comments = new List<ClickUpComment>();

            if (!doc.RootElement.TryGetProperty("comments", out var commentsEl))
                return OperationResult<IReadOnlyList<ClickUpComment>>.Ok(comments);

            foreach (var c in commentsEl.EnumerateArray())
            {
                var commentText = GetCommentText(c);
                comments.Add(new ClickUpComment
                {
                    ClickUpTaskId = taskId,
                    ExternalId = TryGetString(c, "id") ?? string.Empty,
                    AuthorName = TryGetString(c, "user", "username") ?? TryGetString(c, "user", "email") ?? "Unknown",
                    Text = commentText,
                    PostedUtc = TryGetUnixMs(c, "date"),
                    IsUnread = false,
                    CreatedUtc = DateTime.UtcNow,
                    UpdatedUtc = DateTime.UtcNow
                });
            }

            return OperationResult<IReadOnlyList<ClickUpComment>>.Ok(comments);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClickUp GetComments failed for {TaskId}", taskId);
            return OperationResult<IReadOnlyList<ClickUpComment>>.Fail(ex.Message);
        }
    }

    public async Task<OperationResult<IReadOnlyList<ClickUpActivity>>> GetActivityAsync(string taskId)
    {
        if (!IsConfigured)
            return OperationResult<IReadOnlyList<ClickUpActivity>>.Fail("ClickUp not configured.");

        try
        {
            var json = await GetJsonAsync($"task/{taskId}/activity");
            if (json is null) return OperationResult<IReadOnlyList<ClickUpActivity>>.Ok([]);

            using var doc = JsonDocument.Parse(json);
            var activities = new List<ClickUpActivity>();

            if (!doc.RootElement.TryGetProperty("events", out var eventsEl))
                return OperationResult<IReadOnlyList<ClickUpActivity>>.Ok(activities);

            foreach (var ev in eventsEl.EnumerateArray())
            {
                activities.Add(new ClickUpActivity
                {
                    ClickUpTaskId = taskId,
                    FieldChanged = TryGetString(ev, "field") ?? string.Empty,
                    OldValue = TryGetString(ev, "before") ?? TryGetString(ev, "before", "status"),
                    NewValue = TryGetString(ev, "after") ?? TryGetString(ev, "after", "status"),
                    ChangedByName = TryGetString(ev, "user", "username") ?? "Unknown",
                    ChangedUtc = TryGetUnixMs(ev, "date"),
                    IsUnread = true,
                    CreatedUtc = DateTime.UtcNow,
                    UpdatedUtc = DateTime.UtcNow
                });
            }

            return OperationResult<IReadOnlyList<ClickUpActivity>>.Ok(activities);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClickUp GetActivity failed for {TaskId}", taskId);
            return OperationResult<IReadOnlyList<ClickUpActivity>>.Fail(ex.Message);
        }
    }

    public async Task<OperationResult> PostCommentAsync(string taskId, string text)
    {
        if (!IsConfigured) return OperationResult.Fail("ClickUp not configured.");

        try
        {
            var body = JsonSerializer.Serialize(new { comment_text = text, notify_all = false });
            var content = new StringContent(body, Encoding.UTF8, "application/json");
            var resp = await _http.PostAsync($"task/{taskId}/comment", content);
            resp.EnsureSuccessStatusCode();
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClickUp PostComment failed for {TaskId}", taskId);
            return OperationResult.Fail(ex.Message);
        }
    }

    public async Task<OperationResult> UpdateStatusAsync(string taskId, string status)
    {
        if (!IsConfigured) return OperationResult.Fail("ClickUp not configured.");

        try
        {
            var body = JsonSerializer.Serialize(new { status });
            var content = new StringContent(body, Encoding.UTF8, "application/json");
            var resp = await _http.PutAsync($"task/{taskId}", content);
            resp.EnsureSuccessStatusCode();
            return OperationResult.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ClickUp UpdateStatus failed for {TaskId}", taskId);
            return OperationResult.Fail(ex.Message);
        }
    }

    private async Task<string?> GetJsonAsync(string relativeUrl)
    {
        var resp = await _http.GetAsync(relativeUrl);
        if (!resp.IsSuccessStatusCode)
        {
            _logger.LogWarning("ClickUp {Url} → {Status}", relativeUrl, resp.StatusCode);
            return null;
        }
        return await resp.Content.ReadAsStringAsync();
    }

    private static ClickUpTask MapTask(JsonElement t)
    {
        var taskId = TryGetString(t, "id") ?? string.Empty;
        var statusName = TryGetString(t, "status", "status") ?? string.Empty;
        var priority = TryGetString(t, "priority", "priority");

        var ac = new List<AcceptanceCriteria>();
        if (t.TryGetProperty("custom_fields", out var fields))
        {
            foreach (var f in fields.EnumerateArray())
            {
                var fieldName = TryGetString(f, "name") ?? string.Empty;
                if (!fieldName.Contains("acceptance", StringComparison.OrdinalIgnoreCase)) continue;

                if (f.TryGetProperty("value", out var val) && val.ValueKind == JsonValueKind.String)
                {
                    var lines = val.GetString()?.Split('\n',
                        StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
                    for (var i = 0; i < lines.Length; i++)
                        ac.Add(new AcceptanceCriteria
                        {
                            ClickUpTaskId = taskId,
                            Text = lines[i],
                            Status = AcStatus.NotStarted,
                            SortOrder = i,
                            CreatedUtc = DateTime.UtcNow,
                            UpdatedUtc = DateTime.UtcNow
                        });
                }
            }
        }

        return new ClickUpTask
        {
            ExternalId = taskId,
            Name = TryGetString(t, "name") ?? string.Empty,
            Description = TryGetString(t, "description"),
            Status = statusName,
            Priority = priority,
            AssigneeId = t.TryGetProperty("assignees", out var assignees) && assignees.GetArrayLength() > 0
                ? TryGetString(assignees[0], "id") : null,
            ListId = TryGetString(t, "list", "id"),
            ListName = TryGetString(t, "list", "name"),
            SpaceId = TryGetString(t, "space", "id"),
            DueDate = TryGetUnixMsNullable(t, "due_date"),
            Url = TryGetString(t, "url"),
            AcceptanceCriteria = ac,
            CreatedUtc = TryGetUnixMs(t, "date_created"),
            UpdatedUtc = TryGetUnixMs(t, "date_updated")
        };
    }

    private static string? GetCommentText(JsonElement comment)
    {
        if (comment.TryGetProperty("comment_text", out var ct) && ct.ValueKind == JsonValueKind.String)
            return ct.GetString();
        if (comment.TryGetProperty("comment", out var c) && c.ValueKind == JsonValueKind.Array)
        {
            var sb = new StringBuilder();
            foreach (var part in c.EnumerateArray())
                if (part.TryGetProperty("text", out var txt))
                    sb.Append(txt.GetString());
            return sb.ToString();
        }
        return string.Empty;
    }

    private static DateTime TryGetUnixMs(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var p)) return DateTime.UtcNow;
        if (p.ValueKind == JsonValueKind.String && long.TryParse(p.GetString(), out var ms))
            return DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
        if (p.ValueKind == JsonValueKind.Number)
            return DateTimeOffset.FromUnixTimeMilliseconds(p.GetInt64()).UtcDateTime;
        return DateTime.UtcNow;
    }

    private static DateTime? TryGetUnixMsNullable(JsonElement el, string prop)
    {
        if (!el.TryGetProperty(prop, out var p) || p.ValueKind == JsonValueKind.Null) return null;
        if (p.ValueKind == JsonValueKind.String && long.TryParse(p.GetString(), out var ms))
            return DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime;
        return null;
    }

    private static string? TryGetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static string? TryGetString(JsonElement el, string p1, string p2)
    {
        if (!el.TryGetProperty(p1, out var a)) return null;
        return a.TryGetProperty(p2, out var b) && b.ValueKind == JsonValueKind.String ? b.GetString() : null;
    }
}
