using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Mens;

/// <summary>
/// Mens stub — used when no OpenAI key is configured.
/// </summary>
public class NullMensService : IMensService
{
    public bool IsConfigured => false;

    public Task<OperationResult<string>> ExplainConflictAsync(ConflictFile conflict) =>
        Task.FromResult(OperationResult<string>.Fail("AI not configured. Add OpenAI API key in settings."));

    public Task<OperationResult<string>> SuggestCommitMessageAsync(string diff, string? ticketId = null) =>
        Task.FromResult(OperationResult<string>.Fail("AI not configured."));

    public Task<OperationResult<string>> ExplainPrDiffAsync(string diff, string? prTitle = null) =>
        Task.FromResult(OperationResult<string>.Fail("AI not configured."));

    public Task<OperationResult<string>> GenerateStandupAsync(IReadOnlyList<Commit> commits, IReadOnlyList<PullRequest> prs) =>
        Task.FromResult(OperationResult<string>.Fail("AI not configured."));

    public Task<OperationResult<string>> WhatWasIDoingAsync(IReadOnlyList<Commit> recentCommits,
        IReadOnlyList<ClickUpTask> activeTasks, IReadOnlyList<PullRequest> openPrs) =>
        Task.FromResult(OperationResult<string>.Fail("AI not configured."));
}
