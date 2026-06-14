using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface IPullRequestService
{
    string Provider { get; }
    bool IsConfigured { get; }
    Task<OperationResult<IReadOnlyList<PullRequest>>> GetOpenPrsForAuthorAsync(string author);
    Task<OperationResult<PullRequest>> GetPrDetailAsync(string repoId, string prId);
}
