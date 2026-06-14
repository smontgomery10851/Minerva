using System.IO;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;

namespace Minerva.App.Services;

public sealed record RepoBriefing
{
    public string RepoName { get; init; } = string.Empty;
    public string RepoPath { get; init; } = string.Empty;
    public string CurrentBranch { get; init; } = string.Empty;
    public bool IsDirty { get; init; }
    public string? LastCommitMessage { get; init; }
    public string? LastCommitAge { get; init; }
    public string? LastAuthor { get; init; }
}

public sealed record ReorientationData
{
    public IReadOnlyList<RepoBriefing> Repos { get; init; } = [];
    public string LastSessionLabel { get; init; } = string.Empty;
}

public sealed class ReorientationService
{
    private readonly IGitService _git;
    private readonly AppSettings _settings;
    private readonly string _sessionFile;

    public ReorientationService(IGitService git, AppSettings settings)
    {
        _git = git;
        _settings = settings;
        _sessionFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Minerva", "last-session.txt");
    }

    public async Task<ReorientationData> CollectAsync()
    {
        var lastLabel = ReadLastSessionLabel();
        RecordSession();

        var paths = _settings.Git.WatchedRepoPaths;
        if (paths.Count == 0)
            return new ReorientationData { LastSessionLabel = lastLabel };

        var briefings = await Task.WhenAll(paths.Select(BriefRepoAsync));

        return new ReorientationData
        {
            Repos = briefings,
            LastSessionLabel = lastLabel
        };
    }

    private async Task<RepoBriefing> BriefRepoAsync(string path)
    {
        var name = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        string branch = string.Empty;
        bool dirty = false;
        string? lastMsg = null, lastAge = null, lastAuthor = null;

        try
        {
            var statusResult = await _git.GetStatusAsync(path);
            if (statusResult.Success)
            {
                branch = statusResult.Data!.CurrentBranch;
                dirty = statusResult.Data.IsDirty;
            }

            var logResult = await _git.GetLogAsync(path, count: 1);
            if (logResult.Success && logResult.Data!.Count > 0)
            {
                var c = logResult.Data[0];
                lastMsg = c.Message;
                lastAuthor = c.Author;
                var ago = DateTime.UtcNow - c.CommittedUtc;
                lastAge = ago.TotalDays >= 1 ? $"{(int)ago.TotalDays}d ago"
                        : ago.TotalHours >= 1 ? $"{(int)ago.TotalHours}h ago"
                        : $"{(int)ago.TotalMinutes}m ago";
            }
        }
        catch { /* non-fatal — show what we have */ }

        return new RepoBriefing
        {
            RepoName = name,
            RepoPath = path,
            CurrentBranch = branch,
            IsDirty = dirty,
            LastCommitMessage = lastMsg,
            LastCommitAge = lastAge,
            LastAuthor = lastAuthor
        };
    }

    private string ReadLastSessionLabel()
    {
        try
        {
            if (!File.Exists(_sessionFile)) return string.Empty;
            var text = File.ReadAllText(_sessionFile).Trim();
            if (!DateTime.TryParse(text, out var dt)) return string.Empty;
            var ago = DateTime.UtcNow - dt.ToUniversalTime();
            return ago.TotalDays >= 1 ? $"{(int)ago.TotalDays}d ago"
                 : ago.TotalHours >= 1 ? $"{(int)ago.TotalHours}h ago"
                 : ago.TotalMinutes >= 1 ? $"{(int)ago.TotalMinutes}m ago"
                 : "just now";
        }
        catch { return string.Empty; }
    }

    private void RecordSession()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_sessionFile)!);
            File.WriteAllText(_sessionFile, DateTime.UtcNow.ToString("O"));
        }
        catch { /* non-fatal */ }
    }
}
