using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;

namespace Minerva.App.ViewModels;

public sealed class PipelineRunViewModel
{
    public DeploymentRun Run { get; }

    public PipelineRunViewModel(DeploymentRun run) => Run = run;

    public string PipelineName  => Run.PipelineName;
    public string RepoName      => Run.RepoName;
    public string Provider      => Run.Provider;
    public DeploymentStatus Status => Run.Status;
    public string Branch        => Run.Branch;
    public string TriggeredBy   => Run.TriggeredBy ?? "unknown";
    public string CommitMessage => Run.CommitMessage?.Split('\n')[0] ?? string.Empty;
    public string Url           => Run.Url ?? string.Empty;

    public string StatusLabel => Run.Status switch
    {
        DeploymentStatus.Success   => "Success",
        DeploymentStatus.Failed    => "Failed",
        DeploymentStatus.InProgress => "Running",
        DeploymentStatus.Queued    => "Queued",
        DeploymentStatus.Cancelled => "Cancelled",
        _                          => "Unknown",
    };

    public string StatusIcon => Run.Status switch
    {
        DeploymentStatus.Success    => "✓",
        DeploymentStatus.Failed     => "✗",
        DeploymentStatus.InProgress => "⟳",
        DeploymentStatus.Queued     => "○",
        DeploymentStatus.Cancelled  => "⊘",
        _                           => "?",
    };

    public string StatusColor => Run.Status switch
    {
        DeploymentStatus.Success    => "#2ECC71",
        DeploymentStatus.Failed     => "#E74C3C",
        DeploymentStatus.InProgress => "#F59E0B",
        DeploymentStatus.Queued     => "#8B9CB6",
        DeploymentStatus.Cancelled  => "#555F6E",
        _                           => "#4B5563",
    };

    public string ProviderLabel => Run.Provider == "GitHub" ? "GitHub Actions" : "Azure Pipelines";

    public string ProviderColor => Run.Provider == "GitHub" ? "#C9D1D9" : "#0078D4";

    public string TimeAgo
    {
        get
        {
            var age = DateTime.UtcNow - Run.StartedUtc;
            if (age.TotalMinutes < 1)  return "just now";
            if (age.TotalHours   < 1)  return $"{(int)age.TotalMinutes}m ago";
            if (age.TotalDays    < 1)  return $"{(int)age.TotalHours}h ago";
            return $"{(int)age.TotalDays}d ago";
        }
    }

    public string Duration
    {
        get
        {
            var end = Run.FinishedUtc ?? (Run.Status == DeploymentStatus.InProgress ? DateTime.UtcNow : Run.StartedUtc);
            var span = end - Run.StartedUtc;
            if (span.TotalSeconds < 60) return $"{(int)span.TotalSeconds}s";
            if (span.TotalHours   < 1)  return $"{(int)span.TotalMinutes}m {span.Seconds}s";
            return $"{(int)span.TotalHours}h {span.Minutes}m";
        }
    }

    public bool IsRunning => Run.Status == DeploymentStatus.InProgress;
    public bool HasUrl    => !string.IsNullOrWhiteSpace(Run.Url);
}

public partial class DeploymentViewModel : ViewModelBase
{
    private readonly IEnumerable<IDeploymentService> _services;

    [ObservableProperty] private ObservableCollection<PipelineRunViewModel> _runs = [];
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _lastRefreshed = string.Empty;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private int _selectedFilter; // 0=All 1=Failed 2=Running

    private ICollectionView? _filteredView;
    public ICollectionView FilteredRuns => _filteredView ??= CreateView();

    public bool IsNotConfigured => !_services.Any(s => s.IsConfigured);
    public bool HasRuns         => Runs.Count > 0;
    public int  FailedCount     => Runs.Count(r => r.Status == DeploymentStatus.Failed);

    public DeploymentViewModel(IEnumerable<IDeploymentService> services)
    {
        _services = services;
    }

    partial void OnSelectedFilterChanged(int value) => FilteredRuns.Refresh();

    public override async Task OnNavigatedToAsync() => await LoadAsync();

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        _filteredView = null;
        OnPropertyChanged(nameof(FilteredRuns));

        var allRuns = new List<PipelineRunViewModel>();
        var errors  = new List<string>();

        foreach (var svc in _services.Where(s => s.IsConfigured))
        {
            var result = await svc.GetRecentRunsAsync(30);
            if (result.Success)
                allRuns.AddRange(result.Data!.Select(r => new PipelineRunViewModel(r)));
            else
                errors.Add($"{svc.Provider}: {result.Error}");
        }

        Runs = new ObservableCollection<PipelineRunViewModel>(
            allRuns.OrderByDescending(r => r.Run.StartedUtc));

        _filteredView = CreateView();
        OnPropertyChanged(nameof(FilteredRuns));
        OnPropertyChanged(nameof(HasRuns));
        OnPropertyChanged(nameof(FailedCount));
        OnPropertyChanged(nameof(IsNotConfigured));

        LastRefreshed = $"Updated {DateTime.Now:HH:mm:ss}";
        ErrorMessage  = errors.Count > 0 ? string.Join("  ·  ", errors) : null;
        IsLoading     = false;
    }

    [RelayCommand]
    private static void OpenUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    private ICollectionView CreateView()
    {
        var view = CollectionViewSource.GetDefaultView(Runs);
        view.Filter = o => o is PipelineRunViewModel vm && SelectedFilter switch
        {
            1 => vm.Status == DeploymentStatus.Failed,
            2 => vm.Status == DeploymentStatus.InProgress,
            _ => true,
        };
        return view;
    }
}
