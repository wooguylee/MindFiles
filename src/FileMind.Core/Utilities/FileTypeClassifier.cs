using FileMind.Core.Models;

namespace FileMind.Core.Utilities;

public static class FileTypeClassifier
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".webp", ".heic"
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".m4v", ".mov", ".mkv", ".avi", ".wmv", ".webm", ".flv", ".mpeg", ".mpg"
    };

    private static readonly HashSet<string> MusicExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".aac", ".ogg", ".m4a", ".wma", ".aiff"
    };

    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".pdf", ".doc", ".docx", ".rtf", ".xls", ".xlsx", ".ppt", ".pptx",
        ".csv", ".tsv", ".json", ".xml", ".html", ".htm"
    };

    public static FileTypeKind Classify(string path)
    {
        var extension = Path.GetExtension(path);

        if (ImageExtensions.Contains(extension))
        {
            return FileTypeKind.Image;
        }

        if (VideoExtensions.Contains(extension))
        {
            return FileTypeKind.Video;
        }

        if (MusicExtensions.Contains(extension))
        {
            return FileTypeKind.Music;
        }

        if (DocumentExtensions.Contains(extension))
        {
            return FileTypeKind.Document;
        }

        return FileTypeKind.Unknown;
    }
}
