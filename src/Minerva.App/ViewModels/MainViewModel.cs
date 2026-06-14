using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.App.Services;

namespace Minerva.App.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly INavigationService _nav;
    private readonly IAegisService _aegis;

    [ObservableProperty] private ViewModelBase? _currentPage;
    [ObservableProperty] private NavItem _activeNav = NavItem.Dashboard;
    [ObservableProperty] private bool _isSidebarCollapsed;
    [ObservableProperty] private int _prAttentionCount;
    [ObservableProperty] private int _taskAttentionCount;

    // ── Aegis dialog ──────────────────────────────────────────
    [ObservableProperty] private bool _aegisIsOpen;
    [ObservableProperty] private string _aegisTitle = string.Empty;
    [ObservableProperty] private string? _aegisWarning;
    [ObservableProperty] private ObservableCollection<string> _aegisSteps = [];

    public MainViewModel(INavigationService nav, IAegisService aegis)
    {
        _nav = nav;
        _aegis = aegis;
        _nav.Navigated += (_, vm) => CurrentPage = vm;
        _aegis.ApprovalRequested += OnAegisApprovalRequested;
    }

    private void OnAegisApprovalRequested(object? sender, AegisRequest e)
    {
        AegisTitle = e.Title;
        AegisWarning = e.Warning;
        AegisSteps = new ObservableCollection<string>(e.Steps);
        AegisIsOpen = true;
    }

    [RelayCommand]
    private void AegisConfirm()
    {
        AegisIsOpen = false;
        _aegis.Respond(true);
    }

    [RelayCommand]
    private void AegisCancel()
    {
        AegisIsOpen = false;
        _aegis.Respond(false);
    }

    [RelayCommand]
    private void Navigate(NavItem target)
    {
        ActiveNav = target;
        switch (target)
        {
            case NavItem.Dashboard:    _nav.NavigateTo<DashboardViewModel>(); break;
            case NavItem.GitButler:    _nav.NavigateTo<GitButlerViewModel>(); break;
            case NavItem.PullRequests: _nav.NavigateTo<PullRequestsViewModel>(); break;
            case NavItem.WorkCenter:   _nav.NavigateTo<WorkCenterViewModel>(); break;
            case NavItem.Conflicts:    _nav.NavigateTo<ConflictsViewModel>(); break;
            case NavItem.Deployments:  _nav.NavigateTo<DeploymentViewModel>(); break;
            case NavItem.Sulis:        _nav.NavigateTo<SulisViewModel>(); break;
            case NavItem.Settings:     _nav.NavigateTo<SettingsViewModel>(); break;
        }
    }

    [RelayCommand]
    private void ToggleSidebar() => IsSidebarCollapsed = !IsSidebarCollapsed;

    public void Initialize() => Navigate(NavItem.Dashboard);
}

public enum NavItem
{
    Dashboard, GitButler, PullRequests, WorkCenter, Conflicts, Deployments, Sulis, Settings
}
