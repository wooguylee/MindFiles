namespace FileMind.Worker.Indexing;

public sealed record IndexingSummary(
    int ScannedCount,
    int IndexedCount,
    int UpdatedCount,
    int SkippedCount,
    int DeletedCount,
    int ThumbnailFailedCount,
    int ErrorCount);
