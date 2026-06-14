using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

/// <summary>
/// Sulis — watches the development environment and surfaces what needs healing.
/// </summary>
public interface ISulisService
{
    IReadOnlyList<DevHealthCheck> CurrentChecks { get; }
    event EventHandler? HealthRefreshed;
    Task StartAsync(CancellationToken ct = default);
    Task<IReadOnlyList<DevHealthCheck>> RefreshAsync();
}
