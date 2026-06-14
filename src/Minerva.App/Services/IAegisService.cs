namespace Minerva.App.Services;

public record AegisRequest(string Title, IReadOnlyList<string> Steps, string? Warning);

public interface IAegisService
{
    event EventHandler<AegisRequest>? ApprovalRequested;
    Task<bool> RequestApprovalAsync(string title, IReadOnlyList<string> steps, string? warning = null);
    void Respond(bool approved);
}
