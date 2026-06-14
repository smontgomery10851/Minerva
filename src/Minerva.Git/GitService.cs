using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Git;

public class GitService : IGitService
{
    private readonly GitCommandRunner _runner;
    private readonly ILogger<GitService> _logger;

    public GitService(GitCommandRunner runner, ILogger<GitService> logger)
    {
        _runner = runner;
        _logger = logger;
    }

    public async Task<OperationResult<GitStatusDto>> GetStatusAsync(string repoPath)
    {
        if (!Directory.Exists(repoPath))
            return OperationResult<GitStatusDto>.Fail($"Path does not exist: {repoPath}");

        var (branchOut, _, branchExit) = await _runner.RunAsync(repoPath, "rev-parse --abbrev-ref HEAD");
        if (branchExit != 0)
            return OperationResult<GitStatusDto>.Fail("Not a git repository.");

        var branch = branchOut.Trim();
        var isDetached = branch == "HEAD";

        var (statusOut, _, _) = await _runner.RunAsync(repoPath, "status --porcelain=v1 -u");
        var (aheadBehindOut, _, _) = await _runner.RunAsync(
            repoPath, $"rev-list --left-right --count origin/{branch}...HEAD");

        var dto = new GitStatusDto
        {
            RepositoryPath = repoPath,
            CurrentBranch = branch,
            IsDetachedHead = isDetached
        };

        foreach (var line in statusOut.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (line.Length < 3) continue;
            var xy = line[..2];
            var file = line[3..].Trim();

            if (xy == "??")
                dto.UntrackedFiles.Add(file);
            else if (xy[0] != ' ')
            {
                dto.StagedFiles.Add(file);
                dto.HasStagedChanges = true;
            }
            else
                dto.ModifiedFiles.Add(file);

            if (xy[1] == 'U' || xy[0] == 'U' || xy == "DD" || xy == "AA")
                dto.ConflictedFiles.Add(file);
        }

        dto.IsDirty = dto.StagedFiles.Count > 0 || dto.ModifiedFiles.Count > 0;

        if (!string.IsNullOrWhiteSpace(aheadBehindOut))
        {
            var parts = aheadBehindOut.Trim().Split('\t');
            if (parts.Length == 2)
            {
                dto.BehindBy = int.TryParse(parts[0], out var b) ? b : 0;
                dto.AheadBy = int.TryParse(parts[1], out var a) ? a : 0;
            }
        }

        return OperationResult<GitStatusDto>.Ok(dto);
    }

    public async Task<OperationResult> CheckoutBranchAsync(string repoPath, string branchName)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"checkout {branchName}");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult> CreateBranchAsync(string repoPath, string branchName, string? baseBranch = null)
    {
        var args = baseBranch is not null
            ? $"checkout -b {branchName} {baseBranch}"
            : $"checkout -b {branchName}";

        var (_, err, exit) = await _runner.RunAsync(repoPath, args);
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult<ConflictDetail>> GetConflictDetailAsync(string repoPath, string filePath)
    {
        var (statusOut, _, _) = await _runner.RunAsync(repoPath, $"status --porcelain=v1 -- \"{filePath}\"");
        var xy = statusOut.Length >= 2 ? statusOut.TrimStart()[..2] : "UU";
        var conflictType = xy switch
        {
            "AA" => ConflictType.BothAdded,
            "DD" => ConflictType.BothDeleted,
            "UD" or "DU" => ConflictType.DeleteModify,
            _ => ConflictType.Modified
        };

        var (baseOut, _, _) = await _runner.RunAsync(repoPath, $"show \":1:{filePath}\"");
        var (oursOut, _, _) = await _runner.RunAsync(repoPath, $"show \":2:{filePath}\"");
        var (theirsOut, _, _) = await _runner.RunAsync(repoPath, $"show \":3:{filePath}\"");

        return OperationResult<ConflictDetail>.Ok(new ConflictDetail
        {
            FilePath = filePath,
            BaseContent = baseOut,
            OurContent = oursOut,
            TheirContent = theirsOut,
            ConflictType = conflictType
        });
    }

    public async Task<OperationResult> StageFileAsync(string repoPath, string filePath)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"add \"{filePath}\"");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult> CheckoutOursAsync(string repoPath, string filePath)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"checkout --ours \"{filePath}\"");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult> CheckoutTheirsAsync(string repoPath, string filePath)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"checkout --theirs \"{filePath}\"");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult<IReadOnlyList<string>>> GetConflictedFilesAsync(string repoPath)
    {
        var (output, _, _) = await _runner.RunAsync(repoPath, "diff --name-only --diff-filter=U");
        var files = output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                          .Select(l => l.Trim())
                          .Where(l => l.Length > 0)
                          .ToList();
        return OperationResult<IReadOnlyList<string>>.Ok(files);
    }

    public async Task<OperationResult> MergeFromBaseAsync(string repoPath, string baseBranch)
    {
        _logger.LogInformation("Fetching origin/{Base} in {Path}", baseBranch, repoPath);
        await _runner.RunAsync(repoPath, $"fetch origin {baseBranch}");

        var (out2, err2, exit2) = await _runner.RunAsync(
            repoPath, $"merge origin/{baseBranch} --no-ff --no-edit");

        return exit2 == 0
            ? OperationResult.Ok(out2.Trim())
            : OperationResult.Fail(err2.Trim());
    }

    public async Task<OperationResult<IReadOnlyList<GitStash>>> GetStashesAsync(string repoPath)
    {
        var (output, _, _) = await _runner.RunAsync(repoPath, "stash list --format=%gd|%gs|%ci");
        var stashes = new List<GitStash>();
        var idx = 0;
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('|');
            stashes.Add(new GitStash
            {
                Index = idx++,
                Name = parts.Length > 0 ? parts[0].Trim() : $"stash@{{{idx - 1}}}",
                ShortDescription = parts.Length > 1 ? parts[1].Trim() : string.Empty,
                StashedUtc = parts.Length > 2 && DateTime.TryParse(parts[2], out var dt) ? dt.ToUniversalTime() : DateTime.UtcNow
            });
        }
        return OperationResult<IReadOnlyList<GitStash>>.Ok(stashes);
    }

    public async Task<OperationResult> StashAsync(string repoPath, string name)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"stash push -m \"{name}\"");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult> StashApplyAsync(string repoPath, int stashIndex, bool drop = true)
    {
        var cmd = drop ? $"stash pop stash@{{{stashIndex}}}" : $"stash apply stash@{{{stashIndex}}}";
        var (_, err, exit) = await _runner.RunAsync(repoPath, cmd);
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult<IReadOnlyList<string>>> GetLocalBranchesAsync(string repoPath)
    {
        var (output, _, _) = await _runner.RunAsync(repoPath, "branch --format=%(refname:short)");
        var branches = output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                             .Select(b => b.Trim())
                             .Where(b => b.Length > 0)
                             .ToList();
        return OperationResult<IReadOnlyList<string>>.Ok(branches);
    }

    public async Task<OperationResult> DeleteBranchAsync(string repoPath, string branchName)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"branch -d {branchName}");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult> FetchAsync(string repoPath)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, "fetch --prune");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult<string>> CreatePullRequestAsync(
        string repoPath, string title, string body, string baseBranch)
    {
        var safeTitle = title.Replace("\"", "\\\"");
        var safeBody = body.Replace("\"", "\\\"");
        var (output, err, exit) = await _runner.RunGhAsync(
            repoPath,
            $"pr create --title \"{safeTitle}\" --body \"{safeBody}\" --base \"{baseBranch}\"");

        if (exit != 0)
        {
            _logger.LogError("gh pr create failed: {Error}", err);
            return OperationResult<string>.Fail(err.Trim());
        }

        var url = output.Trim().Split('\n', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? string.Empty;
        return OperationResult<string>.Ok(url);
    }

    public async Task<OperationResult<IReadOnlyList<CommitSummary>>> GetLogAsync(
        string repoPath, int count = 20, string? author = null)
    {
        var args = $"log --format=%H|%s|%an|%ae|%cI -{count}";
        if (author is not null) args += $" --author={author}";

        var (output, _, _) = await _runner.RunAsync(repoPath, args);
        var commits = new List<CommitSummary>();

        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('|', 5);
            if (parts.Length < 5) continue;
            commits.Add(new CommitSummary
            {
                Sha = parts[0].Trim(),
                Message = parts[1].Trim(),
                Author = parts[2].Trim(),
                AuthorEmail = parts[3].Trim(),
                CommittedUtc = DateTime.TryParse(parts[4].Trim(), out var dt)
                    ? dt.ToUniversalTime() : DateTime.UtcNow
            });
        }

        return OperationResult<IReadOnlyList<CommitSummary>>.Ok(commits);
    }

    public async Task<OperationResult> CherryPickAsync(string repoPath, string commitSha)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"cherry-pick {commitSha}");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult> PushAsync(string repoPath, string branchName)
    {
        var (_, err, exit) = await _runner.RunAsync(
            repoPath, $"push origin {branchName} --set-upstream");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult> MoveFileAsync(string repoPath, string oldPath, string newPath)
    {
        var (_, err, exit) = await _runner.RunAsync(
            repoPath, $"mv \"{oldPath}\" \"{newPath}\"");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult<bool>> IsDirtyAsync(string repoPath)
    {
        var result = await GetStatusAsync(repoPath);
        if (!result.Success) return OperationResult<bool>.Fail(result.Error!);
        return OperationResult<bool>.Ok(result.Data!.IsDirty);
    }

    public string DetectProvider(string remoteUrl)
    {
        var url = remoteUrl.ToLowerInvariant();
        if (url.Contains("github.com")) return "GitHub";
        if (url.Contains("dev.azure.com") || url.Contains("visualstudio.com")) return "AzureDevOps";
        return "Unknown";
    }

    public async Task<OperationResult<IReadOnlyList<BranchInfo>>> GetBranchInfoAsync(
        string repoPath, string? mainBranch = null, int staleDays = 14)
    {
        if (!Directory.Exists(repoPath))
            return OperationResult<IReadOnlyList<BranchInfo>>.Fail($"Path does not exist: {repoPath}");

        var currentBranchResult = await _runner.RunAsync(repoPath, "rev-parse --abbrev-ref HEAD");
        var currentBranch = currentBranchResult.Item1.Trim();

        var main = mainBranch ?? "main";

        // All local branches with last commit date + author
        var (refOut, _, _) = await _runner.RunAsync(repoPath,
            "for-each-ref refs/heads --format=%(refname:short)|%(committerdate:iso8601-strict)|%(authorname)");

        // Branches merged into main
        var (mergedOut, _, mergedExit) = await _runner.RunAsync(repoPath,
            $"branch --merged {main} --format=%(refname:short)");
        var mergedSet = mergedExit == 0
            ? mergedOut.Split('\n', StringSplitOptions.RemoveEmptyEntries)
                       .Select(b => b.Trim())
                       .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>();

        var cutoff = DateTime.UtcNow.AddDays(-staleDays);
        var branches = new List<BranchInfo>();

        foreach (var line in refOut.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('|');
            if (parts.Length < 1) continue;

            var name = parts[0].Trim();
            DateTime? lastDate = null;
            if (parts.Length >= 2 && DateTime.TryParse(parts[1].Trim(), out var d))
                lastDate = d.ToUniversalTime();
            var author = parts.Length >= 3 ? parts[2].Trim() : null;

            var isMerged = mergedSet.Contains(name) && name != main && name != "master";
            var isStale = lastDate.HasValue && lastDate.Value < cutoff;
            var ageDays = lastDate.HasValue ? (int)(DateTime.UtcNow - lastDate.Value).TotalDays : (int?)null;

            branches.Add(new Core.DTOs.BranchInfo
            {
                Name = name,
                LastCommitDate = lastDate,
                LastAuthor = author,
                IsMerged = isMerged,
                IsStale = isStale,
                IsCurrent = name == currentBranch,
                StaleDays = ageDays
            });
        }

        return OperationResult<IReadOnlyList<BranchInfo>>.Ok(branches);
    }

    public async Task<OperationResult<IReadOnlyList<CommitSummary>>> GetUnmergedCommitsAsync(
        string repoPath, string targetBranch, string sourceBranch)
    {
        if (!Directory.Exists(repoPath))
            return OperationResult<IReadOnlyList<CommitSummary>>.Fail($"Path does not exist: {repoPath}");

        var (output, errOut, exit) = await _runner.RunAsync(repoPath,
            $"log {targetBranch}..{sourceBranch} --format=%H|%s|%an|%ae|%cI");

        if (exit != 0)
            return OperationResult<IReadOnlyList<CommitSummary>>.Fail(errOut.Trim());

        var commits = new List<CommitSummary>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split('|', 5);
            if (parts.Length < 5) continue;

            if (!DateTime.TryParse(parts[4].Trim(), out var date))
                date = DateTime.UtcNow;

            commits.Add(new CommitSummary
            {
                Sha = parts[0].Trim(),
                Message = parts[1].Trim(),
                Author = parts[2].Trim(),
                AuthorEmail = parts[3].Trim(),
                CommittedUtc = date.ToUniversalTime()
            });
        }

        return OperationResult<IReadOnlyList<CommitSummary>>.Ok(commits);
    }

    public async Task<OperationResult> CommitAsync(string repoPath, string message)
    {
        if (!Directory.Exists(repoPath))
            return OperationResult.Fail($"Path does not exist: {repoPath}");

        // Write message to a temp file to avoid shell quoting issues
        var msgFile = Path.Combine(Path.GetTempPath(), $"minerva_commit_{Guid.NewGuid():N}.txt");
        try
        {
            await File.WriteAllTextAsync(msgFile, message);
            var (_, err, exit) = await _runner.RunAsync(repoPath, $"commit -F \"{msgFile}\"");
            return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
        }
        finally
        {
            File.Delete(msgFile);
        }
    }

    public async Task<OperationResult<string>> GetStagedDiffAsync(string repoPath)
    {
        if (!Directory.Exists(repoPath))
            return OperationResult<string>.Fail($"Path does not exist: {repoPath}");

        var (output, err, exit) = await _runner.RunAsync(repoPath, "diff --cached --unified=3");
        if (exit != 0)
            return OperationResult<string>.Fail(err.Trim());

        return OperationResult<string>.Ok(output);
    }

    public async Task<OperationResult> StashDropAsync(string repoPath, int stashIndex)
    {
        var (_, err, exit) = await _runner.RunAsync(repoPath, $"stash drop stash@{{{stashIndex}}}");
        return exit == 0 ? OperationResult.Ok() : OperationResult.Fail(err.Trim());
    }

    public async Task<OperationResult<string>> PruneRemotesAsync(string repoPath)
    {
        if (!Directory.Exists(repoPath))
            return OperationResult<string>.Fail($"Path does not exist: {repoPath}");

        var (output, err, exit) = await _runner.RunAsync(repoPath, "remote prune origin");
        if (exit != 0) return OperationResult<string>.Fail(err.Trim());
        return OperationResult<string>.Ok(output.Trim());
    }
}
