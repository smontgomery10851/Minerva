using Minerva.Core.DTOs;

namespace Minerva.Core.Interfaces;

public interface IPrBodyGenerator
{
    /// <summary>Generates a PR title and body from branch name and optional repo path.</summary>
    Task<PrBodyDto> GenerateAsync(string branchName, string? repoPath = null);
}
