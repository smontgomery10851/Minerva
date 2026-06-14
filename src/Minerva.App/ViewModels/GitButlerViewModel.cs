using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.App.Services;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.ViewModels;

// ─── Branch item ───────────────────────────────────────────────
public partial class BranchItemViewModel : ObservableObject
{
    public string Name { get; init; } = string.Empty;
    public DateTime? LastCommitDate { get; init; }
    public string? LastAuthor { get; init; }
    public bool IsMerged { get; init; }
    public bool IsStale { get; init; }
    public bool IsCurrent { get; init; }
    public int? StaleDays { get; init; }

    [ObservableProperty] private bool _isPendingDelete;
    [ObservableProperty] private bool _isSelectedForCleanup;

    public string AgeLabel
    {
        get
        {
            if (!LastCommitDate.HasValue) return "unknown";
            var days = (int)(DateTime.UtcNow - LastCommitDate.Value).TotalDays;
            return days switch
            {
                0 => "today",
                1 => "yesterday",
                < 7 => $"{days}d ago",
                < 30 => $"{days / 7}w ago",
                < 365 => $"{days / 30}mo ago",
                _ => $"{days / 365}y ago"
            };
        }
    }

    public string StatusBadge => IsMerged ? "MERGED" : (IsStale ? "STALE" : "ACTIVE");
    public string StatusColor => IsMerged ? "#4B5563" : (IsStale ? "#F59E0B" : "#2ECC71");
}

// ─── Release commit item ───────────────────────────────────────
public partial class ReleaseCommitViewModel : ObservableObject
{
    public string Sha { get; init; } = string.Empty;
    public string ShortSha => Sha.Length >= 7 ? Sha[..7] : Sha;
    public string Message { get; init; } = string.Empty;
    public string Author { get; init; } = string.Empty;
    public DateTime CommittedUtc { get; init; }

    [ObservableProperty] private bool _isSelected = true;
    [ObservableProperty] private string? _cherryPickStatus; // null | "Picked" | "Conflict" | "Skipped"

    public string DateLabel => CommittedUtc.ToLocalTime().ToString("MMM d HH:mm");
    public string StatusColor => CherryPickStatus switch
    {
        "Picked" => "#2ECC71",
        "Conflict" => "#E74C3C",
        "Skipped" => "#4B5563",
        _ => "transparent"
    };
    public bool HasPickStatus => CherryPickStatus != null;
}

// ─── Stash item ────────────────────────────────────────────────
public partial class StashItemViewModel : ObservableObject
{
    public int Index { get; init; }
    public string RefName { get; init; } = string.Empty;   // stash@{N}
    public string Description { get; init; } = string.Empty; // full %gs subject

    [ObservableProperty] private bool _isPendingDrop;

    // Parse "WIP on branch: message" or just use the whole description
    public string BranchLabel
    {
        get
        {
            if (Description.StartsWith("WIP on ", StringComparison.Ordinal))
            {
                var colon = Description.IndexOf(':', 7);
                if (colon > 7) return Description[7..colon];
            }
            return string.Empty;
        }
    }

    public string MessageLabel
    {
        get
        {
            if (Description.StartsWith("WIP on ", StringComparison.Ordinal))
            {
                var colon = Description.IndexOf(':', 7);
                if (colon > 7 && colon + 2 < Description.Length)
                    return Description[(colon + 2)..];
            }
            return Description;
        }
    }

    public DateTime StashedUtc { get; init; }
    public string AgeLabel
    {
        get
        {
            var ago = DateTime.UtcNow - StashedUtc;
            return ago.TotalDays >= 1 ? $"{(int)ago.TotalDays}d ago"
                 : ago.TotalHours >= 1 ? $"{(int)ago.TotalHours}h ago"
                 : $"{(int)ago.TotalMinutes}m ago";
        }
    }
}

// ─── Hotfix step ───────────────────────────────────────────────
public enum HotfixStepStatus { Pending, Running, Done, Failed, Skipped }

public partial class HotfixStepViewModel : ObservableObject
{
    public string Label { get; init; } = string.Empty;
    [ObservableProperty] private HotfixStepStatus _status = HotfixStepStatus.Pending;
    [ObservableProperty] private string _detail = string.Empty;

    public string StatusIcon => Status switch
    {
        HotfixStepStatus.Running => "⟳",
        HotfixStepStatus.Done    => "✓",
        HotfixStepStatus.Failed  => "✗",
        HotfixStepStatus.Skipped => "—",
        _                        => "○"
    };
    public string StatusColor => Status switch
    {
        HotfixStepStatus.Running => "#F59E0B",
        HotfixStepStatus.Done    => "#2ECC71",
        HotfixStepStatus.Failed  => "#E74C3C",
        HotfixStepStatus.Skipped => "#4B5563",
        _                        => "#374151"
    };

    partial void OnStatusChanged(HotfixStepStatus value)
    {
        OnPropertyChanged(nameof(StatusIcon));
        OnPropertyChanged(nameof(StatusColor));
    }
}

// ─── Main ViewModel ───────────────────────────────────────────
public partial class GitButlerViewModel : ViewModelBase
{
    private readonly IGitService _git;
    private readonly AppSettings _settings;
    private readonly IAegisService _aegis;
    private readonly IMensService _mens;

    // ── Repo ──────────────────────────────────────────────────
    [ObservableProperty] private string _selectedRepoPath = string.Empty;
    [ObservableProperty] private string _currentBranch = string.Empty;
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private int _aheadBy;
    [ObservableProperty] private int _behindBy;
    public string AheadLabel => AheadBy > 0 ? AheadBy.ToString() : string.Empty;
    public string BehindLabel => BehindBy > 0 ? BehindBy.ToString() : string.Empty;
    [ObservableProperty] private ObservableCollection<string> _repoPaths = [];
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private bool _isLoading;

    // ── Tabs ─────────────────────────────────────────────────
    [ObservableProperty] private int _selectedTab; // 0=Status 1=Branches 2=Release 3=Cleanup 4=Stash

    // ── Status tab ───────────────────────────────────────────
    [ObservableProperty] private ObservableCollection<string> _modifiedFiles = [];
    [ObservableProperty] private ObservableCollection<string> _stagedFiles = [];
    [ObservableProperty] private ObservableCollection<string> _untrackedFiles = [];
    public bool HasStagedFiles => StagedFiles.Count > 0;
    public bool HasModifiedFiles => ModifiedFiles.Count > 0;
    public bool HasUntrackedFiles => UntrackedFiles.Count > 0;
    public bool IsCleanRepo => !IsDirty && !IsLoading;

    // ── Branch tab ───────────────────────────────────────────
    [ObservableProperty] private ObservableCollection<BranchItemViewModel> _branches = [];
    [ObservableProperty] private ObservableCollection<BranchItemViewModel> _filteredBranches = [];
    public bool HasFilteredBranches => FilteredBranches.Count > 0;
    public bool HasNoBranches => FilteredBranches.Count == 0;
    [ObservableProperty] private int _selectedBranchFilter; // 0=All 1=Stale 2=Merged
    [ObservableProperty] private string _mainBranch = "main";
    [ObservableProperty] private int _staleBranchDays = 14;

    // ── Commit card ──────────────────────────────────────────
    [ObservableProperty] private string _commitMessage = string.Empty;
    [ObservableProperty] private string _detectedTicketId = string.Empty;
    [ObservableProperty] private bool _isSuggestingMessage;
    [ObservableProperty] private bool _commitMessageCopied;
    [ObservableProperty] private string _commitResultMessage = string.Empty;
    public bool HasDetectedTicket  => !string.IsNullOrWhiteSpace(DetectedTicketId);
    public bool CanCommit          => HasStagedFiles && !string.IsNullOrWhiteSpace(CommitMessage) && !IsLoading;
    public bool CanSuggestMessage  => _mens.IsConfigured && !IsSuggestingMessage;
    public bool IsMensConfigured   => _mens.IsConfigured;

    // ── Hotfix tab ───────────────────────────────────────────
    [ObservableProperty] private string _hotfixSourceBranch = "main";
    [ObservableProperty] private string _hotfixTargetBranch = string.Empty;
    [ObservableProperty] private ObservableCollection<ReleaseCommitViewModel> _hotfixCommits = [];
    [ObservableProperty] private ObservableCollection<HotfixStepViewModel> _hotfixSteps = [];
    [ObservableProperty] private bool _isRunningHotfix;
    [ObservableProperty] private bool _hotfixComplete;
    public bool HasHotfixCommits => HotfixCommits.Count > 0;
    public bool HasNoHotfixCommits => HotfixCommits.Count == 0;
    public bool HasHotfixSteps => HotfixSteps.Count > 0;
    public bool CanRunHotfix => HasHotfixCommits
                             && !string.IsNullOrWhiteSpace(HotfixTargetBranch)
                             && !IsRunningHotfix;

    // ── Cleanup tab ──────────────────────────────────────────
    [ObservableProperty] private ObservableCollection<BranchItemViewModel> _cleanupCandidates = [];
    [ObservableProperty] private string _pruneLog = string.Empty;
    public bool HasCleanupCandidates => CleanupCandidates.Count > 0;
    public bool HasNoCleanupCandidates => CleanupCandidates.Count == 0;
    public int SelectedForCleanupCount => CleanupCandidates.Count(b => b.IsSelectedForCleanup);
    public bool CanDeleteSelected => SelectedForCleanupCount > 0 && !IsLoading;

    // ── Stash tab ────────────────────────────────────────────
    [ObservableProperty] private ObservableCollection<StashItemViewModel> _stashes = [];
    [ObservableProperty] private string _newStashName = string.Empty;
    public bool HasStashes => Stashes.Count > 0;
    public bool HasNoStashes => Stashes.Count == 0;
    public bool CanCreateStash => IsDirty && !IsLoading;

    // ── Release tab ──────────────────────────────────────────
    [ObservableProperty] private string _sourceBranch = string.Empty;
    [ObservableProperty] private string _targetBranch = string.Empty;
    [ObservableProperty] private ObservableCollection<ReleaseCommitViewModel> _releaseCommits = [];
    [ObservableProperty] private bool _isExecutingPlan;
    public bool CanExecutePlan => !IsExecutingPlan && HasReleaseCommits;
    [ObservableProperty] private string _executionLog = string.Empty;
    [ObservableProperty] private bool _hasReleaseCommits;

    public GitButlerViewModel(IGitService git, AppSettings settings, IAegisService aegis, IMensService mens)
    {
        _git = git;
        _settings = settings;
        _aegis = aegis;
        _mens = mens;
        _staleBranchDays = settings.Git.StalebranchDays;

        foreach (var p in settings.Git.WatchedRepoPaths)
            RepoPaths.Add(p);

        _selectedRepoPath = settings.Git.WatchedRepoPaths.FirstOrDefault() ?? string.Empty;
    }

    public override async Task OnNavigatedToAsync()
    {
        if (!string.IsNullOrWhiteSpace(SelectedRepoPath))
            await RefreshStatusAsync();
    }

    // ── Repo selection ───────────────────────────────────────

    partial void OnSelectedRepoPathChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
            _ = RefreshStatusAsync();
    }

    // ── Status tab commands ──────────────────────────────────

    [RelayCommand]
    private async Task RefreshStatusAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        StatusMessage = string.Empty;
        try
        {
            var result = await _git.GetStatusAsync(SelectedRepoPath);
            if (!result.Success)
            {
                StatusMessage = result.Error!;
                return;
            }
            var dto = result.Data!;
            CurrentBranch = dto.CurrentBranch;
            IsDirty = dto.IsDirty;
            AheadBy = dto.AheadBy;
            BehindBy = dto.BehindBy;

            ModifiedFiles = new ObservableCollection<string>(dto.ModifiedFiles);
            StagedFiles = new ObservableCollection<string>(dto.StagedFiles);
            UntrackedFiles = new ObservableCollection<string>(dto.UntrackedFiles);
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task FetchAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        StatusMessage = "Fetching…";
        try
        {
            var result = await _git.FetchAsync(SelectedRepoPath);
            StatusMessage = result.Success ? "Fetch complete." : $"Fetch failed: {result.Error}";
            if (result.Success) await RefreshStatusAsync();
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task PushAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath) || string.IsNullOrWhiteSpace(CurrentBranch)) return;
        IsLoading = true;
        StatusMessage = $"Pushing {CurrentBranch}…";
        try
        {
            var result = await _git.PushAsync(SelectedRepoPath, CurrentBranch);
            StatusMessage = result.Success ? "Push complete." : $"Push failed: {result.Error}";
            if (result.Success) await RefreshStatusAsync();
        }
        finally { IsLoading = false; }
    }

    // ── Branch tab commands ──────────────────────────────────

    [RelayCommand]
    private async Task LoadBranchesAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        StatusMessage = string.Empty;
        try
        {
            var result = await _git.GetBranchInfoAsync(SelectedRepoPath, MainBranch, StaleBranchDays);
            if (!result.Success)
            {
                StatusMessage = result.Error!;
                return;
            }

            var vms = result.Data!
                .OrderBy(b => b.IsCurrent ? 0 : 1)
                .ThenBy(b => b.Name)
                .Select(b => new BranchItemViewModel
                {
                    Name = b.Name,
                    LastCommitDate = b.LastCommitDate,
                    LastAuthor = b.LastAuthor,
                    IsMerged = b.IsMerged,
                    IsStale = b.IsStale,
                    IsCurrent = b.IsCurrent,
                    StaleDays = b.StaleDays
                })
                .ToList();

            Branches = new ObservableCollection<BranchItemViewModel>(vms);
            ApplyBranchFilter();
            BuildCleanupCandidates(vms);
        }
        finally { IsLoading = false; }
    }

    private static readonly HashSet<string> ProtectedBranches =
        new(StringComparer.OrdinalIgnoreCase) { "main", "master", "develop", "development" };

    private void BuildCleanupCandidates(List<BranchItemViewModel> all)
    {
        var candidates = all
            .Where(b => !b.IsCurrent
                     && !ProtectedBranches.Contains(b.Name)
                     && !b.Name.StartsWith("release/", StringComparison.OrdinalIgnoreCase)
                     && !b.Name.StartsWith("hotfix/", StringComparison.OrdinalIgnoreCase)
                     && (b.IsMerged || b.IsStale))
            .ToList();

        // Subscribe to selection changes so CanDeleteSelected updates
        foreach (var c in candidates)
            c.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(BranchItemViewModel.IsSelectedForCleanup))
                {
                    OnPropertyChanged(nameof(SelectedForCleanupCount));
                    OnPropertyChanged(nameof(CanDeleteSelected));
                }
            };

        CleanupCandidates = new ObservableCollection<BranchItemViewModel>(candidates);
    }

    partial void OnAheadByChanged(int value) => OnPropertyChanged(nameof(AheadLabel));
    partial void OnBehindByChanged(int value) => OnPropertyChanged(nameof(BehindLabel));
    partial void OnIsDirtyChanged(bool value)
    {
        OnPropertyChanged(nameof(IsCleanRepo));
        OnPropertyChanged(nameof(CanCreateStash));
    }
    partial void OnIsLoadingChanged(bool value) { OnPropertyChanged(nameof(IsCleanRepo)); OnPropertyChanged(nameof(CanCommit)); }
    partial void OnStagedFilesChanged(ObservableCollection<string> value) { OnPropertyChanged(nameof(HasStagedFiles)); OnPropertyChanged(nameof(CanCommit)); }
    partial void OnModifiedFilesChanged(ObservableCollection<string> value) => OnPropertyChanged(nameof(HasModifiedFiles));
    partial void OnUntrackedFilesChanged(ObservableCollection<string> value) => OnPropertyChanged(nameof(HasUntrackedFiles));
    partial void OnCurrentBranchChanged(string value) { DetectedTicketId = ExtractTicketId(value); OnPropertyChanged(nameof(HasDetectedTicket)); }
    partial void OnDetectedTicketIdChanged(string value) => OnPropertyChanged(nameof(HasDetectedTicket));
    partial void OnCommitMessageChanged(string value) => OnPropertyChanged(nameof(CanCommit));
    partial void OnIsSuggestingMessageChanged(bool value) => OnPropertyChanged(nameof(CanSuggestMessage));
    partial void OnFilteredBranchesChanged(ObservableCollection<BranchItemViewModel> value)
    {
        OnPropertyChanged(nameof(HasFilteredBranches));
        OnPropertyChanged(nameof(HasNoBranches));
    }
    partial void OnIsExecutingPlanChanged(bool value) => OnPropertyChanged(nameof(CanExecutePlan));
    partial void OnHasReleaseCommitsChanged(bool value) => OnPropertyChanged(nameof(CanExecutePlan));
    partial void OnSelectedBranchFilterChanged(int value) => ApplyBranchFilter();
    partial void OnHotfixCommitsChanged(ObservableCollection<ReleaseCommitViewModel> value)
    {
        OnPropertyChanged(nameof(HasHotfixCommits));
        OnPropertyChanged(nameof(HasNoHotfixCommits));
        OnPropertyChanged(nameof(CanRunHotfix));
    }
    partial void OnHotfixStepsChanged(ObservableCollection<HotfixStepViewModel> value) =>
        OnPropertyChanged(nameof(HasHotfixSteps));
    partial void OnIsRunningHotfixChanged(bool value) => OnPropertyChanged(nameof(CanRunHotfix));
    partial void OnHotfixTargetBranchChanged(string value) => OnPropertyChanged(nameof(CanRunHotfix));

    partial void OnStashesChanged(ObservableCollection<StashItemViewModel> value)
    {
        OnPropertyChanged(nameof(HasStashes));
        OnPropertyChanged(nameof(HasNoStashes));
    }
    partial void OnCleanupCandidatesChanged(ObservableCollection<BranchItemViewModel> value)
    {
        OnPropertyChanged(nameof(HasCleanupCandidates));
        OnPropertyChanged(nameof(HasNoCleanupCandidates));
        OnPropertyChanged(nameof(SelectedForCleanupCount));
        OnPropertyChanged(nameof(CanDeleteSelected));
    }

    private void ApplyBranchFilter()
    {
        var filtered = SelectedBranchFilter switch
        {
            1 => Branches.Where(b => b.IsStale && !b.IsCurrent),
            2 => Branches.Where(b => b.IsMerged && !b.IsCurrent),
            _ => Branches.AsEnumerable()
        };
        FilteredBranches = new ObservableCollection<BranchItemViewModel>(filtered);
    }

    [RelayCommand]
    private void RequestDeleteBranch(BranchItemViewModel branch)
    {
        foreach (var b in Branches) b.IsPendingDelete = false;
        branch.IsPendingDelete = true;
    }

    [RelayCommand]
    private void CancelDelete(BranchItemViewModel branch)
    {
        branch.IsPendingDelete = false;
    }

    [RelayCommand]
    private void SetTab(string tabIndex)
    {
        if (int.TryParse(tabIndex, out var idx))
            SelectedTab = idx;
    }

    [RelayCommand]
    private async Task ConfirmDeleteBranchAsync(BranchItemViewModel branch)
    {
        if (branch.IsCurrent)
        {
            StatusMessage = "Cannot delete the current branch.";
            return;
        }
        IsLoading = true;
        try
        {
            var result = await _git.DeleteBranchAsync(SelectedRepoPath, branch.Name);
            if (result.Success)
            {
                Branches.Remove(branch);
                CleanupCandidates.Remove(branch);
                ApplyBranchFilter();
                StatusMessage = $"Deleted branch '{branch.Name}'.";
            }
            else
            {
                branch.IsPendingDelete = false;
                StatusMessage = $"Delete failed: {result.Error}";
            }
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task CheckoutBranchAsync(BranchItemViewModel branch)
    {
        if (branch.IsCurrent) return;
        IsLoading = true;
        StatusMessage = $"Checking out {branch.Name}…";
        try
        {
            var result = await _git.CheckoutBranchAsync(SelectedRepoPath, branch.Name);
            StatusMessage = result.Success ? $"Switched to {branch.Name}." : $"Checkout failed: {result.Error}";
            if (result.Success) await RefreshStatusAsync();
        }
        finally { IsLoading = false; }
    }

    // ── Commit card commands ─────────────────────────────────

    [RelayCommand]
    private async Task SuggestCommitMessageAsync()
    {
        if (!_mens.IsConfigured || string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsSuggestingMessage = true;
        try
        {
            var diffResult = await _git.GetStagedDiffAsync(SelectedRepoPath);
            if (!diffResult.Success || string.IsNullOrWhiteSpace(diffResult.Data)) return;

            var ticketArg = string.IsNullOrWhiteSpace(DetectedTicketId) ? null : DetectedTicketId;
            var result = await _mens.SuggestCommitMessageAsync(diffResult.Data, ticketArg);
            if (result.Success && !string.IsNullOrWhiteSpace(result.Data))
                CommitMessage = result.Data;
        }
        finally { IsSuggestingMessage = false; }
    }

    [RelayCommand]
    private async Task CopyCommitMessageAsync()
    {
        if (string.IsNullOrWhiteSpace(CommitMessage)) return;
        System.Windows.Clipboard.SetText(CommitMessage);
        CommitMessageCopied = true;
        await Task.Delay(2000);
        CommitMessageCopied = false;
    }

    [RelayCommand]
    private async Task CommitAsync()
    {
        if (!CanCommit) return;
        IsLoading = true;
        CommitResultMessage = string.Empty;
        try
        {
            var result = await _git.CommitAsync(SelectedRepoPath, CommitMessage);
            if (result.Success)
            {
                CommitMessage = string.Empty;
                CommitResultMessage = "Committed successfully.";
                await RefreshStatusAsync();
            }
            else
            {
                CommitResultMessage = $"Commit failed: {result.Error}";
            }
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private void UseTicketPrefix()
    {
        if (string.IsNullOrWhiteSpace(DetectedTicketId)) return;
        var prefix = $"{DetectedTicketId}: ";
        if (!CommitMessage.StartsWith(prefix))
            CommitMessage = prefix + CommitMessage.TrimStart();
    }

    private static string ExtractTicketId(string branchName)
    {
        if (string.IsNullOrWhiteSpace(branchName)) return string.Empty;
        var m = Regex.Match(branchName, @"([A-Z]{2,10}-\d{1,6})", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value.ToUpperInvariant() : string.Empty;
    }

    // ── Hotfix tab commands ──────────────────────────────────

    [RelayCommand]
    private async Task LoadHotfixCommitsAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath) ||
            string.IsNullOrWhiteSpace(HotfixSourceBranch) ||
            string.IsNullOrWhiteSpace(HotfixTargetBranch)) return;

        IsLoading = true;
        HotfixSteps = [];
        HotfixComplete = false;
        StatusMessage = string.Empty;
        try
        {
            var result = await _git.GetUnmergedCommitsAsync(
                SelectedRepoPath, HotfixTargetBranch, HotfixSourceBranch);
            if (!result.Success) { StatusMessage = result.Error!; return; }

            HotfixCommits = new ObservableCollection<ReleaseCommitViewModel>(
                result.Data!.Select(c => new ReleaseCommitViewModel
                {
                    Sha = c.Sha,
                    Message = c.Message,
                    Author = c.Author,
                    CommittedUtc = c.CommittedUtc,
                    IsSelected = false
                }));

            StatusMessage = HotfixCommits.Count == 0
                ? $"No unmerged commits from '{HotfixSourceBranch}' into '{HotfixTargetBranch}'."
                : $"{HotfixCommits.Count} commit(s) available to hotfix.";
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task RunHotfixAsync()
    {
        var selected = HotfixCommits.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0)
        {
            StatusMessage = "Select at least one commit to hotfix.";
            return;
        }

        // Build the step plan
        var steps = new List<HotfixStepViewModel>
        {
            new() { Label = "Pre-flight: working tree clean" },
            new() { Label = "Pre-flight: target branch exists" },
            new() { Label = $"Fetch origin" },
        };
        foreach (var c in Enumerable.Reverse(selected))
            steps.Add(new HotfixStepViewModel
            {
                Label = $"Cherry-pick {c.ShortSha}: {c.Message[..Math.Min(55, c.Message.Length)]}"
            });
        steps.Add(new HotfixStepViewModel { Label = $"Push '{HotfixTargetBranch}'" });

        // Aegis approval
        var approved = await _aegis.RequestApprovalAsync(
            $"Hotfix → {HotfixTargetBranch}",
            steps.Select(s => s.Label).ToList(),
            AheadBy > 0 ? $"Branch has {AheadBy} unpushed commit(s)." : null);
        if (!approved) return;

        HotfixSteps = new ObservableCollection<HotfixStepViewModel>(steps);
        IsRunningHotfix = true;
        HotfixComplete = false;

        async Task<bool> RunStep(HotfixStepViewModel step, Func<Task<OperationResult>> action)
        {
            step.Status = HotfixStepStatus.Running;
            var result = await action();
            if (result.Success)
            {
                step.Status = HotfixStepStatus.Done;
                return true;
            }
            step.Status = HotfixStepStatus.Failed;
            step.Detail = result.Error ?? "Unknown error";
            StatusMessage = $"Hotfix stopped: {step.Detail}";
            // Mark remaining as skipped
            foreach (var s in HotfixSteps.Where(s => s.Status == HotfixStepStatus.Pending))
                s.Status = HotfixStepStatus.Skipped;
            return false;
        }

        try
        {
            // Step 0 — clean working tree
            var cleanStep = steps[0];
            cleanStep.Status = HotfixStepStatus.Running;
            var statusResult = await _git.GetStatusAsync(SelectedRepoPath);
            if (!statusResult.Success || statusResult.Data!.IsDirty)
            {
                cleanStep.Status = HotfixStepStatus.Failed;
                cleanStep.Detail = "Working tree has uncommitted changes — stash or commit first.";
                StatusMessage = cleanStep.Detail;
                foreach (var s in HotfixSteps.Where(s => s.Status == HotfixStepStatus.Pending))
                    s.Status = HotfixStepStatus.Skipped;
                return;
            }
            cleanStep.Status = HotfixStepStatus.Done;

            // Step 1 — target branch exists
            var branchStep = steps[1];
            branchStep.Status = HotfixStepStatus.Running;
            var branchesResult = await _git.GetLocalBranchesAsync(SelectedRepoPath);
            var targetExists = branchesResult.Success &&
                               branchesResult.Data!.Any(b =>
                                   string.Equals(b.Trim('*', ' '), HotfixTargetBranch,
                                                 StringComparison.OrdinalIgnoreCase));
            if (!targetExists)
            {
                branchStep.Status = HotfixStepStatus.Failed;
                branchStep.Detail = $"Branch '{HotfixTargetBranch}' not found locally. Create it first.";
                StatusMessage = branchStep.Detail;
                foreach (var s in HotfixSteps.Where(s => s.Status == HotfixStepStatus.Pending))
                    s.Status = HotfixStepStatus.Skipped;
                return;
            }
            branchStep.Status = HotfixStepStatus.Done;

            // Step 2 — fetch
            if (!await RunStep(steps[2], () => _git.FetchAsync(SelectedRepoPath))) return;

            // Step 3 — checkout target branch
            var checkout = await _git.CheckoutBranchAsync(SelectedRepoPath, HotfixTargetBranch);
            if (!checkout.Success)
            {
                StatusMessage = $"Could not checkout '{HotfixTargetBranch}': {checkout.Error}";
                return;
            }

            // Steps 3..N — cherry-picks (oldest first = reverse of the list)
            var pickSteps = steps.Skip(3).Take(selected.Count).Zip(Enumerable.Reverse(selected)).ToList();
            foreach (var (step, commit) in pickSteps)
            {
                if (!await RunStep(step, () => _git.CherryPickAsync(SelectedRepoPath, commit.Sha)))
                {
                    commit.CherryPickStatus = "Conflict";
                    return;
                }
                commit.CherryPickStatus = "Picked";
            }

            // Last step — push
            if (!await RunStep(steps[^1], () => _git.PushAsync(SelectedRepoPath, HotfixTargetBranch))) return;

            HotfixComplete = true;
            StatusMessage = $"Hotfix complete — {selected.Count} commit(s) pushed to '{HotfixTargetBranch}'.";
            await RefreshStatusAsync();
        }
        finally { IsRunningHotfix = false; }
    }

    // ── Stash tab commands ───────────────────────────────────

    [RelayCommand]
    private async Task LoadStashesAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        try
        {
            var result = await _git.GetStashesAsync(SelectedRepoPath);
            if (!result.Success) { StatusMessage = result.Error!; return; }
            Stashes = new ObservableCollection<StashItemViewModel>(
                result.Data!.Select(s => new StashItemViewModel
                {
                    Index = s.Index,
                    RefName = s.Name,
                    Description = s.ShortDescription,
                    StashedUtc = s.StashedUtc
                }));
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task CreateStashAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        var name = string.IsNullOrWhiteSpace(NewStashName)
            ? $"Stash {DateTime.Now:MMM d HH:mm}"
            : NewStashName.Trim();
        IsLoading = true;
        StatusMessage = $"Stashing as '{name}'…";
        try
        {
            var result = await _git.StashAsync(SelectedRepoPath, name);
            if (result.Success)
            {
                NewStashName = string.Empty;
                StatusMessage = $"Stashed as '{name}'.";
                await RefreshStatusAsync();
                await LoadStashesAsync();
            }
            else
            {
                StatusMessage = $"Stash failed: {result.Error}";
            }
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task ApplyStashAsync(StashItemViewModel? stash)
    {
        if (stash is null || string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        StatusMessage = $"Applying {stash.RefName}…";
        try
        {
            var result = await _git.StashApplyAsync(SelectedRepoPath, stash.Index, drop: false);
            StatusMessage = result.Success
                ? $"Applied {stash.RefName} (stash kept)."
                : $"Apply failed: {result.Error}";
            if (result.Success) await RefreshStatusAsync();
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task PopStashAsync(StashItemViewModel? stash)
    {
        if (stash is null || string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        StatusMessage = $"Popping {stash.RefName}…";
        try
        {
            var result = await _git.StashApplyAsync(SelectedRepoPath, stash.Index, drop: true);
            if (result.Success)
            {
                StatusMessage = $"Popped {stash.RefName}.";
                await RefreshStatusAsync();
                await LoadStashesAsync();
            }
            else
            {
                StatusMessage = $"Pop failed: {result.Error}";
            }
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private void RequestDropStash(StashItemViewModel stash) => stash.IsPendingDrop = true;

    [RelayCommand]
    private void CancelDropStash(StashItemViewModel stash) => stash.IsPendingDrop = false;

    [RelayCommand]
    private async Task ConfirmDropStashAsync(StashItemViewModel? stash)
    {
        if (stash is null || string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        try
        {
            var result = await _git.StashDropAsync(SelectedRepoPath, stash.Index);
            if (result.Success)
            {
                StatusMessage = $"Dropped {stash.RefName}.";
                await LoadStashesAsync();
            }
            else
            {
                stash.IsPendingDrop = false;
                StatusMessage = $"Drop failed: {result.Error}";
            }
        }
        finally { IsLoading = false; }
    }

    // ── Cleanup tab commands ─────────────────────────────────

    [RelayCommand]
    private void SelectAllCleanup()
    {
        foreach (var b in CleanupCandidates) b.IsSelectedForCleanup = true;
    }

    [RelayCommand]
    private void DeselectAllCleanup()
    {
        foreach (var b in CleanupCandidates) b.IsSelectedForCleanup = false;
    }

    [RelayCommand]
    private async Task DeleteSelectedCleanupAsync()
    {
        var toDelete = CleanupCandidates.Where(b => b.IsSelectedForCleanup).ToList();
        if (toDelete.Count == 0) return;

        var steps = toDelete
            .Select(b => $"Delete '{b.Name}' ({b.StatusBadge}, last commit {b.AgeLabel})")
            .ToList<string>();

        var approved = await _aegis.RequestApprovalAsync(
            $"Delete {toDelete.Count} Branch(es)", steps,
            toDelete.Any(b => !b.IsMerged)
                ? "Some selected branches are stale but NOT merged. Deletion is permanent."
                : null);

        if (!approved) return;

        IsLoading = true;
        var failed = new List<string>();
        try
        {
            foreach (var branch in toDelete)
            {
                var result = await _git.DeleteBranchAsync(SelectedRepoPath, branch.Name);
                if (result.Success)
                {
                    Branches.Remove(branch);
                    CleanupCandidates.Remove(branch);
                }
                else
                {
                    failed.Add($"{branch.Name}: {result.Error}");
                }
            }

            ApplyBranchFilter();
            OnPropertyChanged(nameof(HasCleanupCandidates));
            OnPropertyChanged(nameof(HasNoCleanupCandidates));

            StatusMessage = failed.Count == 0
                ? $"Deleted {toDelete.Count} branch(es)."
                : $"Deleted {toDelete.Count - failed.Count}/{toDelete.Count}. Failures: {string.Join(", ", failed)}";
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task PruneRemotesAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath)) return;
        IsLoading = true;
        PruneLog = "Pruning remote tracking branches…";
        try
        {
            var result = await _git.PruneRemotesAsync(SelectedRepoPath);
            if (result.Success)
            {
                var output = result.Data!;
                PruneLog = string.IsNullOrWhiteSpace(output)
                    ? "Nothing to prune — all remote tracking branches are up to date."
                    : output;
                StatusMessage = "Remote prune complete.";
            }
            else
            {
                PruneLog = $"Prune failed: {result.Error}";
            }
        }
        finally { IsLoading = false; }
    }

    // ── Release tab commands ─────────────────────────────────

    [RelayCommand]
    private async Task LoadReleaseCommitsAsync()
    {
        if (string.IsNullOrWhiteSpace(SelectedRepoPath) ||
            string.IsNullOrWhiteSpace(SourceBranch) ||
            string.IsNullOrWhiteSpace(TargetBranch)) return;

        IsLoading = true;
        StatusMessage = string.Empty;
        try
        {
            var result = await _git.GetUnmergedCommitsAsync(SelectedRepoPath, TargetBranch, SourceBranch);
            if (!result.Success)
            {
                StatusMessage = result.Error!;
                return;
            }

            var vms = result.Data!.Select(c => new ReleaseCommitViewModel
            {
                Sha = c.Sha,
                Message = c.Message,
                Author = c.Author,
                CommittedUtc = c.CommittedUtc,
                IsSelected = true
            }).ToList();

            ReleaseCommits = new ObservableCollection<ReleaseCommitViewModel>(vms);
            HasReleaseCommits = vms.Count > 0;
            ExecutionLog = string.Empty;

            if (vms.Count == 0)
                StatusMessage = $"No unmerged commits from '{SourceBranch}' into '{TargetBranch}'.";
        }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private void SelectAllCommits()
    {
        foreach (var c in ReleaseCommits) c.IsSelected = true;
    }

    [RelayCommand]
    private void DeselectAllCommits()
    {
        foreach (var c in ReleaseCommits) c.IsSelected = false;
    }

    [RelayCommand]
    private async Task ExecuteCherryPickPlanAsync()
    {
        var selected = ReleaseCommits.Where(c => c.IsSelected).ToList();
        if (selected.Count == 0) return;

        // Aegis approval gate
        var steps = selected
            .AsEnumerable()
            .Reverse()
            .Select(c => $"Cherry-pick {c.ShortSha}: {c.Message[..Math.Min(60, c.Message.Length)]}")
            .ToList<string>();
        steps.Add($"Target branch: {TargetBranch}");

        var warning = AheadBy > 0
            ? $"Current branch has {AheadBy} unpushed commit(s). Consider pushing before cherry-picking."
            : null;

        var approved = await _aegis.RequestApprovalAsync("Release Cherry-pick Plan", steps, warning);
        if (!approved) return;

        IsExecutingPlan = true;
        ExecutionLog = string.Empty;
        var log = new System.Text.StringBuilder();

        try
        {
            // Checkout target branch first
            var checkout = await _git.CheckoutBranchAsync(SelectedRepoPath, TargetBranch);
            if (!checkout.Success)
            {
                ExecutionLog = $"Failed to checkout '{TargetBranch}': {checkout.Error}";
                return;
            }
            log.AppendLine($"Checked out '{TargetBranch}'.");

            // Cherry-pick in reverse order (oldest first)
            foreach (var commit in Enumerable.Reverse(selected))
            {
                log.AppendLine($"Cherry-picking {commit.ShortSha}: {commit.Message[..Math.Min(60, commit.Message.Length)]}…");
                ExecutionLog = log.ToString();

                var pick = await _git.CherryPickAsync(SelectedRepoPath, commit.Sha);
                if (pick.Success)
                {
                    commit.CherryPickStatus = "Picked";
                    log.AppendLine($"  ✓ Picked.");
                }
                else
                {
                    commit.CherryPickStatus = "Conflict";
                    log.AppendLine($"  ✗ Conflict: {pick.Error}");
                    log.AppendLine("  Stopping — resolve conflicts and resume manually.");
                    ExecutionLog = log.ToString();
                    StatusMessage = "Cherry-pick stopped at conflict. Resolve, then continue manually.";
                    return;
                }
                ExecutionLog = log.ToString();
            }

            // Mark remaining unselected as skipped
            foreach (var c in ReleaseCommits.Where(c => !c.IsSelected))
                c.CherryPickStatus = "Skipped";

            log.AppendLine($"\nDone. {selected.Count} commit(s) applied to '{TargetBranch}'.");
            ExecutionLog = log.ToString();
            StatusMessage = $"Cherry-pick plan complete — {selected.Count} commit(s) applied.";
            await RefreshStatusAsync();
        }
        finally { IsExecutingPlan = false; }
    }
}
