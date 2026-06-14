using Minerva.Core.DTOs;
using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface IGitService
{
    Task<OperationResult<ConflictDetail>> GetConflictDetailAsync(string repoPath, string filePath);
    Task<OperationResult> StageFileAsync(string repoPath, string filePath);
    Task<OperationResult> CheckoutOursAsync(string repoPath, string filePath);
    Task<OperationResult> CheckoutTheirsAsync(string repoPath, string filePath);
    Task<OperationResult<GitStatusDto>> GetStatusAsync(string repoPath);
    Task<OperationResult> CheckoutBranchAsync(string repoPath, string branchName);
    Task<OperationResult> CreateBranchAsync(string repoPath, string branchName, string? baseBranch = null);
    Task<OperationResult<IReadOnlyList<string>>> GetConflictedFilesAsync(string repoPath);
    Task<OperationResult> MergeFromBaseAsync(string repoPath, string baseBranch);
    Task<OperationResult<IReadOnlyList<GitStash>>> GetStashesAsync(string repoPath);
    Task<OperationResult> StashAsync(string repoPath, string name);
    Task<OperationResult> StashApplyAsync(string repoPath, int stashIndex, bool drop = true);
    Task<OperationResult<IReadOnlyList<string>>> GetLocalBranchesAsync(string repoPath);
    Task<OperationResult> DeleteBranchAsync(string repoPath, string branchName);
    Task<OperationResult> FetchAsync(string repoPath);
    Task<OperationResult<string>> CreatePullRequestAsync(string repoPath, string title, string body, string baseBranch);
    Task<OperationResult<IReadOnlyList<CommitSummary>>> GetLogAsync(string repoPath, int count = 20, string? author = null);
    Task<OperationResult> CherryPickAsync(string repoPath, string commitSha);
    Task<OperationResult> PushAsync(string repoPath, string branchName);
    Task<OperationResult> MoveFileAsync(string repoPath, string oldPath, string newPath);
    Task<OperationResult<bool>> IsDirtyAsync(string repoPath);
    string DetectProvider(string remoteUrl);
    Task<OperationResult<IReadOnlyList<BranchInfo>>> GetBranchInfoAsync(string repoPath, string? mainBranch = null, int staleDays = 14);
    Task<OperationResult<IReadOnlyList<CommitSummary>>> GetUnmergedCommitsAsync(string repoPath, string targetBranch, string sourceBranch);
    Task<OperationResult> CommitAsync(string repoPath, string message);
    Task<OperationResult<string>> GetStagedDiffAsync(string repoPath);
    Task<OperationResult<string>> PruneRemotesAsync(string repoPath);
    Task<OperationResult> StashDropAsync(string repoPath, int stashIndex);
}
