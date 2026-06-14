using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface IClickUpService
{
    bool IsConfigured { get; }
    Task<OperationResult<IReadOnlyList<ClickUpTask>>> GetAssignedTasksAsync();
    Task<OperationResult<ClickUpTask>> GetTaskAsync(string taskId);
    Task<OperationResult<IReadOnlyList<ClickUpComment>>> GetCommentsAsync(string taskId);
    Task<OperationResult<IReadOnlyList<ClickUpActivity>>> GetActivityAsync(string taskId);
    Task<OperationResult> PostCommentAsync(string taskId, string text);
    Task<OperationResult> UpdateStatusAsync(string taskId, string status);
}
