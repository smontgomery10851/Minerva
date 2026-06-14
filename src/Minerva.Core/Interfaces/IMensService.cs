using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

/// <summary>
/// Mens — the mind of Minerva. AI-powered analysis and suggestions.
/// </summary>
public interface IMensService
{
    bool IsConfigured { get; }
    Task<OperationResult<string>> ExplainConflictAsync(ConflictFile conflict);
    Task<OperationResult<string>> SuggestCommitMessageAsync(string diff, string? ticketId = null);
    Task<OperationResult<string>> ExplainPrDiffAsync(string diff, string? prTitle = null);
    Task<OperationResult<string>> GenerateStandupAsync(IReadOnlyList<Commit> commits, IReadOnlyList<PullRequest> prs);
    Task<OperationResult<string>> WhatWasIDoingAsync(IReadOnlyList<Commit> recentCommits,
        IReadOnlyList<ClickUpTask> activeTasks, IReadOnlyList<PullRequest> openPrs);
}
