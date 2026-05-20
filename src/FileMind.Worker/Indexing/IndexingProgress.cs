namespace FileMind.Worker.Indexing;

public sealed record IndexingProgress(
    int ScannedCount,
    int IndexedCount,
    int UpdatedCount,
    int SkippedCount,
    int ErrorCount,
    string? CurrentPath);
