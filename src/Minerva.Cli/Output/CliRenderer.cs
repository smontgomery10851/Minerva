using Spectre.Console;
using Minerva.Core.DTOs;
using Minerva.Core.Models;

namespace Minerva.Cli.Output;

/// <summary>
/// All human-readable terminal output goes through here. Never write to Console directly.
/// </summary>
public static class CliRenderer
{
    public static void Success(string message) =>
        AnsiConsole.MarkupLine($"[green]✓[/] {Markup.Escape(message)}");

    public static void Warning(string message) =>
        AnsiConsole.MarkupLine($"[yellow]⚠[/] {Markup.Escape(message)}");

    public static void Error(string message) =>
        AnsiConsole.MarkupLine($"[red]✗[/] {Markup.Escape(message)}");

    public static void Info(string message) =>
        AnsiConsole.MarkupLine($"[cyan]{Markup.Escape(message)}[/]");

    public static void Dim(string message) =>
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(message)}[/]");

    public static void Header(string title)
    {
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[bold cyan]{Markup.Escape(title)}[/]");
        AnsiConsole.MarkupLine($"[grey]{new string('─', title.Length)}[/]");
    }

    public static void RenderGitStatus(GitStatusDto status)
    {
        Header("Repository Status");

        AnsiConsole.MarkupLine($"  Branch:  [bold]{Markup.Escape(status.CurrentBranch)}[/]");

        if (status.AheadBy > 0 || status.BehindBy > 0)
        {
            var aheadStr = status.AheadBy > 0 ? $"[green]↑{status.AheadBy}[/]" : "";
            var behindStr = status.BehindBy > 0 ? $"[yellow]↓{status.BehindBy}[/]" : "";
            AnsiConsole.MarkupLine($"  Remote:  {aheadStr} {behindStr}".TrimEnd());
        }

        if (!status.IsDirty && status.UntrackedFiles.Count == 0)
        {
            AnsiConsole.MarkupLine("  [green]Working tree clean[/]");
            return;
        }

        if (status.StagedFiles.Count > 0)
        {
            AnsiConsole.MarkupLine($"\n  [bold]Staged ({status.StagedFiles.Count})[/]");
            foreach (var f in status.StagedFiles)
                AnsiConsole.MarkupLine($"    [green]+ {Markup.Escape(f)}[/]");
        }

        if (status.ModifiedFiles.Count > 0)
        {
            AnsiConsole.MarkupLine($"\n  [bold]Modified ({status.ModifiedFiles.Count})[/]");
            foreach (var f in status.ModifiedFiles)
                AnsiConsole.MarkupLine($"    [yellow]~ {Markup.Escape(f)}[/]");
        }

        if (status.ConflictedFiles.Count > 0)
        {
            AnsiConsole.MarkupLine($"\n  [bold]Conflicts ({status.ConflictedFiles.Count})[/]");
            foreach (var f in status.ConflictedFiles)
                AnsiConsole.MarkupLine($"    [red]! {Markup.Escape(f)}[/]");
        }

        if (status.UntrackedFiles.Count > 0)
        {
            AnsiConsole.MarkupLine($"\n  [bold]Untracked ({status.UntrackedFiles.Count})[/]");
            foreach (var f in status.UntrackedFiles)
                AnsiConsole.MarkupLine($"    [grey]? {Markup.Escape(f)}[/]");
        }
    }

    public static void RenderBranchTable(IReadOnlyList<string> branches, string currentBranch)
    {
        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("[cyan]Branch[/]")
            .AddColumn("[cyan]Current[/]");

        foreach (var b in branches)
        {
            var isCurrent = b == currentBranch;
            table.AddRow(
                isCurrent ? $"[bold green]{Markup.Escape(b)}[/]" : Markup.Escape(b),
                isCurrent ? "[green]●[/]" : ""
            );
        }

        AnsiConsole.Write(table);
    }

    public static void RenderStashTable(IReadOnlyList<GitStash> stashes)
    {
        if (stashes.Count == 0)
        {
            Info("No stashes found.");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .AddColumn("[cyan]Index[/]")
            .AddColumn("[cyan]Name[/]")
            .AddColumn("[cyan]Description[/]")
            .AddColumn("[cyan]Stashed[/]");

        foreach (var s in stashes)
        {
            table.AddRow(
                s.Index.ToString(),
                Markup.Escape(s.Name),
                Markup.Escape(s.ShortDescription),
                $"[grey]{s.StashedUtc:yyyy-MM-dd HH:mm}[/]"
            );
        }

        AnsiConsole.Write(table);
    }
}
