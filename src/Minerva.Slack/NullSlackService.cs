using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Slack;

/// <summary>
/// Arachne stub — used when no Slack webhook is configured. All calls succeed silently.
/// </summary>
public class NullSlackService : ISlackService
{
    public bool IsConfigured => false;

    public Task<OperationResult> SendMessageAsync(string channel, string text) =>
        Task.FromResult(OperationResult.Ok());

    public Task<OperationResult> SendPrNotificationAsync(PullRequest pr, string eventDescription) =>
        Task.FromResult(OperationResult.Ok());

    public Task<OperationResult> SendReviewNudgeAsync(PullRequest pr, string reviewerHandle) =>
        Task.FromResult(OperationResult.Ok());

    public Task<OperationResult> SendClickUpAlertAsync(ClickUpTask task, string changeDescription) =>
        Task.FromResult(OperationResult.Ok());

    public Task<OperationResult> SendDailyDigestAsync(int openPrs, int awaitingReview, int changesRequested, int readyToMerge) =>
        Task.FromResult(OperationResult.Ok());
}
