namespace Minerva.Core.Interfaces;

public interface IPrPollingService
{
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync();
    Task RefreshNowAsync();
    bool IsRunning { get; }
    event EventHandler? PrsRefreshed;
}
