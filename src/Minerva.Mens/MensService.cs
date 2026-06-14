using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Mens;

/// <summary>
/// Mens — the mind of Minerva. Powered by Semantic Kernel + OpenAI.
/// Checks the API key on every call so settings changes take effect immediately.
/// </summary>
public class MensService : IMensService
{
    private readonly AppSettings _settings;
    private readonly ILogger<MensService> _logger;

    public MensService(AppSettings settings, ILogger<MensService> logger)
    {
        _settings = settings;
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings.Ai.OpenAiApiKey);

    public async Task<OperationResult<string>> ExplainConflictAsync(ConflictFile conflict)
    {
        var kernel = BuildKernel();
        if (kernel is null) return NotConfigured();

        var prompt = $"""
            You are a senior software engineer helping resolve a git merge conflict. Be concise, technical, and actionable.

            Conflicted file: {conflict.FilePath}

            BASE (common ancestor):
            ```
            {Truncate(conflict.BaseContent, 2500)}
            ```

            OURS (current branch):
            ```
            {Truncate(conflict.OurContent, 2500)}
            ```

            THEIRS (incoming):
            ```
            {Truncate(conflict.TheirContent, 2500)}
            ```

            Explain in plain language:
            1. What changed on our side vs the base
            2. What changed on their side vs the base
            3. Whether the changes conflict logically or can be merged safely
            4. Recommended resolution strategy (2-3 sentences)

            Be direct. No preamble.
            """;

        return await InvokeAsync(kernel, prompt);
    }

    public async Task<OperationResult<string>> SuggestCommitMessageAsync(string diff, string? ticketId = null)
    {
        var kernel = BuildKernel();
        if (kernel is null) return NotConfigured();

        var ticketRef = ticketId is not null ? $"\nTicket: {ticketId}" : string.Empty;

        var prompt = $"""
            Generate a git commit message following the Conventional Commits specification.
            Format: type(scope): description   [max 72 chars total]
            Types: feat, fix, refactor, chore, docs, test, perf
            {ticketRef}

            Diff:
            ```
            {Truncate(diff, 4000)}
            ```

            Reply with ONLY the commit message line. Nothing else.
            """;

        return await InvokeAsync(kernel, prompt);
    }

    public async Task<OperationResult<string>> ExplainPrDiffAsync(string diff, string? prTitle = null)
    {
        var kernel = BuildKernel();
        if (kernel is null) return NotConfigured();

        var titleLine = prTitle is not null ? $"PR Title: {prTitle}\n" : string.Empty;

        var prompt = $"""
            You summarize pull requests for developer code review.
            {titleLine}
            Write 2-3 sentences covering: what problem this solves, the main approach taken, and any notable risks or side effects.

            Diff:
            ```
            {Truncate(diff, 5000)}
            ```

            Be concise and technical. No bullet points.
            """;

        return await InvokeAsync(kernel, prompt);
    }

    public async Task<OperationResult<string>> GenerateStandupAsync(
        IReadOnlyList<Commit> commits, IReadOnlyList<PullRequest> prs)
    {
        var kernel = BuildKernel();
        if (kernel is null) return NotConfigured();

        var commitLines = commits.Take(10)
            .Select(c => $"- {c.Message} ({c.Sha[..Math.Min(7, c.Sha.Length)]})")
            .ToList();

        var prLines = prs.Take(5)
            .Select(p => $"- [{p.Status}] {p.Title}")
            .ToList();

        var prompt = $"""
            Generate a brief daily standup update for a software engineer.

            Recent commits:
            {string.Join('\n', commitLines.DefaultIfEmpty("(none)"))}

            Open pull requests:
            {string.Join('\n', prLines.DefaultIfEmpty("(none)"))}

            Format the standup as three sections: **Yesterday**, **Today**, **Blockers**.
            Keep it under 6 bullet points total. Be specific, use past/present tense appropriately.
            """;

        return await InvokeAsync(kernel, prompt);
    }

    public async Task<OperationResult<string>> WhatWasIDoingAsync(
        IReadOnlyList<Commit> recentCommits,
        IReadOnlyList<ClickUpTask> activeTasks,
        IReadOnlyList<PullRequest> openPrs)
    {
        var kernel = BuildKernel();
        if (kernel is null) return NotConfigured();

        var commitLines = recentCommits.Take(8)
            .Select(c => $"- {c.CommittedUtc:MMM d HH:mm} — {c.Message}")
            .ToList();

        var taskLines = activeTasks.Take(5)
            .Select(t => $"- [{t.Status}] {t.Name}")
            .ToList();

        var prLines = openPrs.Take(5)
            .Select(p => $"- [{p.Status}] {p.Title} → {p.TargetBranch}")
            .ToList();

        var prompt = $"""
            Help a developer quickly re-orient after being away from their work.

            Recent commits (newest first):
            {string.Join('\n', commitLines.DefaultIfEmpty("(no recent commits)"))}

            Active tasks:
            {string.Join('\n', taskLines.DefaultIfEmpty("(none)"))}

            Open pull requests:
            {string.Join('\n', prLines.DefaultIfEmpty("(none)"))}

            Write 3-4 sentences starting with "You were working on..." that summarizes:
            - The main thing they were doing
            - What's in progress or waiting for review
            - A clear recommended next action

            Be specific. No bullet points. Direct and energizing tone.
            """;

        return await InvokeAsync(kernel, prompt);
    }

    // ── Kernel factory ────────────────────────────────────────────────

    private Kernel? BuildKernel()
    {
        var key = _settings.Ai.OpenAiApiKey;
        if (string.IsNullOrWhiteSpace(key)) return null;

        try
        {
            var builder = Kernel.CreateBuilder();
            builder.AddOpenAIChatCompletion(_settings.Ai.ModelId, key);
            return builder.Build();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to build Semantic Kernel");
            return null;
        }
    }

    private async Task<OperationResult<string>> InvokeAsync(Kernel kernel, string prompt)
    {
        try
        {
            var result = await kernel.InvokePromptAsync(prompt);
            var text = result.GetValue<string>() ?? string.Empty;
            return OperationResult<string>.Ok(text.Trim());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Mens AI call failed");
            return OperationResult<string>.Fail($"AI error: {ex.Message}");
        }
    }

    private static OperationResult<string> NotConfigured() =>
        OperationResult<string>.Fail("Mens not configured — add your OpenAI API key in Settings.");

    private static string Truncate(string content, int maxChars) =>
        content.Length <= maxChars ? content : content[..maxChars] + "\n[…truncated]";
}
