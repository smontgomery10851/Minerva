using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface IRepositoryStore
{
    Task<IReadOnlyList<Repository>> GetAllAsync();
    Task<Repository?> GetByPathAsync(string localPath);
    Task<int> AddAsync(Repository repo);
    Task UpdateAsync(Repository repo);
    Task DeleteAsync(int id);
}
