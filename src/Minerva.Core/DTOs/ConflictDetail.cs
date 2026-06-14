namespace Minerva.Core.DTOs;

public class ConflictDetail
{
    public string FilePath { get; set; } = string.Empty;
    public string OurContent { get; set; } = string.Empty;
    public string TheirContent { get; set; } = string.Empty;
    public string BaseContent { get; set; } = string.Empty;
    public ConflictType ConflictType { get; set; }
}

public enum ConflictType
{
    Modified,
    BothAdded,
    BothDeleted,
    DeleteModify
}
