namespace Minerva.Core.Models;

public class Commit : BaseEntity
{
    public int RepositoryId { get; set; }
    public string Sha { get; set; } = string.Empty;
    public string ShortSha => Sha.Length >= 7 ? Sha[..7] : Sha;
    public string Message { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string AuthorEmail { get; set; } = string.Empty;
    public DateTime CommittedUtc { get; set; }
    public string Branch { get; set; } = string.Empty;
}
