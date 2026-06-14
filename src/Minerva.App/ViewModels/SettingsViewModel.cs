using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.Core.DTOs;

namespace Minerva.App.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly AppSettings _settings;

    // GitHub
    [ObservableProperty] private string _gitHubToken = string.Empty;
    [ObservableProperty] private string _gitHubUsername = string.Empty;

    // Azure DevOps
    [ObservableProperty] private string _azureDevOpsToken = string.Empty;
    [ObservableProperty] private string _azureDevOpsOrg = string.Empty;
    [ObservableProperty] private string _azureDevOpsProject = string.Empty;
    [ObservableProperty] private string _azureDevOpsUsername = string.Empty;

    // ClickUp
    [ObservableProperty] private string _clickUpApiToken = string.Empty;
    [ObservableProperty] private string _clickUpTeamId = string.Empty;
    [ObservableProperty] private string _clickUpTaskIdPrefix = string.Empty;

    // Slack / Arachne
    [ObservableProperty] private string _slackWebhookUrl = string.Empty;

    // Mens AI
    [ObservableProperty] private string _openAiApiKey = string.Empty;
    [ObservableProperty] private string _openAiModelId = "gpt-4o";

    // Review Nudge
    [ObservableProperty] private bool _reviewNudgeEnabled;
    [ObservableProperty] private int _reviewNudgeAfterHours = 4;
    [ObservableProperty] private string _reviewerSlackHandle = string.Empty;

    // Sulis / health
    [ObservableProperty] private string _sqlServerEndpoint = string.Empty;

    // Preferences
    [ObservableProperty] private bool _showMythologyTooltips = true;
    [ObservableProperty] private bool _minimizeToTray = true;

    // Save feedback
    [ObservableProperty] private bool _settingsSaved;
    [ObservableProperty] private string _saveMessage = string.Empty;

    public SettingsViewModel(AppSettings settings)
    {
        _settings = settings;

        _gitHubToken = settings.Git.GitHubToken ?? string.Empty;
        _gitHubUsername = settings.Git.GitHubUsername ?? string.Empty;
        _azureDevOpsToken = settings.Git.AzureDevOpsToken ?? string.Empty;
        _azureDevOpsOrg = settings.Git.AzureDevOpsOrg ?? string.Empty;
        _azureDevOpsProject = settings.Git.AzureDevOpsProject ?? string.Empty;
        _azureDevOpsUsername = settings.Git.AzureDevOpsUsername ?? string.Empty;
        _clickUpApiToken = settings.ClickUp.PersonalApiToken ?? string.Empty;
        _clickUpTeamId = settings.ClickUp.TeamId ?? string.Empty;
        _clickUpTaskIdPrefix = settings.ClickUp.TaskIdPrefix ?? string.Empty;
        _slackWebhookUrl = settings.Slack.WebhookUrl ?? string.Empty;
        _openAiApiKey = settings.Ai.OpenAiApiKey ?? string.Empty;
        _openAiModelId = settings.Ai.ModelId;
        _reviewNudgeEnabled = settings.Git.ReviewNudgeEnabled;
        _reviewNudgeAfterHours = settings.Git.ReviewNudgeAfterHours;
        _reviewerSlackHandle = settings.Git.ReviewerSlackHandle ?? string.Empty;
        _sqlServerEndpoint = settings.Sulis.SqlServerEndpoint ?? string.Empty;
        _showMythologyTooltips = settings.Ui.ShowMythologyTooltips;
        _minimizeToTray = settings.Ui.MinimizeToTray;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        // 1. Update the in-memory singleton so services pick up changes immediately
        _settings.Git.GitHubToken = NullIfEmpty(GitHubToken);
        _settings.Git.GitHubUsername = NullIfEmpty(GitHubUsername);
        _settings.Git.AzureDevOpsToken = NullIfEmpty(AzureDevOpsToken);
        _settings.Git.AzureDevOpsOrg = NullIfEmpty(AzureDevOpsOrg);
        _settings.Git.AzureDevOpsProject = NullIfEmpty(AzureDevOpsProject);
        _settings.Git.AzureDevOpsUsername = NullIfEmpty(AzureDevOpsUsername);
        _settings.ClickUp.PersonalApiToken = NullIfEmpty(ClickUpApiToken);
        _settings.ClickUp.TeamId = NullIfEmpty(ClickUpTeamId);
        _settings.ClickUp.TaskIdPrefix = NullIfEmpty(ClickUpTaskIdPrefix);
        _settings.Slack.WebhookUrl = NullIfEmpty(SlackWebhookUrl);
        _settings.Ai.OpenAiApiKey = NullIfEmpty(OpenAiApiKey);
        _settings.Ai.ModelId = string.IsNullOrWhiteSpace(OpenAiModelId) ? "gpt-4o" : OpenAiModelId;
        _settings.Git.ReviewNudgeEnabled = ReviewNudgeEnabled;
        _settings.Git.ReviewNudgeAfterHours = ReviewNudgeAfterHours < 1 ? 1 : ReviewNudgeAfterHours;
        _settings.Git.ReviewerSlackHandle = NullIfEmpty(ReviewerSlackHandle);
        _settings.Sulis.SqlServerEndpoint = NullIfEmpty(SqlServerEndpoint);
        _settings.Ui.ShowMythologyTooltips = ShowMythologyTooltips;
        _settings.Ui.MinimizeToTray = MinimizeToTray;

        // 2. Persist to appsettings.json
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
            var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            await File.WriteAllTextAsync(path, json);
            SaveMessage = "Settings saved.";
        }
        catch (Exception ex)
        {
            SaveMessage = $"Save failed: {ex.Message}";
        }

        SettingsSaved = true;
        await Task.Delay(3000);
        SettingsSaved = false;
        SaveMessage = string.Empty;
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
