using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.ViewModels;

public partial class AcItemViewModel : ObservableObject
{
    public int Id { get; init; }
    public string ClickUpTaskId { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    [ObservableProperty] private AcStatus _status;
    [ObservableProperty] private bool _isExpanded;

    public string StatusLabel => Status.ToString();
    public string StatusColor => Status switch
    {
        AcStatus.Implemented => "#2ECC71",
        AcStatus.InProgress => "#00B4D8",
        AcStatus.Blocked => "#E74C3C",
        _ => "#4B5563"
    };
}

public partial class CommentItemViewModel : ObservableObject
{
    public string ExternalId { get; init; } = string.Empty;
    public string AuthorName { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public DateTime PostedUtc { get; init; }
    public bool IsUnread { get; init; }

    public string AgeLabel
    {
        get
        {
            var age = DateTime.UtcNow - PostedUtc;
            if (age.TotalDays >= 1) return $"{(int)age.TotalDays}d ago";
            if (age.TotalHours >= 1) return $"{(int)age.TotalHours}h ago";
            return $"{(int)age.TotalMinutes}m ago";
        }
    }
}

public partial class ActivityItemViewModel : ObservableObject
{
    public string FieldChanged { get; init; } = string.Empty;
    public string? OldValue { get; init; }
    public string? NewValue { get; init; }
    public string ChangedByName { get; init; } = string.Empty;
    public DateTime ChangedUtc { get; init; }
    public bool IsUnread { get; init; }

    public string Summary => string.IsNullOrWhiteSpace(OldValue)
        ? $"{ChangedByName} set {FieldChanged} to {NewValue}"
        : $"{ChangedByName} changed {FieldChanged}: {OldValue} → {NewValue}";
}

public partial class TaskItemViewModel : ObservableObject
{
    public string ExternalId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? Priority { get; init; }
    public string? ListName { get; init; }
    public DateTime? DueDate { get; init; }
    public string? Url { get; init; }
    public bool HasUnreadActivity { get; init; }
    public int AcCount { get; init; }
    public int AcDoneCount { get; init; }

    public string StatusColor => Status.ToLowerInvariant() switch
    {
        "in progress" or "in review" => "#00B4D8",
        "complete" or "done" or "closed" => "#2ECC71",
        "blocked" => "#E74C3C",
        "open" or "to do" => "#4B5563",
        _ => "#8B9CB6"
    };

    public string PriorityEmoji => Priority?.ToLowerInvariant() switch
    {
        "urgent" => "🔴",
        "high" => "🟠",
        "normal" => "🟡",
        "low" => "⚪",
        _ => ""
    };

    public string AcProgress => AcCount > 0 ? $"{AcDoneCount}/{AcCount} AC" : string.Empty;

    public string DueDateLabel
    {
        get
        {
            if (DueDate is null) return string.Empty;
            var remaining = DueDate.Value - DateTime.UtcNow;
            if (remaining.TotalDays < 0) return $"Overdue {(int)-remaining.TotalDays}d";
            if (remaining.TotalDays < 1) return "Due today";
            return $"Due in {(int)remaining.TotalDays}d";
        }
    }

    public bool IsOverdue => DueDate.HasValue && DueDate.Value < DateTime.UtcNow;
}

public partial class WorkCenterViewModel : ViewModelBase
{
    private readonly IClickUpService _clickUp;
    private readonly IPullRequestStore _prStore;

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private bool _isLoadingDetail;
    [ObservableProperty] private bool _isClickUpConfigured;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _newCommentText = string.Empty;
    [ObservableProperty] private int _selectedTab; // 0=AC 1=Comments 2=Activity 3=PRs

    [ObservableProperty] private TaskItemViewModel? _selectedTask;
    [ObservableProperty] private string _selectedTaskDescription = string.Empty;
    [ObservableProperty] private string _selectedAcFilter = "All";

    public ObservableCollection<TaskItemViewModel> Tasks { get; } = [];
    public ObservableCollection<AcItemViewModel> AcceptanceCriteria { get; } = [];
    public ObservableCollection<CommentItemViewModel> Comments { get; } = [];
    public ObservableCollection<ActivityItemViewModel> Activity { get; } = [];
    public ObservableCollection<PrItemViewModel> LinkedPrs { get; } = [];

    public IRelayCommand RefreshCommand { get; }
    public IRelayCommand<TaskItemViewModel> SelectTaskCommand { get; }
    public IRelayCommand<AcItemViewModel> CycleAcStatusCommand { get; }
    public IRelayCommand PostCommentCommand { get; }
    public IRelayCommand<TaskItemViewModel> OpenInBrowserCommand { get; }

    public WorkCenterViewModel(IClickUpService clickUp, IPullRequestStore prStore)
    {
        _clickUp = clickUp;
        _prStore = prStore;
        IsClickUpConfigured = clickUp.IsConfigured;

        RefreshCommand = new AsyncRelayCommand(LoadTasksAsync);
        SelectTaskCommand = new AsyncRelayCommand<TaskItemViewModel>(SelectTaskAsync);
        CycleAcStatusCommand = new AsyncRelayCommand<AcItemViewModel>(CycleAcStatusAsync);
        PostCommentCommand = new AsyncRelayCommand(PostCommentAsync);
        OpenInBrowserCommand = new RelayCommand<TaskItemViewModel>(OpenInBrowser);
    }

    public override async Task OnNavigatedToAsync()
    {
        if (Tasks.Count == 0)
            await LoadTasksAsync();
    }

    partial void OnSelectedAcFilterChanged(string value) => RefreshAcView();
    partial void OnSelectedTabChanged(int value) { } // triggers PropertyChanged for XAML binding

    private async Task LoadTasksAsync()
    {
        if (!IsClickUpConfigured)
        {
            StatusMessage = "Configure your ClickUp API token in Settings.";
            return;
        }

        IsLoading = true;
        StatusMessage = "Loading tasks…";
        try
        {
            var result = await _clickUp.GetAssignedTasksAsync();
            if (!result.Success)
            {
                StatusMessage = $"ClickUp error: {result.Error}";
                return;
            }

            Tasks.Clear();
            foreach (var t in result.Data ?? [])
                Tasks.Add(MapTaskItem(t));

            StatusMessage = $"{Tasks.Count} task{(Tasks.Count == 1 ? "" : "s")} assigned";

            if (SelectedTask is null && Tasks.Count > 0)
                await SelectTaskAsync(Tasks[0]);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task SelectTaskAsync(TaskItemViewModel? item)
    {
        if (item is null) return;
        SelectedTask = item;
        SelectedTaskDescription = string.Empty;
        AcceptanceCriteria.Clear();
        Comments.Clear();
        Activity.Clear();
        LinkedPrs.Clear();
        IsLoadingDetail = true;

        try
        {
            // Load full task detail (includes AC custom fields)
            var detailResult = await _clickUp.GetTaskAsync(item.ExternalId);
            if (detailResult.Success && detailResult.Data is { } task)
            {
                SelectedTaskDescription = task.Description ?? string.Empty;
                foreach (var ac in task.AcceptanceCriteria.OrderBy(a => a.SortOrder))
                    AcceptanceCriteria.Add(MapAcItem(ac));
            }

            // Load comments and activity in parallel
            var commentsTask = _clickUp.GetCommentsAsync(item.ExternalId);
            var activityTask = _clickUp.GetActivityAsync(item.ExternalId);
            var linkedPrsTask = _prStore.GetByTicketIdAsync(item.ExternalId);

            await Task.WhenAll(commentsTask, activityTask, linkedPrsTask);

            if (commentsTask.Result.Success)
                foreach (var c in commentsTask.Result.Data ?? [])
                    Comments.Add(MapCommentItem(c));

            if (activityTask.Result.Success)
                foreach (var a in (activityTask.Result.Data ?? []).OrderByDescending(x => x.ChangedUtc))
                    Activity.Add(MapActivityItem(a));

            foreach (var pr in linkedPrsTask.Result)
                LinkedPrs.Add(MapPrItem(pr));
        }
        finally
        {
            IsLoadingDetail = false;
        }
    }

    private async Task CycleAcStatusAsync(AcItemViewModel? ac)
    {
        if (ac is null) return;
        ac.Status = ac.Status switch
        {
            AcStatus.NotStarted => AcStatus.InProgress,
            AcStatus.InProgress => AcStatus.Implemented,
            AcStatus.Implemented => AcStatus.Blocked,
            AcStatus.Blocked => AcStatus.NotStarted,
            _ => AcStatus.NotStarted
        };
        // Post AC status update as a ClickUp comment for auditability
        var statusText = $"AC update: [{ac.Status}] {ac.Text}";
        await _clickUp.PostCommentAsync(ac.ClickUpTaskId, statusText);
    }

    private async Task PostCommentAsync()
    {
        if (SelectedTask is null || string.IsNullOrWhiteSpace(NewCommentText)) return;

        var text = NewCommentText.Trim();
        NewCommentText = string.Empty;

        var result = await _clickUp.PostCommentAsync(SelectedTask.ExternalId, text);
        if (result.Success)
        {
            Comments.Insert(0, new CommentItemViewModel
            {
                ExternalId = Guid.NewGuid().ToString(),
                AuthorName = "You",
                Text = text,
                PostedUtc = DateTime.UtcNow,
                IsUnread = false
            });
        }
        else
        {
            StatusMessage = $"Comment failed: {result.Error}";
        }
    }

    private void RefreshAcView()
    {
        // Filter is applied via XAML binding — no server refresh needed
    }

    private static void OpenInBrowser(TaskItemViewModel? task)
    {
        if (string.IsNullOrWhiteSpace(task?.Url)) return;
        Process.Start(new ProcessStartInfo(task.Url) { UseShellExecute = true });
    }

    private static TaskItemViewModel MapTaskItem(ClickUpTask t) => new()
    {
        ExternalId = t.ExternalId,
        Name = t.Name,
        Status = t.Status,
        Priority = t.Priority,
        ListName = t.ListName,
        DueDate = t.DueDate,
        Url = t.Url,
        HasUnreadActivity = t.HasUnreadActivity,
        AcCount = t.AcceptanceCriteria.Count,
        AcDoneCount = t.AcceptanceCriteria.Count(a => a.Status == AcStatus.Implemented)
    };

    private static AcItemViewModel MapAcItem(AcceptanceCriteria ac) => new()
    {
        Id = ac.Id,
        ClickUpTaskId = ac.ClickUpTaskId,
        Text = ac.Text,
        Status = ac.Status
    };

    private static CommentItemViewModel MapCommentItem(ClickUpComment c) => new()
    {
        ExternalId = c.ExternalId,
        AuthorName = c.AuthorName,
        Text = c.Text,
        PostedUtc = c.PostedUtc,
        IsUnread = c.IsUnread
    };

    private static ActivityItemViewModel MapActivityItem(ClickUpActivity a) => new()
    {
        FieldChanged = a.FieldChanged,
        OldValue = a.OldValue,
        NewValue = a.NewValue,
        ChangedByName = a.ChangedByName,
        ChangedUtc = a.ChangedUtc,
        IsUnread = a.IsUnread
    };

    private static PrItemViewModel MapPrItem(PullRequest pr) => new()
    {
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
