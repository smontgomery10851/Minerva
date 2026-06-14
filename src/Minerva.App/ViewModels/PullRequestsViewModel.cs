using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.App.Services;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.ViewModels;

public partial class PrItemViewModel : ObservableObject
{
    public int Id { get; init; }
    public string ExternalId { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Author { get; init; } = string.Empty;
    public string SourceBranch { get; init; } = string.Empty;
    public string TargetBranch { get; init; } = string.Empty;
    public string Provider { get; init; } = string.Empty;
    public string? LinkedTicketId { get; init; }
    public string? Url { get; init; }
    public PullRequestStatus Status { get; init; }
    public string StatusLabel => Status.ToString();
    public string StatusColor => Status switch
    {
        PullRequestStatus.Approved => "#2ECC71",
        PullRequestStatus.ChangesRequested => "#E74C3C",
        PullRequestStatus.Draft => "#8B9CB6",
        PullRequestStatus.Open => "#00B4D8",
        PullRequestStatus.Merged => "#9B59B6",
        PullRequestStatus.Closed => "#555F6E",
        _ => "#8B9CB6"
    };
    public string ProviderIcon => Provider == "GitHub" ? "" : "";
    public DateTime CreatedUtc { get; init; }
    public string AgeLabel
    {
        get
        {
            var age = DateTime.UtcNow - CreatedUtc;
            return age.TotalDays >= 1 ? $"{(int)age.TotalDays}d ago" : $"{(int)age.TotalHours}h ago";
        }
    }

    public string TicketGroupKey => !string.IsNullOrWhiteSpace(LinkedTicketId)
        ? LinkedTicketId!
        : "(No Ticket)";

    // ── Diff Explainer ────────────────────────────────────────
    [ObservableProperty] private bool _isExplaining;
    [ObservableProperty] private string? _explanationText;
    [ObservableProperty] private bool _isExplanationExpanded;

    public bool HasExplanation => !string.IsNullOrWhiteSpace(ExplanationText);

    partial void OnExplanationTextChanged(string? value) => OnPropertyChanged(nameof(HasExplanation));
}

public partial class PullRequestsViewModel : ViewModelBase
{
    private readonly IPullRequestStore _store;
    private readonly IPrPollingService _polling;
    private readonly IPrBodyGenerator _bodyGenerator;
    private readonly IMensService _mens;
    private readonly PrDiffService _diffService;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _filterText = string.Empty;
    [ObservableProperty] private string _selectedProvider = "All";
    [ObservableProperty] private string _selectedStatus = "All";
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string? _generatedPrBody;
    [ObservableProperty] private bool _showPrBodyPanel;
    [ObservableProperty] private bool _isGroupByTicket;

    public ObservableCollection<PrItemViewModel> PullRequests { get; } = [];
    public ICollectionView PrView { get; }

    public bool IsMensConfigured => _mens.IsConfigured;

    public IRelayCommand SetGroupModeCommand { get; }
    public IRelayCommand RefreshCommand { get; }
    public IRelayCommand<PrItemViewModel> OpenInBrowserCommand { get; }
    public IRelayCommand<PrItemViewModel> CopyUrlCommand { get; }
    public IRelayCommand<PrItemViewModel> GeneratePrBodyCommand { get; }
    public IRelayCommand<PrItemViewModel> ExplainPrCommand { get; }
    public IRelayCommand CopyGeneratedBodyCommand { get; }
    public IRelayCommand ClosePrBodyPanelCommand { get; }

    public PullRequestsViewModel(
        IPullRequestStore store,
        IPrPollingService polling,
        IPrBodyGenerator bodyGenerator,
        IMensService mens,
        PrDiffService diffService)
    {
        _store = store;
        _polling = polling;
        _bodyGenerator = bodyGenerator;
        _mens = mens;
        _diffService = diffService;

        PrView = CollectionViewSource.GetDefaultView(PullRequests);
        PrView.Filter = ApplyFilter;
        PrView.SortDescriptions.Add(new SortDescription(nameof(PrItemViewModel.Status), ListSortDirection.Ascending));
        PrView.SortDescriptions.Add(new SortDescription(nameof(PrItemViewModel.CreatedUtc), ListSortDirection.Descending));
        PrView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PrItemViewModel.StatusLabel)));

        SetGroupModeCommand = new RelayCommand<string>(mode =>
            IsGroupByTicket = mode == "ticket");
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        OpenInBrowserCommand = new RelayCommand<PrItemViewModel>(OpenInBrowser);
        CopyUrlCommand = new RelayCommand<PrItemViewModel>(CopyUrl);
        GeneratePrBodyCommand = new AsyncRelayCommand<PrItemViewModel>(GeneratePrBodyAsync);
        ExplainPrCommand = new AsyncRelayCommand<PrItemViewModel>(ExplainPrAsync);
        CopyGeneratedBodyCommand = new RelayCommand(CopyGeneratedBody);
        ClosePrBodyPanelCommand = new RelayCommand(() => ShowPrBodyPanel = false);

        _polling.PrsRefreshed += OnPrsRefreshed;
    }

    public override async Task OnNavigatedToAsync()
    {
        await LoadFromStoreAsync();
    }

    partial void OnFilterTextChanged(string value) => PrView.Refresh();
    partial void OnSelectedProviderChanged(string value) => PrView.Refresh();
    partial void OnSelectedStatusChanged(string value) => PrView.Refresh();

    partial void OnIsGroupByTicketChanged(bool value)
    {
        PrView.GroupDescriptions.Clear();
        PrView.SortDescriptions.Clear();

        if (value)
        {
            PrView.GroupDescriptions.Add(
                new PropertyGroupDescription(nameof(PrItemViewModel.TicketGroupKey)));
            PrView.SortDescriptions.Add(
                new SortDescription(nameof(PrItemViewModel.TicketGroupKey), ListSortDirection.Ascending));
            PrView.SortDescriptions.Add(
                new SortDescription(nameof(PrItemViewModel.CreatedUtc), ListSortDirection.Descending));
        }
        else
        {
            PrView.GroupDescriptions.Add(
                new PropertyGroupDescription(nameof(PrItemViewModel.StatusLabel)));
            PrView.SortDescriptions.Add(
                new SortDescription(nameof(PrItemViewModel.Status), ListSortDirection.Ascending));
            PrView.SortDescriptions.Add(
                new SortDescription(nameof(PrItemViewModel.CreatedUtc), ListSortDirection.Descending));
        }

        PrView.Refresh();
    }

    private bool ApplyFilter(object obj)
    {
        if (obj is not PrItemViewModel pr) return false;

        if (SelectedProvider != "All" && pr.Provider != SelectedProvider) return false;
        if (SelectedStatus != "All" && pr.StatusLabel != SelectedStatus) return false;

        if (!string.IsNullOrWhiteSpace(FilterText))
        {
            var q = FilterText.ToLowerInvariant();
            if (!pr.Title.ToLowerInvariant().Contains(q) &&
                !(pr.LinkedTicketId?.ToLowerInvariant().Contains(q) ?? false) &&
                !pr.Author.ToLowerInvariant().Contains(q) &&
                !pr.SourceBranch.ToLowerInvariant().Contains(q))
                return false;
        }

        return true;
    }

    private async Task RefreshAsync()
    {
        IsLoading = true;
        StatusMessage = "Refreshing...";
        try
        {
            await _polling.RefreshNowAsync();
            await LoadFromStoreAsync();
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadFromStoreAsync()
    {
        IsLoading = true;
        try
        {
            var prs = await _store.GetOpenAsync();
            PullRequests.Clear();
            foreach (var pr in prs)
                PullRequests.Add(MapToItem(pr));

            StatusMessage = PullRequests.Count == 0
                ? "No open pull requests found."
                : $"{PullRequests.Count} PR{(PullRequests.Count == 1 ? "" : "s")} across {PullRequests.Select(p => p.Provider).Distinct().Count()} provider(s)";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void OnPrsRefreshed(object? sender, EventArgs e)
    {
        _ = LoadFromStoreAsync();
    }

    private static void OpenInBrowser(PrItemViewModel? pr)
    {
        if (string.IsNullOrWhiteSpace(pr?.Url)) return;
        Process.Start(new ProcessStartInfo(pr.Url) { UseShellExecute = true });
    }

    private static void CopyUrl(PrItemViewModel? pr)
    {
        if (string.IsNullOrWhiteSpace(pr?.Url)) return;
        Clipboard.SetText(pr.Url);
    }

    private async Task GeneratePrBodyAsync(PrItemViewModel? pr)
    {
        if (pr is null) return;
        IsLoading = true;
        StatusMessage = "Generating PR body…";
        try
        {
            var dto = await _bodyGenerator.GenerateAsync(pr.SourceBranch);
            GeneratedPrBody = $"**Title:** {dto.Title}\n\n---\n\n{dto.Body}";
            ShowPrBodyPanel = true;
            StatusMessage = pr.LinkedTicketId is not null
                ? $"PR body generated from {pr.LinkedTicketId}"
                : "PR body generated";
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task ExplainPrAsync(PrItemViewModel? pr)
    {
        if (pr is null || !_mens.IsConfigured) return;

        // Toggle off if already shown
        if (pr.IsExplanationExpanded && pr.HasExplanation)
        {
            pr.IsExplanationExpanded = false;
            return;
        }

        pr.IsExplaining = true;
        pr.IsExplanationExpanded = true;

        try
        {
            if (!pr.HasExplanation)
            {
                var diff = await _diffService.GetDiffAsync(pr.Provider, pr.Url, pr.ExternalId);
                if (string.IsNullOrWhiteSpace(diff))
                {
                    pr.ExplanationText = "Could not fetch diff — check your token or view the PR in the browser.";
                }
                else
                {
                    var result = await _mens.ExplainPrDiffAsync(diff, pr.Title);
                    pr.ExplanationText = result.Success ? result.Data : result.Error;
                }
            }
        }
        catch (Exception ex)
        {
            pr.ExplanationText = $"Error: {ex.Message}";
        }
        finally
        {
            pr.IsExplaining = false;
        }
    }

    private void CopyGeneratedBody()
    {
        if (!string.IsNullOrWhiteSpace(GeneratedPrBody))
            Clipboard.SetText(GeneratedPrBody);
    }

    private static PrItemViewModel MapToItem(PullRequest pr) => new()
    {
        Id = pr.Id,
        ExternalId = pr.ExternalId,
        Title = pr.Title,
        Author = pr.Author,
        SourceBranch = pr.SourceBranch,
        TargetBranch = pr.TargetBranch,
        Provider = pr.Provider,
        LinkedTicketId = pr.LinkedTicketId,
        Url = pr.Url,
        Status = pr.Status,
        CreatedUtc = pr.CreatedUtc
    };
}
