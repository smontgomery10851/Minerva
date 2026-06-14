using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

/// <summary>
/// Arachne — the weaver who connects threads. Sends Slack notifications.
/// </summary>
public interface ISlackService
{
    bool IsConfigured { get; }
    Task<OperationResult> SendMessageAsync(string channel, string text);
    Task<OperationResult> SendPrNotificationAsync(PullRequest pr, string eventDescription);
    Task<OperationResult> SendReviewNudgeAsync(PullRequest pr, string reviewerHandle);
    Task<OperationResult> SendClickUpAlertAsync(ClickUpTask task, string changeDescription);
    Task<OperationResult> SendDailyDigestAsync(int openPrs, int awaitingReview, int changesRequested, int readyToMerge);
}
