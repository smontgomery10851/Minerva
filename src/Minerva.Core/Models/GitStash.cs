namespace Minerva.Core.Models;

public class GitStash
{
    public int Index { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string ShortDescription { get; set; } = string.Empty;
    public DateTime StashedUtc { get; set; }
}
