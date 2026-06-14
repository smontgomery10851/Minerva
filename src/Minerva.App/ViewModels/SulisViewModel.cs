using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.ViewModels;

public partial class HealthCheckViewModel : ObservableObject
{
    public string Name { get; init; } = string.Empty;
    public string? Subtitle { get; init; }
    public HealthCategory Category { get; init; }

    [ObservableProperty] private HealthStatus _status;
    [ObservableProperty] private string? _detail;
    [ObservableProperty] private DateTime _checkedUtc = DateTime.UtcNow;

    partial void OnStatusChanged(HealthStatus value)
    {
        OnPropertyChanged(nameof(StatusColor));
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(StatusDot));
    }

    public string StatusColor => Status switch
    {
        HealthStatus.Healthy => "#2ECC71",
        HealthStatus.Warning => "#F59E0B",
        HealthStatus.Stopped => "#E74C3C",
        _ => "#4B5563"
    };

    public string StatusLabel => Status switch
    {
        HealthStatus.Healthy => "HEALTHY",
        HealthStatus.Warning => "WARNING",
        HealthStatus.Stopped => "STOPPED",
        _ => "UNKNOWN"
    };

    public string StatusDot => Status switch
    {
        HealthStatus.Healthy => "●",
        HealthStatus.Warning => "◐",
        HealthStatus.Stopped => "○",
        _ => "·"
    };

    public string CategoryIcon => Category switch
    {
        HealthCategory.Process => "⚙",
        HealthCategory.WindowsService => "⚡",
        HealthCategory.Disk => "💾",
        HealthCategory.Memory => "📊",
        _ => "•"
    };

    public string AgeLabel
    {
        get
        {
            var age = DateTime.UtcNow - CheckedUtc;
            if (age.TotalSeconds < 10) return "just now";
            if (age.TotalSeconds < 60) return $"{(int)age.TotalSeconds}s ago";
            if (age.TotalMinutes < 60) return $"{(int)age.TotalMinutes}m ago";
            return $"{(int)age.TotalHours}h ago";
        }
    }
}

public partial class SulisViewModel : ViewModelBase
{
    private readonly ISulisService _sulis;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _allHealthy;
    [ObservableProperty] private string _overallStatusLabel = "Checking…";
    [ObservableProperty] private string _overallStatusColor = "#4B5563";
    public bool IsHealthWarning => !AllHealthy;
    [ObservableProperty] private string _lastRefreshedLabel = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;

    public ObservableCollection<HealthCheckViewModel> ProcessChecks { get; } = [];
    public ObservableCollection<HealthCheckViewModel> ServiceChecks { get; } = [];
    public ObservableCollection<HealthCheckViewModel> ResourceChecks { get; } = [];

    public IRelayCommand RefreshCommand { get; }

    public SulisViewModel(ISulisService sulis)
    {
        _sulis = sulis;
        _sulis.HealthRefreshed += OnHealthRefreshed;
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
    }

    public override async Task OnNavigatedToAsync()
    {
        if (_sulis.CurrentChecks.Count == 0)
            await RefreshAsync();
        else
            ApplyChecks(_sulis.CurrentChecks);
    }

    private async Task RefreshAsync()
    {
        IsLoading = true;
        StatusMessage = "Scanning environment…";
        try
        {
            var checks = await _sulis.RefreshAsync();
            ApplyChecks(checks);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void OnHealthRefreshed(object? sender, EventArgs e)
    {
        Application.Current.Dispatcher.InvokeAsync(() => ApplyChecks(_sulis.CurrentChecks));
    }

    private void ApplyChecks(IReadOnlyList<DevHealthCheck> checks)
    {
        ProcessChecks.Clear();
        ServiceChecks.Clear();
        ResourceChecks.Clear();

        foreach (var c in checks)
        {
            var vm = MapCheck(c);
            switch (c.Category)
            {
                case HealthCategory.Process:
                    ProcessChecks.Add(vm);
                    break;
                case HealthCategory.WindowsService:
                    ServiceChecks.Add(vm);
                    break;
                default:
                    ResourceChecks.Add(vm);
                    break;
            }
        }

        var worstStatus = checks.Count > 0
            ? checks.Max(c => c.Status)
            : HealthStatus.Unknown;

        AllHealthy = worstStatus == HealthStatus.Healthy;

        OverallStatusColor = worstStatus switch
        {
            HealthStatus.Healthy => "#2ECC71",
            HealthStatus.Warning => "#F59E0B",
            HealthStatus.Stopped => "#E74C3C",
            _ => "#4B5563"
        };

        OverallStatusLabel = worstStatus switch
        {
            HealthStatus.Healthy => "All Systems Healthy",
            HealthStatus.Warning => "Warnings Detected",
            HealthStatus.Stopped => "Services Stopped",
            _ => "Status Unknown"
        };

        var issueCount = checks.Count(c => c.Status != HealthStatus.Healthy);
        StatusMessage = issueCount == 0
            ? $"{checks.Count} checks passed"
            : $"{issueCount} issue{(issueCount == 1 ? "" : "s")} detected";

        LastRefreshedLabel = $"Last checked {DateTime.Now:HH:mm:ss}";
    }

    private static HealthCheckViewModel MapCheck(DevHealthCheck c) => new()
    {
        Name = c.Name,
        Subtitle = c.Subtitle,
        Category = c.Category,
        Status = c.Status,
        Detail = c.Detail,
        CheckedUtc = c.CheckedUtc
    };
}
