using System.CommandLine;
using Minerva.Cli.Output;
using Minerva.Core.Interfaces;
using Spectre.Console;

namespace Minerva.Cli.Commands;

public static class GitCommands
{
    public static Command Build(IServiceProvider services)
    {
        var git = new Command("git", "Git workflow commands");

        var repoOption = new Option<string?>(
            "--repo",
            description: "Path to the git repository (defaults to current directory)");

        var jsonOption = new Option<bool>(
            "--json",
            description: "Output as JSON instead of formatted text");

        git.AddGlobalOption(repoOption);
        git.AddGlobalOption(jsonOption);

        git.AddCommand(BuildStatusCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildBranchesCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildLogCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildStashCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildBranchCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildFetchCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildCherryPickCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildMoveFileCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildPushCommand(services, repoOption, jsonOption));
        git.AddCommand(BuildConflictsCommand(services, repoOption, jsonOption));

        return git;
    }

    private static Command BuildStatusCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("status", "Show repository status — branch, modified files, ahead/behind");

        cmd.SetHandler(async (repo, json) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var result = await gitSvc.GetStatusAsync(path);

            if (json)
            {
                Console.WriteLine(OutputEnvelope.Ok(result.Data).ToJson());
                return;
            }

            if (!result.Success)
            {
                CliRenderer.Error(result.Error!);
                return;
            }

            CliRenderer.RenderGitStatus(result.Data!);
        }, repoOption, jsonOption);

        return cmd;
    }

    private static Command BuildBranchesCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("branches", "List local branches");

        cmd.SetHandler(async (repo, json) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;

            var branchesResult = await gitSvc.GetLocalBranchesAsync(path);
            var statusResult = await gitSvc.GetStatusAsync(path);
            var current = statusResult.Data?.CurrentBranch ?? string.Empty;

            if (json)
            {
                Console.WriteLine(OutputEnvelope.Ok(branchesResult.Data).ToJson());
                return;
            }

            if (!branchesResult.Success)
            {
                CliRenderer.Error(branchesResult.Error!);
                return;
            }

            CliRenderer.Header("Local Branches");
            CliRenderer.RenderBranchTable(branchesResult.Data!, current);
        }, repoOption, jsonOption);

        return cmd;
    }

    private static Command BuildStashCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var stash = new Command("stash", "Manage git stashes");

        var listCmd = new Command("list", "List all stashes");
        listCmd.SetHandler(async (repo, json) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var result = await gitSvc.GetStashesAsync(path);

            if (json)
            {
                Console.WriteLine(OutputEnvelope.Ok(result.Data).ToJson());
                return;
            }

            CliRenderer.Header("Stashes");
            CliRenderer.RenderStashTable(result.Data!);
        }, repoOption, jsonOption);

        var nameOpt = new Option<string>("--name", "Name for the stash") { IsRequired = true };
        var pushCmd = new Command("push", "Stash current changes");
        pushCmd.AddOption(nameOpt);
        pushCmd.SetHandler(async (repo, json, name) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var result = await gitSvc.StashAsync(path, name);

            if (json) { Console.WriteLine(OutputEnvelope.Ok().ToJson()); return; }
            if (result.Success) CliRenderer.Success($"Stashed as '{name}'");
            else CliRenderer.Error(result.Error!);
        }, repoOption, jsonOption, nameOpt);

        var indexOpt = new Option<int>("--index", "Stash index to apply") { IsRequired = true };
        var keepOpt = new Option<bool>("--keep", "Apply without dropping from stash list");
        var popCmd = new Command("pop", "Apply a stash (and drop it)");
        popCmd.AddOption(indexOpt);
        popCmd.AddOption(keepOpt);
        popCmd.SetHandler(async (repo, json, index, keep) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var result = await gitSvc.StashApplyAsync(path, index, !keep);

            if (json) { Console.WriteLine(OutputEnvelope.Ok().ToJson()); return; }
            if (result.Success) CliRenderer.Success($"Applied stash@{{{index}}}");
            else CliRenderer.Error(result.Error!);
        }, repoOption, jsonOption, indexOpt, keepOpt);

        stash.AddCommand(listCmd);
        stash.AddCommand(pushCmd);
        stash.AddCommand(popCmd);

        return stash;
    }

    private static Command BuildBranchCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var branch = new Command("branch", "Branch management");

        var nameOpt = new Option<string>("--name", "Branch name") { IsRequired = true };
        var baseOpt = new Option<string?>("--base", "Base branch");

        var createCmd = new Command("create", "Create a new branch");
        createCmd.AddOption(nameOpt);
        createCmd.AddOption(baseOpt);
        createCmd.SetHandler(async (repo, json, name, baseBranch) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;

            await AnsiConsole.Status().StartAsync($"Creating branch [bold]{name}[/]...", async _ =>
            {
                var result = await gitSvc.CreateBranchAsync(path, name, baseBranch);
                if (result.Success) CliRenderer.Success($"Created and checked out '{name}'");
                else CliRenderer.Error(result.Error!);
            });
        }, repoOption, jsonOption, nameOpt, baseOpt);

        var switchNameOpt = new Option<string>("--name", "Branch to switch to") { IsRequired = true };
        var switchCmd = new Command("switch", "Switch to a branch");
        switchCmd.AddOption(switchNameOpt);
        switchCmd.SetHandler(async (repo, json, name) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var result = await gitSvc.CheckoutBranchAsync(path, name);

            if (json) { Console.WriteLine((result.Success ? OutputEnvelope.Ok() : OutputEnvelope.Fail(result.Error!)).ToJson()); return; }
            if (result.Success) CliRenderer.Success($"Switched to '{name}'");
            else CliRenderer.Error(result.Error!);
        }, repoOption, jsonOption, switchNameOpt);

        var delNameOpt = new Option<string>("--name", "Branch to delete") { IsRequired = true };
        var deleteCmd = new Command("delete", "Delete a local branch");
        deleteCmd.AddOption(delNameOpt);
        deleteCmd.SetHandler(async (repo, json, name) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var result = await gitSvc.DeleteBranchAsync(path, name);

            if (json) { Console.WriteLine((result.Success ? OutputEnvelope.Ok() : OutputEnvelope.Fail(result.Error!)).ToJson()); return; }
            if (result.Success) CliRenderer.Success($"Deleted '{name}'");
            else CliRenderer.Error(result.Error!);
        }, repoOption, jsonOption, delNameOpt);

        branch.AddCommand(createCmd);
        branch.AddCommand(switchCmd);
        branch.AddCommand(deleteCmd);

        return branch;
    }

    private static Command BuildFetchCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("fetch", "Fetch and prune from origin");

        cmd.SetHandler(async (repo, json) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;

            await AnsiConsole.Status().StartAsync("Fetching from origin...", async _ =>
            {
                var result = await gitSvc.FetchAsync(path);
                if (result.Success) CliRenderer.Success("Fetch complete");
                else CliRenderer.Error(result.Error!);
            });
        }, repoOption, jsonOption);

        return cmd;
    }

    private static Command BuildLogCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("log", "Show recent commits");
        var countOpt = new Option<int>("--count", () => 20, "Number of commits to show");
        var authorOpt = new Option<string?>("--author", "Filter by author name");

        cmd.AddOption(countOpt);
        cmd.AddOption(authorOpt);

        cmd.SetHandler(async (repo, json, count, author) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var result = await gitSvc.GetLogAsync(path, count, author);

            if (json)
            {
                Console.WriteLine(OutputEnvelope.Ok(result.Data).ToJson());
                return;
            }

            if (!result.Success)
            {
                CliRenderer.Error(result.Error!);
                return;
            }

            CliRenderer.Header($"Recent Commits ({result.Data!.Count})");

            var table = new Table()
                .Border(TableBorder.Rounded)
                .AddColumn("[cyan]SHA[/]")
                .AddColumn("[cyan]Message[/]")
                .AddColumn("[cyan]Author[/]")
                .AddColumn("[cyan]Date[/]");

            foreach (var c in result.Data!)
            {
                table.AddRow(
                    $"[yellow]{c.ShortSha}[/]",
                    Markup.Escape(c.Message.Length > 72 ? c.Message[..72] + "…" : c.Message),
                    Markup.Escape(c.Author),
                    $"[grey]{c.CommittedUtc:yyyy-MM-dd HH:mm}[/]"
                );
            }

            AnsiConsole.Write(table);
        }, repoOption, jsonOption, countOpt, authorOpt);

        return cmd;
    }

    private static Command BuildCherryPickCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("cherry-pick", "Cherry-pick commits onto a target branch");
        var targetOpt = new Option<string>("--target", "Target branch (created if missing)") { IsRequired = true };
        var baseOpt = new Option<string?>("--base", "Base branch to create target from");
        var commitsOpt = new Option<string[]>("--commits", "Commit SHAs to cherry-pick (in order)") { IsRequired = true, AllowMultipleArgumentsPerToken = true };
        var forceDirtyOpt = new Option<bool>("--force-dirty", "Proceed even with uncommitted changes");

        cmd.AddOption(targetOpt);
        cmd.AddOption(baseOpt);
        cmd.AddOption(commitsOpt);
        cmd.AddOption(forceDirtyOpt);

        cmd.SetHandler(async (repo, json, target, baseBranch, commits, forceDirty) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var actionsTaken = new List<string>();

            // Dirty-tree guard
            var dirtyResult = await gitSvc.IsDirtyAsync(path);
            if (dirtyResult.Data && !forceDirty)
            {
                CliRenderer.Warning("Working tree has uncommitted changes.");
                CliRenderer.Dim("Use --force-dirty to proceed anyway, or stash your changes first.");
                if (json) Console.WriteLine(OutputEnvelope.Fail("Dirty working tree. Use --force-dirty to override.").ToJson());
                return;
            }

            await AnsiConsole.Status().StartAsync("Cherry-pick workflow...", async ctx =>
            {
                ctx.Status("Fetching from origin...");
                var fetchResult = await gitSvc.FetchAsync(path);
                if (!fetchResult.Success) { CliRenderer.Warning($"Fetch failed: {fetchResult.Error}"); }
                else actionsTaken.Add("Fetched from origin");

                ctx.Status($"Switching to target branch: {target}");
                var checkoutResult = await gitSvc.CheckoutBranchAsync(path, target);
                if (!checkoutResult.Success)
                {
                    // Branch doesn't exist — create it
                    ctx.Status($"Creating branch: {target}");
                    var createResult = await gitSvc.CreateBranchAsync(path, target, baseBranch);
                    if (!createResult.Success)
                    {
                        CliRenderer.Error($"Failed to create branch '{target}': {createResult.Error}");
                        return;
                    }
                    actionsTaken.Add($"Created branch '{target}' from '{baseBranch ?? "HEAD"}'");
                }
                else
                {
                    actionsTaken.Add($"Checked out '{target}'");
                }

                var conflicts = new List<string>();
                foreach (var sha in commits)
                {
                    ctx.Status($"Cherry-picking {sha[..Math.Min(7, sha.Length)]}...");
                    var pickResult = await gitSvc.CherryPickAsync(path, sha);
                    if (pickResult.Success)
                    {
                        actionsTaken.Add($"Cherry-picked {sha[..Math.Min(7, sha.Length)]}");
                        CliRenderer.Success($"Picked {sha[..Math.Min(7, sha.Length)]}");
                    }
                    else
                    {
                        CliRenderer.Warning($"Conflict on {sha[..Math.Min(7, sha.Length)]}: {pickResult.Error}");
                        var conflictFiles = await gitSvc.GetConflictedFilesAsync(path);
                        conflicts.AddRange(conflictFiles.Data ?? []);
                        break;
                    }
                }

                if (conflicts.Count > 0)
                {
                    CliRenderer.Header("Conflicts Detected");
                    foreach (var f in conflicts)
                        AnsiConsole.MarkupLine($"  [red]! {Markup.Escape(f)}[/]");
                    CliRenderer.Dim("Resolve conflicts, then run: git cherry-pick --continue");
                }
                else
                {
                    CliRenderer.Success($"Cherry-pick complete. Branch '{target}' is ready to push.");
                    CliRenderer.Dim($"Run: minerva git push --repo <path> --branch {target}");
                }

                if (json)
                    Console.WriteLine(OutputEnvelope.Ok(
                        new { target, commits, conflicts },
                        actionsTaken).ToJson());
            });
        }, repoOption, jsonOption, targetOpt, baseOpt, commitsOpt, forceDirtyOpt);

        return cmd;
    }

    private static Command BuildMoveFileCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("move-file", "Rename/move a file using git mv");
        var oldOpt = new Option<string>("--from", "Current file path (relative to repo root)") { IsRequired = true };
        var newOpt = new Option<string>("--to", "New file path (relative to repo root)") { IsRequired = true };
        var branchOpt = new Option<string?>("--branch", "Switch to this branch first");
        var forceDirtyOpt = new Option<bool>("--force-dirty", "Proceed even with uncommitted changes");

        cmd.AddOption(oldOpt);
        cmd.AddOption(newOpt);
        cmd.AddOption(branchOpt);
        cmd.AddOption(forceDirtyOpt);

        cmd.SetHandler(async (repo, json, from, to, branch, forceDirty) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;
            var actionsTaken = new List<string>();

            var dirtyResult = await gitSvc.IsDirtyAsync(path);
            if (dirtyResult.Data && !forceDirty)
            {
                CliRenderer.Warning("Working tree has uncommitted changes. Stash first or use --force-dirty.");
                if (json) Console.WriteLine(OutputEnvelope.Fail("Dirty working tree.").ToJson());
                return;
            }

            if (branch is not null)
            {
                var switchResult = await gitSvc.CheckoutBranchAsync(path, branch);
                if (!switchResult.Success) { CliRenderer.Error($"Cannot switch to '{branch}': {switchResult.Error}"); return; }
                actionsTaken.Add($"Switched to '{branch}'");
            }

            var moveResult = await gitSvc.MoveFileAsync(path, from, to);
            if (!moveResult.Success)
            {
                CliRenderer.Error($"git mv failed: {moveResult.Error}");
                if (json) Console.WriteLine(OutputEnvelope.Fail(moveResult.Error!).ToJson());
                return;
            }
            actionsTaken.Add($"Moved '{from}' → '{to}'");

            CliRenderer.Success($"Moved '{from}' → '{to}'");
            CliRenderer.Dim("Stage and commit: git add -A && git commit -m \"rename: <description>\"");
            if (json) Console.WriteLine(OutputEnvelope.Ok(new { from, to }, actionsTaken).ToJson());
        }, repoOption, jsonOption, oldOpt, newOpt, branchOpt, forceDirtyOpt);

        return cmd;
    }

    private static Command BuildPushCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("push", "Push branch to origin (call after Aegis approval)");
        var branchOpt = new Option<string>("--branch", "Branch to push") { IsRequired = true };

        cmd.AddOption(branchOpt);

        cmd.SetHandler(async (repo, json, branch) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;

            await AnsiConsole.Status().StartAsync($"Pushing {branch} to origin...", async _ =>
            {
                var result = await gitSvc.PushAsync(path, branch);
                if (result.Success)
                {
                    CliRenderer.Success($"Pushed '{branch}' to origin");
                    if (json) Console.WriteLine(OutputEnvelope.Ok(new { branch }, new[] { $"Pushed '{branch}'" }).ToJson());
                }
                else
                {
                    CliRenderer.Error($"Push failed: {result.Error}");
                    if (json) Console.WriteLine(OutputEnvelope.Fail(result.Error!).ToJson());
                }
            });
        }, repoOption, jsonOption, branchOpt);

        return cmd;
    }

    private static Command BuildConflictsCommand(
        IServiceProvider services,
        Option<string?> repoOption,
        Option<bool> jsonOption)
    {
        var cmd = new Command("conflicts", "List conflicted files in the working tree");
        var fileOpt = new Option<string?>("--file", "Show three-way diff for a specific file");

        cmd.AddOption(fileOpt);

        cmd.SetHandler(async (repo, json, file) =>
        {
            var path = ResolveRepo(repo);
            var gitSvc = (IGitService)services.GetService(typeof(IGitService))!;

            if (file is not null)
            {
                var detail = await gitSvc.GetConflictDetailAsync(path, file);
                if (json) { Console.WriteLine(OutputEnvelope.Ok(detail.Data).ToJson()); return; }
                if (!detail.Success) { CliRenderer.Error(detail.Error!); return; }

                var d = detail.Data!;
                CliRenderer.Header($"Conflict Detail: {file}");
                AnsiConsole.MarkupLine($"  [grey]Type:[/] [yellow]{d.ConflictType}[/]");
                AnsiConsole.MarkupLine($"\n[cyan]=== OURS ===[/]");
                AnsiConsole.WriteLine(d.OurContent.Length > 2000 ? d.OurContent[..2000] + "\n…[truncated]" : d.OurContent);
                AnsiConsole.MarkupLine($"\n[grey]=== BASE ===[/]");
                AnsiConsole.WriteLine(d.BaseContent.Length > 2000 ? d.BaseContent[..2000] + "\n…[truncated]" : d.BaseContent);
                AnsiConsole.MarkupLine($"\n[magenta]=== THEIRS ===[/]");
                AnsiConsole.WriteLine(d.TheirContent.Length > 2000 ? d.TheirContent[..2000] + "\n…[truncated]" : d.TheirContent);
                return;
            }

            var result = await gitSvc.GetConflictedFilesAsync(path);
            if (json) { Console.WriteLine(OutputEnvelope.Ok(result.Data).ToJson()); return; }
            if (!result.Success) { CliRenderer.Error(result.Error!); return; }

            if (result.Data!.Count == 0)
            {
                CliRenderer.Success("No conflicts detected.");
                return;
            }

            CliRenderer.Header($"Conflicted Files ({result.Data.Count})");
            var table = new Table()
                .Border(TableBorder.Rounded)
                .AddColumn("[cyan]File[/]")
                .AddColumn("[cyan]Hint[/]");

            foreach (var f in result.Data!)
                table.AddRow(Markup.Escape(f), "[grey]Run with --file to inspect[/]");

            AnsiConsole.Write(table);
            CliRenderer.Dim($"Resolve conflicts, then: minerva git conflicts --repo <path> (re-scan)");
        }, repoOption, jsonOption, fileOpt);

        return cmd;
    }

    private static string ResolveRepo(string? repo) =>
        repo ?? Directory.GetCurrentDirectory();
}
