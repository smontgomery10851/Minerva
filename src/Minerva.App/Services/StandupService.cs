using System.Diagnostics;
using System.IO;
using System.Text;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.Services;

public sealed record StandupData
{
    public IReadOnlyList<(string RepoName, CommitSummary Commit)> RecentCommits { get; init; } = [];
    public IReadOnlyList<PullRequest> OpenPrs { get; init; } = [];
    public IReadOnlyList<DeploymentRun> RecentRuns { get; init; } = [];
}

public sealed class StandupService
{
    private readonly AppSettings _settings;
    private readonly IPullRequestStore _prStore;
    private readonly IEnumerable<IDeploymentService> _deploymentServices;

    public StandupService(
        AppSettings settings,
        IPullRequestStore prStore,
        IEnumerable<IDeploymentService> deploymentServices)
    {
        _settings = settings;
        _prStore = prStore;
        _deploymentServices = deploymentServices;
    }

    public async Task<StandupData> CollectAsync()
    {
        var commitTasks = _settings.Git.WatchedRepoPaths
            .Select(path => GetCommitsSinceAsync(path, hours: 24))
            .ToList();

        var prTask = _prStore.GetOpenAsync();

        var deployTask = CollectDeploymentRunsAsync();

        await Task.WhenAll(commitTasks.Cast<Task>().Concat([prTask, deployTask]));

        var commits = commitTasks
            .SelectMany(t => t.Result)
            .OrderByDescending(x => x.Commit.CommittedUtc)
            .ToList();

        return new StandupData
        {
            RecentCommits = commits,
            OpenPrs = await prTask,
            RecentRuns = await deployTask,
        };
    }

    public static string FormatStructured(StandupData data)
    {
        var now = DateTime.Now;
        var sb = new StringBuilder();

        sb.AppendLine("Yesterday:");
        var commits = data.RecentCommits;
        if (commits.Count > 0)
        {
            foreach (var (repo, c) in commits.Take(8))
                sb.AppendLine($"  • {c.Message.Split('\n')[0]}  [{repo}]");
        }
        else
        {
            sb.AppendLine("  • (no commits in the last 24 hours)");
        }

        var openPrs = data.OpenPrs.Take(4).ToList();
        if (openPrs.Count > 0)
        {
            sb.AppendLine($"\nPRs open ({openPrs.Count}):");
            foreach (var pr in openPrs)
                sb.AppendLine($"  • [{pr.Status}] {pr.Title}");
        }

        var failedRuns = data.RecentRuns
            .Where(r => r.Status == Core.DTOs.DeploymentStatus.Failed && r.StartedUtc > now.AddHours(-24))
            .Take(3)
            .ToList();
        if (failedRuns.Count > 0)
        {
            sb.AppendLine($"\nFailed builds ({failedRuns.Count}):");
            foreach (var run in failedRuns)
                sb.AppendLine($"  • {run.PipelineName} on {run.Branch}  [{run.RepoName}]");
        }

        sb.AppendLine("\nToday:");
        sb.AppendLine("  • [edit this section]");

        sb.AppendLine("\nBlockers: None");

        return sb.ToString().TrimEnd();
    }

    private async Task<List<(string RepoName, CommitSummary Commit)>> GetCommitsSinceAsync(
        string repoPath, int hours)
    {
        try
        {
            var psi = new ProcessStartInfo("git",
                $"-C \"{repoPath}\" log --since=\"{hours} hours ago\" --format=\"%H|%s|%an|%aI\" --no-merges")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using var proc = Process.Start(psi)!;
            var output = await proc.StandardOutput.ReadToEndAsync();
            await proc.WaitForExitAsync();

            var repoName = Path.GetFileName(repoPath.TrimEnd('/', '\\'));
            var results = new List<(string RepoName, CommitSummary Commit)>();

            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = line.Split('|', 4);
                if (parts.Length < 4) continue;

                if (!DateTime.TryParse(parts[3].Trim(), out var dt)) continue;

                results.Add((repoName, new CommitSummary
                {
                    Sha = parts[0].Trim(),
                    Message = parts[1].Trim(),
                    Author = parts[2].Trim(),
                    CommittedUtc = dt.ToUniversalTime(),
                }));
            }

            return results;
        }
        catch
        {
            return [];
        }
    }

    private async Task<IReadOnlyList<DeploymentRun>> CollectDeploymentRunsAsync()
    {
        var all = new List<DeploymentRun>();
        foreach (var svc in _deploymentServices.Where(s => s.IsConfigured))
        {
            var result = await svc.GetRecentRunsAsync(20);
            if (result.Success)
                all.AddRange(result.Data!);
        }
        return all;
    }
}
