namespace Minerva.Core.DTOs;

public class GitStatusDto
{
    public string RepositoryPath { get; set; } = string.Empty;
    public string CurrentBranch { get; set; } = string.Empty;
    public bool IsDirty { get; set; }
    public bool HasStagedChanges { get; set; }
    public int AheadBy { get; set; }
    public int BehindBy { get; set; }
    public List<string> StagedFiles { get; set; } = [];
    public List<string> ModifiedFiles { get; set; } = [];
    public List<string> UntrackedFiles { get; set; } = [];
    public List<string> ConflictedFiles { get; set; } = [];
    public bool IsDetachedHead { get; set; }
}
