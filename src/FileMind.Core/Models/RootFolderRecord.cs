namespace FileMind.Core.Models;

public sealed class RootFolderRecord
{
    public long Id { get; set; }

    public string Path { get; set; } = string.Empty;

    public DateTimeOffset AddedAt { get; set; }

    public bool IsActive { get; set; } = true;
}
