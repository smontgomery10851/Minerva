using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace Minerva.App.Services;

public enum WatchdogIssueKind { IisExpressUnresponsive, BuildError }

public sealed record WatchdogIssue
{
    public required WatchdogIssueKind Kind { get; init; }
    public required string Label { get; init; }
    public DateTime DetectedUtc { get; init; } = DateTime.UtcNow;
    public string Icon => Kind == WatchdogIssueKind.BuildError ? "✕" : "⚠";
    public string Color => Kind == WatchdogIssueKind.BuildError ? "#E74C3C" : "#F59E0B";
}

/// <summary>
/// Polls for silent IIS Express failures and recent MSBuild errors, surfacing
/// them on the dashboard so they're not missed while focus is elsewhere.
/// </summary>
public sealed class WatchdogService
{
    private readonly ILogger<WatchdogService> _logger;
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(3) };
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);
    private bool _started;

    public event EventHandler? StatusChanged;
    public IReadOnlyList<WatchdogIssue> CurrentIssues { get; private set; } = [];

    public WatchdogService(ILogger<WatchdogService> logger)
    {
        _logger = logger;
    }

    public Task StartAsync(CancellationToken ct = default)
    {
        if (_started) return Task.CompletedTask;
        _started = true;

        _ = Task.Run(async () =>
        {
            // Wait for the app to settle before first scan
            await Task.Delay(TimeSpan.FromSeconds(20), ct);

            while (!ct.IsCancellationRequested)
            {
                try { await ScanAsync(); }
                catch (Exception ex) { _logger.LogWarning(ex, "Watchdog scan failed"); }

                await Task.Delay(PollInterval, ct);
            }
        }, ct);

        return Task.CompletedTask;
    }

    private async Task ScanAsync()
    {
        var issues = new List<WatchdogIssue>();

        var iisIssues = await CheckIisExpressAsync();
        issues.AddRange(iisIssues);

        issues.AddRange(CheckBuildErrors());

        var prev = CurrentIssues;
        CurrentIssues = issues;

        var changed = issues.Count != prev.Count ||
            issues.Zip(prev).Any(p => p.First.Label != p.Second.Label);

        if (changed)
            StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    // ── IIS Express ────────────────────────────────────────────────────────

    private async Task<IEnumerable<WatchdogIssue>> CheckIisExpressAsync()
    {
        var issues = new List<WatchdogIssue>();

        Process[] procs;
        try { procs = Process.GetProcessesByName("iisexpress"); }
        catch { return issues; }

        if (procs.Length == 0) return issues;

        var pids = procs
            .Where(p => !p.HasExited)
            .Select(p => p.Id)
            .ToHashSet();

        foreach (var proc in procs) proc.Dispose();

        if (pids.Count == 0) return issues;

        var portsByPid = await GetListeningPortsAsync(pids);

        foreach (var (pid, port) in portsByPid)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await _http.GetAsync($"http://localhost:{port}/", cts.Token);
            }
            catch
            {
                issues.Add(new WatchdogIssue
                {
                    Kind = WatchdogIssueKind.IisExpressUnresponsive,
                    Label = $"IIS Express :{port} not responding (PID {pid})"
                });
            }
        }

        return issues;
    }

    private static async Task<Dictionary<int, int>> GetListeningPortsAsync(HashSet<int> targetPids)
    {
        var result = new Dictionary<int, int>();
        try
        {
            var psi = new ProcessStartInfo("netstat.exe", "-ano -p TCP")
            {
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var proc = Process.Start(psi)!;
            var output = await proc.StandardOutput.ReadToEndAsync();
            await proc.WaitForExitAsync();

            foreach (var line in output.Split('\n'))
            {
                if (!line.Contains("LISTENING", StringComparison.OrdinalIgnoreCase)) continue;

                var parts = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 5) continue;
                if (!int.TryParse(parts[^1], out var pid) || !targetPids.Contains(pid)) continue;

                var addr = parts[1];
                var colonIdx = addr.LastIndexOf(':');
                if (colonIdx >= 0 && int.TryParse(addr[(colonIdx + 1)..], out var port))
                    result.TryAdd(pid, port);
            }
        }
        catch { }
        return result;
    }

    // ── Build errors ────────────────────────────────────────────────────────

    private static IEnumerable<WatchdogIssue> CheckBuildErrors()
    {
        // VS/MSBuild writes these failure marker files on a build error
        var temp = Path.GetTempPath();
        var cutoff = DateTime.UtcNow - TimeSpan.FromMinutes(10);

        string[] files;
        try { files = Directory.GetFiles(temp, "MSBuild_*.failure.txt"); }
        catch { yield break; }

        foreach (var file in files)
        {
            FileInfo info;
            try { info = new FileInfo(file); }
            catch { continue; }

            if (info.LastWriteTimeUtc < cutoff) continue;

            yield return new WatchdogIssue
            {
                Kind = WatchdogIssueKind.BuildError,
                Label = ExtractBuildErrorLabel(file),
                DetectedUtc = info.LastWriteTimeUtc
            };
        }
    }

    private static string ExtractBuildErrorLabel(string file)
    {
        try
        {
            foreach (var line in File.ReadLines(file).Take(10))
            {
                var m = Regex.Match(line, @"([^\\/]+\.csproj)", RegexOptions.IgnoreCase);
                if (m.Success)
                    return $"Build failed: {Path.GetFileNameWithoutExtension(m.Groups[1].Value)}";
            }
        }
        catch { }
        return "Build failed (recent)";
    }
}
