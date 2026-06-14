namespace Minerva.Core.Models;

public class Repository : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string LocalPath { get; set; } = string.Empty;
    public string RemoteUrl { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty; // "GitHub" | "AzureDevOps"
    public string DefaultBranch { get; set; } = "main";
    public bool IsActive { get; set; } = true;
    public DateTime? LastScannedUtc { get; set; }
}
