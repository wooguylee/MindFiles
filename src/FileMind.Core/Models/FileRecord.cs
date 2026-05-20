namespace FileMind.Core.Models;

public sealed class FileRecord
{
    public long Id { get; set; }

    public string FullPath { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string Extension { get; set; } = string.Empty;

    public FileTypeKind FileType { get; set; }

    public long Size { get; set; }

    public DateTimeOffset? CreatedAt { get; set; }

    public DateTimeOffset? ModifiedAt { get; set; }

    public string? Hash { get; set; }

    public string? ThumbnailPath { get; set; }

    public DateTimeOffset IndexedAt { get; set; }

    public string AnalysisStatus { get; set; } = "Pending";

    public bool IsDeleted { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public string? DocumentText { get; set; }

    public string? Tags { get; set; }

    public string FileTypeText => FileType.ToString();

    public string SizeDisplay => FormatBytes(Size);

    public string ModifiedAtDisplay => ModifiedAt?.LocalDateTime.ToString("yyyy-MM-dd HH:mm") ?? string.Empty;

    private static string FormatBytes(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes;
        var unitIndex = 0;

        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return unitIndex == 0 ? $"{bytes} {units[unitIndex]}" : $"{value:0.##} {units[unitIndex]}";
    }
}
