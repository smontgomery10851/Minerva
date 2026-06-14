using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.App.Services;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;

namespace Minerva.App.ViewModels;

public partial class DashboardViewModel : ViewModelBase
{
    private readonly IMensService _mens;
    private readonly IPullRequestStore _prStore;
    private readonly IClickUpService _clickUp;
    private readonly IGitService _gitService;
    private readonly ISulisService _sulis;
    private readonly AppSettings _settings;
    private readonly ITrayService _tray;
    private readonly StandupService _standup;
    private readonly ReorientationService _reorientation;
    private readonly WatchdogService _watchdog;

    [ObservableProperty] private string _orientationSummary = string.Empty;
    [ObservableProperty] private bool _isLoadingSummary;
    [ObservableProperty] private bool _isMensConfigured;

    // Standup
    [ObservableProperty] private string _standupText = string.Empty;
    [ObservableProperty] private bool _isGeneratingStandup;
    [ObservableProperty] private bool _standupCopied;
    public bool HasStandupText => !string.IsNullOrWhiteSpace(StandupText);

    // Stats
    [ObservableProperty] private int _openPrCount;
    [ObservableProperty] private int _awaitingReviewCount;
    [ObservableProperty] private int _changesRequestedCount;
    [ObservableProperty] private int _activeTaskCount;
    [ObservableProperty] private string _healthStatusLabel = string.Empty;
    [ObservableProperty] private string _healthStatusColor = "#4B5563";
    [ObservableProperty] private bool _allHealthy;
    public bool HasHealthWarning => !AllHealthy;

    // Repo context
    [ObservableProperty] private string _repoPath = string.Empty;
    [ObservableProperty] private string _currentBranch = string.Empty;

    // What Was I Doing?
    [ObservableProperty] private ObservableCollection<RepoBriefing> _repoBriefings = [];
    [ObservableProperty] private string _lastSessionLabel = string.Empty;
    [ObservableProperty] private bool _isLoadingReorientation;
    [ObservableProperty] private bool _isReorientationExpanded = true;
    public bool HasRepoBriefings => RepoBriefings.Count > 0;
    public bool HasLastSession => !string.IsNullOrWhiteSpace(LastSessionLabel);

    // Watchdog
    public IReadOnlyList<WatchdogIssue> WatchdogIssues => _watchdog.CurrentIssues;
    public bool HasWatchdogIssues => WatchdogIssues.Count > 0;

    public DashboardViewModel(
        IMensService mens,
        IPullRequestStore prStore,
        IClickUpService clickUp,
        IGitService gitService,
        ISulisService sulis,
        AppSettings settings,
        ITrayService tray,
        StandupService standup,
        ReorientationService reorientation,
        WatchdogService watchdog)
    {
        _mens = mens;
        _prStore = prStore;
        _clickUp = clickUp;
        _gitService = gitService;
        _sulis = sulis;
        _settings = settings;
        _tray = tray;
        _standup = standup;
        _reorientation = reorientation;
        _watchdog = watchdog;
        _isMensConfigured = mens.IsConfigured;

        _watchdog.StatusChanged += (_, _) =>
            System.Windows.Application.Current?.Dispatcher.Invoke(() =>
            {
                OnPropertyChanged(nameof(WatchdogIssues));
                OnPropertyChanged(nameof(HasWatchdogIssues));
            });
    }

    partial void OnStandupTextChanged(string value) => OnPropertyChanged(nameof(HasStandupText));
    partial void OnAllHealthyChanged(bool value) => OnPropertyChanged(nameof(HasHealthWarning));
    partial void OnRepoBriefingsChanged(ObservableCollection<RepoBriefing> value) => OnPropertyChanged(nameof(HasRepoBriefings));
    partial void OnLastSessionLabelChanged(string value) => OnPropertyChanged(nameof(HasLastSession));

    public override async Task OnNavigatedToAsync()
    {
        await LoadAsync();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsMensConfigured = _mens.IsConfigured;

        // Run PR, task, and health stats concurrently
        var prTask = LoadPrStatsAsync();
        var taskCountTask = LoadTaskCountAsync();
        var healthTask = LoadHealthAsync();
        var repoTask = LoadRepoBranchAsync();
        var reorientTask = LoadReorientationAsync();

        await Task.WhenAll(prTask, taskCountTask, healthTask, repoTask, reorientTask);

        // AI orientation — only if Mens is configured
        if (IsMensConfigured)
            await LoadOrientationAsync();
        else
            OrientationSummary = string.Empty;
    }

    private async Task LoadPrStatsAsync()
    {
        try
        {
            var prs = await _prStore.GetOpenAsync();
            OpenPrCount = prs.Count;
            AwaitingReviewCount = prs.Count(p => p.Status == Core.Models.PullRequestStatus.Open);
            ChangesRequestedCount = prs.Count(p => p.Status == Core.Models.PullRequestStatus.ChangesRequested);
        }
        catch { /* non-fatal */ }
    }

    private async Task LoadTaskCountAsync()
    {
        if (!_clickUp.IsConfigured) return;
        try
        {
            var result = await _clickUp.GetAssignedTasksAsync();
            ActiveTaskCount = result.Success ? (result.Data?.Count ?? 0) : 0;
        }
        catch { /* non-fatal */ }
    }

    private Task LoadHealthAsync()
    {
        var checks = _sulis.CurrentChecks;
        if (checks.Count == 0) return Task.CompletedTask;

        var worst = checks.Max(c => c.Status);
        AllHealthy = worst == Core.Models.HealthStatus.Healthy;
        HealthStatusColor = worst switch
        {
            Core.Models.HealthStatus.Healthy => "#2ECC71",
            Core.Models.HealthStatus.Warning => "#F59E0B",
            Core.Models.HealthStatus.Stopped => "#E74C3C",
            _ => "#4B5563"
        };
        HealthStatusLabel = worst switch
        {
            Core.Models.HealthStatus.Healthy => "All healthy",
            Core.Models.HealthStatus.Warning => "Warning",
            Core.Models.HealthStatus.Stopped => "Service stopped",
            _ => "Unknown"
        };

        _tray.SetHealthState(
            hasWarning: worst >= Core.Models.HealthStatus.Warning,
            hasCritical: worst >= Core.Models.HealthStatus.Stopped);

        return Task.CompletedTask;
    }

    private async Task LoadRepoBranchAsync()
    {
        var path = _settings.Git.WatchedRepoPaths.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(path)) return;
        RepoPath = path;
        try
        {
            var status = await _gitService.GetStatusAsync(path);
            if (status.Success)
                CurrentBranch = status.Data!.CurrentBranch;
        }
        catch { /* non-fatal */ }
    }

    [RelayCommand]
    private async Task GenerateStandupAsync()
    {
        IsGeneratingStandup = true;
        StandupText = string.Empty;
        StandupCopied = false;
        try
        {
            var data = await _standup.CollectAsync();

            if (IsMensConfigured)
            {
                var commits = data.RecentCommits.Select(x => new Core.Models.Commit
                {
                    Sha = x.Commit.Sha,
                    Message = x.Commit.Message,
                    Author = x.Commit.Author,
                    CommittedUtc = x.Commit.CommittedUtc,
                }).ToList();

                var result = await _mens.GenerateStandupAsync(commits, data.OpenPrs);
                StandupText = result.Success ? result.Data! : StandupService.FormatStructured(data);
            }
            else
            {
                StandupText = StandupService.FormatStructured(data);
            }

            OnPropertyChanged(nameof(HasStandupText));
        }
        catch { StandupText = string.Empty; }
        finally { IsGeneratingStandup = false; }
    }

    [RelayCommand]
    private async Task CopyStandupAsync()
    {
        if (string.IsNullOrWhiteSpace(StandupText)) return;
        System.Windows.Clipboard.SetText(StandupText);
        StandupCopied = true;
        await Task.Delay(2000);
        StandupCopied = false;
    }

    private async Task LoadReorientationAsync()
    {
        IsLoadingReorientation = true;
        try
        {
            var data = await _reorientation.CollectAsync();
            LastSessionLabel = data.LastSessionLabel;
            RepoBriefings = new ObservableCollection<RepoBriefing>(data.Repos);
        }
        catch { /* non-fatal */ }
        finally { IsLoadingReorientation = false; }
    }

    [RelayCommand]
    private void ToggleReorientation() => IsReorientationExpanded = !IsReorientationExpanded;

    private async Task LoadOrientationAsync()
    {
        IsLoadingSummary = true;
        OrientationSummary = string.Empty;
        try
        {
            // Gather context
            var recentCommits = new List<Core.Models.CommitSummary>();
            if (!string.IsNullOrWhiteSpace(RepoPath))
            {
                var logResult = await _gitService.GetLogAsync(RepoPath, count: 8);
                if (logResult.Success) recentCommits.AddRange(logResult.Data!);
            }

            var openPrs = await _prStore.GetOpenAsync();

            var activeTasks = new List<Core.Models.ClickUpTask>();
            if (_clickUp.IsConfigured)
            {
                var tasksResult = await _clickUp.GetAssignedTasksAsync();
                if (tasksResult.Success) activeTasks.AddRange(tasksResult.Data ?? []);
            }

            // Convert CommitSummary → Commit for Mens interface
            var commits = recentCommits.Select(c => new Core.Models.Commit
            {
                Sha = c.Sha,
                Message = c.Message,
                Author = c.Author,
                CommittedUtc = c.CommittedUtc
            }).ToList();

            var result = await _mens.WhatWasIDoingAsync(commits, activeTasks, openPrs);
            OrientationSummary = result.Success ? result.Data! : string.Empty;
        }
        catch { OrientationSummary = string.Empty; }
        finally { IsLoadingSummary = false; }
    }
}
