namespace Minerva.App.Services;

public class AegisService : IAegisService
{
    private TaskCompletionSource<bool>? _tcs;

    public event EventHandler<AegisRequest>? ApprovalRequested;

    public Task<bool> RequestApprovalAsync(string title, IReadOnlyList<string> steps, string? warning = null)
    {
        _tcs = new TaskCompletionSource<bool>();
        ApprovalRequested?.Invoke(this, new AegisRequest(title, steps, warning));
        return _tcs.Task;
    }

    public void Respond(bool approved) => _tcs?.TrySetResult(approved);
}
