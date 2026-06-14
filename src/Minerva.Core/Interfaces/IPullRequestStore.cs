using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface IPullRequestStore
{
    Task<IReadOnlyList<PullRequest>> GetOpenAsync();
    Task<PullRequest?> GetByExternalIdAsync(string externalId, string provider);
    Task<int> UpsertAsync(PullRequest pr);
    Task UpdateStatusAsync(int id, PullRequestStatus status);
    Task<IReadOnlyList<PullRequest>> GetByTicketIdAsync(string ticketId);
}
