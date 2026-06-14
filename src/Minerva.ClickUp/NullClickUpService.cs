using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.ClickUp;

/// <summary>
/// Used when no ClickUp API token is configured. Returns empty results silently.
/// </summary>
public class NullClickUpService : IClickUpService
{
    public bool IsConfigured => false;

    public Task<OperationResult<IReadOnlyList<ClickUpTask>>> GetAssignedTasksAsync() =>
        Task.FromResult(OperationResult<IReadOnlyList<ClickUpTask>>.Ok(Array.Empty<ClickUpTask>()));

    public Task<OperationResult<ClickUpTask>> GetTaskAsync(string taskId) =>
        Task.FromResult(OperationResult<ClickUpTask>.Fail("ClickUp not configured."));

    public Task<OperationResult<IReadOnlyList<ClickUpComment>>> GetCommentsAsync(string taskId) =>
        Task.FromResult(OperationResult<IReadOnlyList<ClickUpComment>>.Ok(Array.Empty<ClickUpComment>()));

    public Task<OperationResult<IReadOnlyList<ClickUpActivity>>> GetActivityAsync(string taskId) =>
        Task.FromResult(OperationResult<IReadOnlyList<ClickUpActivity>>.Ok(Array.Empty<ClickUpActivity>()));

    public Task<OperationResult> PostCommentAsync(string taskId, string text) =>
        Task.FromResult(OperationResult.Ok());

    public Task<OperationResult> UpdateStatusAsync(string taskId, string status) =>
        Task.FromResult(OperationResult.Ok());
}
