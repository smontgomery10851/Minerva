namespace Minerva.Core.Models;

public enum HealthStatus { Healthy, Warning, Stopped, Unknown }
public enum HealthCategory { Process, WindowsService, Disk, Memory }

public class DevHealthCheck
{
    public string Name { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public HealthStatus Status { get; set; }
    public HealthCategory Category { get; set; }
    public string? Detail { get; set; }
    public DateTime CheckedUtc { get; set; } = DateTime.UtcNow;
}
