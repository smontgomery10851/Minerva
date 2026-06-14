using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.ViewModels;

public partial class ConflictFileViewModel : ObservableObject
{
    public string FilePath { get; init; } = string.Empty;
    public string FileName => Path.GetFileName(FilePath);
    public string FileDirectory => Path.GetDirectoryName(FilePath) ?? string.Empty;

    [ObservableProperty] private ConflictType _conflictType;
    [ObservableProperty] private ConflictResolutionStatus _status = ConflictResolutionStatus.Pending;

    public string ConflictTypeLabel => ConflictType switch
    {
        ConflictType.BothAdded => "Both Added",
        ConflictType.BothDeleted => "Both Deleted",
        ConflictType.DeleteModify => "Delete/Modify",
        _ => "Modified"
    };

    public string StatusColor => Status switch
    {
        ConflictResolutionStatus.Resolved => "#2ECC71",
        ConflictResolutionStatus.InProgress => "#00B4D8",
        ConflictResolutionStatus.Deferred => "#F59E0B",
        _ => "#E74C3C"
    };

    public string StatusIcon => Status switch
    {
        ConflictResolutionStatus.Resolved => "✓",
        ConflictResolutionStatus.InProgress => "◎",
        ConflictResolutionStatus.Deferred => "⏸",
        _ => "!"
    };
}

public partial class ConflictsViewModel : ViewModelBase
{
    private readonly IGitService _gitService;
    private readonly IMensService _mens;
    private readonly AppSettings _settings;

    private ConflictDetail? _currentDetail;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isAiLoading;
    [ObservableProperty] private string _repoPath = string.Empty;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private ConflictFileViewModel? _selectedFile;
    [ObservableProperty] private string _ourContent = string.Empty;
    [ObservableProperty] private string _baseContent = string.Empty;
    [ObservableProperty] private string _theirContent = string.Empty;
    [ObservableProperty] private string _aiSuggestion = string.Empty;
    [ObservableProperty] private bool _showAiPanel;
    [ObservableProperty] private bool _isMensConfigured;
    [ObservableProperty] private bool _hasConflicts;

    public ObservableCollection<ConflictFileViewModel> ConflictFiles { get; } = [];

    public IRelayCommand ScanCommand { get; }
    public IRelayCommand<ConflictFileViewModel> SelectFileCommand { get; }
    public IRelayCommand MarkResolvedCommand { get; }
    public IRelayCommand UseOursCommand { get; }
    public IRelayCommand UseTheirsCommand { get; }
    public IRelayCommand AskMensCommand { get; }
    public IRelayCommand DeferCommand { get; }

    public ConflictsViewModel(IGitService gitService, IMensService mens, AppSettings settings)
    {
        _gitService = gitService;
        _mens = mens;
        _settings = settings;
        _isMensConfigured = mens.IsConfigured;
        _repoPath = settings.Git.WatchedRepoPaths.FirstOrDefault() ?? string.Empty;

        ScanCommand = new AsyncRelayCommand(ScanAsync);
        SelectFileCommand = new AsyncRelayCommand<ConflictFileViewModel>(SelectFileAsync);
        MarkResolvedCommand = new AsyncRelayCommand(MarkResolvedAsync);
        UseOursCommand = new AsyncRelayCommand(UseOursAsync);
        UseTheirsCommand = new AsyncRelayCommand(UseTheirsAsync);
        AskMensCommand = new AsyncRelayCommand(AskMensAsync);
        DeferCommand = new RelayCommand(DeferFile);
    }

    public override async Task OnNavigatedToAsync()
    {
        if (!string.IsNullOrWhiteSpace(RepoPath) && ConflictFiles.Count == 0)
            await ScanAsync();
    }

    private async Task ScanAsync()
    {
        if (string.IsNullOrWhiteSpace(RepoPath))
        {
            StatusMessage = "Enter a repository path first.";
            return;
        }

        IsLoading = true;
        StatusMessage = "Scanning for conflicts…";
        ConflictFiles.Clear();
        SelectedFile = null;
        OurContent = BaseContent = TheirContent = AiSuggestion = string.Empty;
        ShowAiPanel = false;
        HasConflicts = false;

        try
        {
            var result = await _gitService.GetConflictedFilesAsync(RepoPath);
            if (!result.Success)
            {
                StatusMessage = result.Error!;
                return;
            }

            foreach (var filePath in result.Data!)
                ConflictFiles.Add(new ConflictFileViewModel { FilePath = filePath });

            HasConflicts = ConflictFiles.Count > 0;

            if (ConflictFiles.Count == 0)
            {
                StatusMessage = "No conflicts detected. Working tree is clean.";
                return;
            }

            StatusMessage = $"{ConflictFiles.Count} conflicted file{(ConflictFiles.Count == 1 ? "" : "s")} — select one to inspect";
            await SelectFileAsync(ConflictFiles[0]);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task SelectFileAsync(ConflictFileViewModel? file)
    {
        if (file is null) return;
        SelectedFile = file;
        if (file.Status == ConflictResolutionStatus.Pending)
            file.Status = ConflictResolutionStatus.InProgress;

        OurContent = BaseContent = TheirContent = AiSuggestion = string.Empty;
        ShowAiPanel = false;
        _currentDetail = null;

        var result = await _gitService.GetConflictDetailAsync(RepoPath, file.FilePath);
        if (!result.Success)
        {
            StatusMessage = $"Could not load diff: {result.Error}";
            return;
        }

        var detail = result.Data!;
        _currentDetail = detail;
        file.ConflictType = detail.ConflictType;

        const int maxChars = 15_000;
        OurContent = Truncate(detail.OurContent, maxChars);
        BaseContent = Truncate(detail.BaseContent, maxChars);
        TheirContent = Truncate(detail.TheirContent, maxChars);

        StatusMessage = $"{file.FileName} — {file.ConflictTypeLabel}";
    }

    private async Task MarkResolvedAsync()
    {
        if (SelectedFile is null) return;
        var result = await _gitService.StageFileAsync(RepoPath, SelectedFile.FilePath);
        if (result.Success)
        {
            SelectedFile.Status = ConflictResolutionStatus.Resolved;
            StatusMessage = $"Staged '{SelectedFile.FileName}' as resolved.";
            MoveToNextUnresolved();
        }
        else
        {
            StatusMessage = $"Stage failed: {result.Error}";
        }
    }

    private async Task UseOursAsync()
    {
        if (SelectedFile is null) return;
        var checkout = await _gitService.CheckoutOursAsync(RepoPath, SelectedFile.FilePath);
        if (!checkout.Success) { StatusMessage = $"Checkout --ours failed: {checkout.Error}"; return; }

        var stage = await _gitService.StageFileAsync(RepoPath, SelectedFile.FilePath);
        if (stage.Success)
        {
            SelectedFile.Status = ConflictResolutionStatus.Resolved;
            StatusMessage = $"Used our version of '{SelectedFile.FileName}' and staged.";
            MoveToNextUnresolved();
        }
        else
        {
            StatusMessage = $"Stage failed: {stage.Error}";
        }
    }

    private async Task UseTheirsAsync()
    {
        if (SelectedFile is null) return;
        var checkout = await _gitService.CheckoutTheirsAsync(RepoPath, SelectedFile.FilePath);
        if (!checkout.Success) { StatusMessage = $"Checkout --theirs failed: {checkout.Error}"; return; }

        var stage = await _gitService.StageFileAsync(RepoPath, SelectedFile.FilePath);
        if (stage.Success)
        {
            SelectedFile.Status = ConflictResolutionStatus.Resolved;
            StatusMessage = $"Used their version of '{SelectedFile.FileName}' and staged.";
            MoveToNextUnresolved();
        }
        else
        {
            StatusMessage = $"Stage failed: {stage.Error}";
        }
    }

    private async Task AskMensAsync()
    {
        if (SelectedFile is null || _currentDetail is null) return;

        IsAiLoading = true;
        ShowAiPanel = true;
        AiSuggestion = "Consulting Mens…";

        try
        {
            var conflictFile = new ConflictFile
            {
                FilePath = _currentDetail.FilePath,
                OurContent = _currentDetail.OurContent,
                TheirContent = _currentDetail.TheirContent,
                BaseContent = _currentDetail.BaseContent,
                Status = SelectedFile.Status
            };

            var result = await _mens.ExplainConflictAsync(conflictFile);
            AiSuggestion = result.Success ? result.Data! : $"Mens could not help: {result.Error}";
        }
        finally
        {
            IsAiLoading = false;
        }
    }

    private void DeferFile()
    {
        if (SelectedFile is null) return;
        SelectedFile.Status = ConflictResolutionStatus.Deferred;
        StatusMessage = $"Deferred '{SelectedFile.FileName}'.";
        MoveToNextUnresolved();
    }

    private void MoveToNextUnresolved()
    {
        var next = ConflictFiles.FirstOrDefault(
            f => f.Status is ConflictResolutionStatus.Pending or ConflictResolutionStatus.InProgress);
        if (next is not null)
            _ = SelectFileAsync(next);
    }

    private static string Truncate(string content, int maxChars)
    {
        if (content.Length <= maxChars) return content;
        return content[..maxChars] + $"\n\n… [content truncated at {maxChars:N0} chars]";
    }
}
