using Minerva.Core.DTOs;
using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface IDeploymentService
{
    string Provider { get; }
    bool IsConfigured { get; }
    Task<OperationResult<IReadOnlyList<DeploymentRun>>> GetRecentRunsAsync(int count = 30);
}
