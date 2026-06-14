using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Extensions.Logging;
using Minerva.Core.DTOs;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.App.Services;

public class SulisService : ISulisService
{
    private readonly ILogger<SulisService> _logger;
    private readonly AppSettings _settings;
    private List<DevHealthCheck> _current = [];
    private bool _started;
    private CancellationTokenSource? _cts;

    private const int PollIntervalSeconds = 60;
    private const double DiskWarnGb = 5.0;
    private const double MemoryWarnPercent = 85.0;

    public IReadOnlyList<DevHealthCheck> CurrentChecks => _current;
    public event EventHandler? HealthRefreshed;

    public SulisService(ILogger<SulisService> logger, AppSettings settings)
    {
        _logger = logger;
        _settings = settings;
    }

    public async Task StartAsync(CancellationToken ct = default)
    {
        if (_started) return;
        _started = true;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        await RefreshAsync();
        _ = RunLoopAsync(_cts.Token);
    }

    public async Task<IReadOnlyList<DevHealthCheck>> RefreshAsync()
    {
        var checks = new List<DevHealthCheck>();

        try
        {
            // ── Processes ─────────────────────────────────────────────
            checks.Add(CheckProcess("Visual Studio", "devenv.exe", "devenv",
                "Code editor and debugger"));
            checks.Add(CheckProcess("IIS Express", "iisexpress.exe", "iisexpress",
                "Local web server"));
            checks.Add(CheckProcess("Docker Desktop", "Docker Desktop.exe",
                "Docker Desktop", "Container runtime",
                fallbackProcessName: "dockerd"));

            // ── Windows Services / Docker SQL ──────────────────────────
            checks.Add(await CheckSqlServerAsync(_settings.Sulis.SqlServerEndpoint));

            // ── Resources ──────────────────────────────────────────────
            checks.AddRange(CheckDiskSpaces());
            checks.Add(CheckMemory());

            _current = checks;
            HealthRefreshed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sulis health refresh failed");
        }

        return _current;
    }

    // ── Process checks ────────────────────────────────────────────────

    private static DevHealthCheck CheckProcess(
        string displayName, string subtitle, string processName,
        string? detail = null, string? fallbackProcessName = null)
    {
        var running = Process.GetProcessesByName(processName).Length > 0
            || (fallbackProcessName != null && Process.GetProcessesByName(fallbackProcessName).Length > 0);

        return new DevHealthCheck
        {
            Name = displayName,
            Subtitle = subtitle,
            Category = HealthCategory.Process,
            Status = running ? HealthStatus.Healthy : HealthStatus.Stopped,
            Detail = running ? detail : "Not running",
            CheckedUtc = DateTime.UtcNow
        };
    }

    // ── SQL Server check — TCP (Docker/remote) or Windows service ────

    private static async Task<DevHealthCheck> CheckSqlServerAsync(string? endpoint)
    {
        if (!string.IsNullOrWhiteSpace(endpoint))
            return await CheckSqlTcpAsync(endpoint);

        return await CheckSqlWindowsServiceAsync();
    }

    private static async Task<DevHealthCheck> CheckSqlTcpAsync(string endpoint)
    {
        // Parse "host,port" (SQL Server comma notation) or "host:port"
        var (host, port) = ParseEndpoint(endpoint);
        try
        {
            using var tcp = new TcpClient();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            await tcp.ConnectAsync(host, port, cts.Token);

            return new DevHealthCheck
            {
                Name = "SQL Server",
                Subtitle = endpoint,
                Category = HealthCategory.WindowsService,
                Status = HealthStatus.Healthy,
                Detail = $"Reachable at {endpoint}",
                CheckedUtc = DateTime.UtcNow
            };
        }
        catch (OperationCanceledException)
        {
            return new DevHealthCheck
            {
                Name = "SQL Server",
                Subtitle = endpoint,
                Category = HealthCategory.WindowsService,
                Status = HealthStatus.Stopped,
                Detail = $"Timed out connecting to {endpoint}",
                CheckedUtc = DateTime.UtcNow
            };
        }
        catch (Exception ex)
        {
            return new DevHealthCheck
            {
                Name = "SQL Server",
                Subtitle = endpoint,
                Category = HealthCategory.WindowsService,
                Status = HealthStatus.Stopped,
                Detail = $"Cannot connect to {endpoint}: {ex.Message}",
                CheckedUtc = DateTime.UtcNow
            };
        }
    }

    private static (string host, int port) ParseEndpoint(string endpoint)
    {
        // Support "host,port" (SQL Server notation) and "host:port"
        var sep = endpoint.Contains(',') ? ',' : ':';
        var idx = endpoint.LastIndexOf(sep);
        if (idx > 0 && int.TryParse(endpoint[(idx + 1)..], out var p))
            return (endpoint[..idx].Trim(), p);
        return (endpoint.Trim(), 1433);
    }

    private static async Task<DevHealthCheck> CheckSqlWindowsServiceAsync()
    {
        return await Task.Run(() =>
        {
            try
            {
                var services = ServiceController.GetServices();

                var sql = services.FirstOrDefault(s =>
                    s.ServiceName.Equals("MSSQLSERVER", StringComparison.OrdinalIgnoreCase))
                    ?? services.FirstOrDefault(s =>
                        s.ServiceName.StartsWith("MSSQL$", StringComparison.OrdinalIgnoreCase));

                if (sql is null)
                {
                    return new DevHealthCheck
                    {
                        Name = "SQL Server",
                        Subtitle = "Database engine",
                        Category = HealthCategory.WindowsService,
                        Status = HealthStatus.Unknown,
                        Detail = "Service not found — set an endpoint in Settings for Docker instances",
                        CheckedUtc = DateTime.UtcNow
                    };
                }

                var running = sql.Status == ServiceControllerStatus.Running;
                return new DevHealthCheck
                {
                    Name = "SQL Server",
                    Subtitle = sql.ServiceName,
                    Category = HealthCategory.WindowsService,
                    Status = running ? HealthStatus.Healthy : HealthStatus.Stopped,
                    Detail = running ? "Running" : $"Status: {sql.Status}",
                    CheckedUtc = DateTime.UtcNow
                };
            }
            catch (Exception ex)
            {
                return new DevHealthCheck
                {
                    Name = "SQL Server",
                    Subtitle = "Database engine",
                    Category = HealthCategory.WindowsService,
                    Status = HealthStatus.Unknown,
                    Detail = $"Check failed: {ex.Message}",
                    CheckedUtc = DateTime.UtcNow
                };
            }
        });
    }

    // ── Disk checks ───────────────────────────────────────────────────

    private static IEnumerable<DevHealthCheck> CheckDiskSpaces()
    {
        var drives = new[] { @"C:\", };

        // Also add the source drive if it differs from C:\
        var sourceDrive = Path.GetPathRoot(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        if (!string.IsNullOrEmpty(sourceDrive)
            && !sourceDrive.Equals(@"C:\", StringComparison.OrdinalIgnoreCase))
        {
            drives = [.. drives, sourceDrive];
        }

        foreach (var path in drives)
        {
            DevHealthCheck check;
            try
            {
                var di = new DriveInfo(path);
                if (!di.IsReady)
                {
                    check = new DevHealthCheck
                    {
                        Name = $"Disk {di.Name}",
                        Subtitle = "Not ready",
                        Category = HealthCategory.Disk,
                        Status = HealthStatus.Unknown,
                        CheckedUtc = DateTime.UtcNow
                    };
                }
                else
                {
                    var freeGb = di.AvailableFreeSpace / 1_073_741_824.0;
                    var totalGb = di.TotalSize / 1_073_741_824.0;
                    var usedPercent = (totalGb - freeGb) / totalGb * 100.0;

                    var status = freeGb < DiskWarnGb
                        ? HealthStatus.Warning
                        : HealthStatus.Healthy;

                    check = new DevHealthCheck
                    {
                        Name = $"Disk {di.Name.TrimEnd('\\')}",
                        Subtitle = $"{freeGb:F1} GB free of {totalGb:F0} GB",
                        Category = HealthCategory.Disk,
                        Status = status,
                        Detail = status == HealthStatus.Warning
                            ? $"Low disk space — only {freeGb:F1} GB remaining"
                            : $"{usedPercent:F0}% used",
                        CheckedUtc = DateTime.UtcNow
                    };
                }
            }
            catch
            {
                check = new DevHealthCheck
                {
                    Name = $"Disk {path}",
                    Category = HealthCategory.Disk,
                    Status = HealthStatus.Unknown,
                    CheckedUtc = DateTime.UtcNow
                };
            }
            yield return check;
        }
    }

    // ── Memory check ──────────────────────────────────────────────────

    private static DevHealthCheck CheckMemory()
    {
        try
        {
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (!GlobalMemoryStatusEx(ref mem))
                throw new InvalidOperationException("GlobalMemoryStatusEx failed");

            var totalGb = mem.ullTotalPhys / 1_073_741_824.0;
            var availGb = mem.ullAvailPhys / 1_073_741_824.0;
            var usedPercent = mem.dwMemoryLoad;

            var status = usedPercent >= MemoryWarnPercent
                ? HealthStatus.Warning
                : HealthStatus.Healthy;

            return new DevHealthCheck
            {
                Name = "Memory",
                Subtitle = $"{availGb:F1} GB free of {totalGb:F0} GB",
                Category = HealthCategory.Memory,
                Status = status,
                Detail = status == HealthStatus.Warning
                    ? $"High memory pressure — {usedPercent}% in use"
                    : $"{usedPercent}% in use",
                CheckedUtc = DateTime.UtcNow
            };
        }
        catch
        {
            return new DevHealthCheck
            {
                Name = "Memory",
                Category = HealthCategory.Memory,
                Status = HealthStatus.Unknown,
                Detail = "Could not read system memory",
                CheckedUtc = DateTime.UtcNow
            };
        }
    }

    // ── Background loop ───────────────────────────────────────────────

    private async Task RunLoopAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(PollIntervalSeconds), ct);
                await RefreshAsync();
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Sulis poll loop crashed");
        }
    }

    // ── P/Invoke ──────────────────────────────────────────────────────

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
}
