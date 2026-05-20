using FileMind.Core.Data;
using FileMind.Core.Models;
using FileMind.Core.Services;
using FileMind.Core.Utilities;

namespace FileMind.Worker.Indexing;

public sealed class FileIndexingWorker
{
    private readonly FileRepository _repository;
    private readonly IThumbnailGenerator _thumbnailGenerator;

    public FileIndexingWorker(FileRepository repository, IThumbnailGenerator thumbnailGenerator)
    {
        _repository = repository;
        _thumbnailGenerator = thumbnailGenerator;
    }

    public async Task<IndexingSummary> IndexRootAsync(
        string rootPath,
        IProgress<IndexingProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedRoot = Path.GetFullPath(rootPath);
        await _repository.AddRootFolderAsync(normalizedRoot, cancellationToken);

        var activePaths = await _repository.GetActivePathsUnderRootAsync(normalizedRoot, cancellationToken);
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var scanned = 0;
        var indexed = 0;
        var updated = 0;
        var skipped = 0;
        var thumbnailFailed = 0;
        var errors = 0;

        foreach (var path in SafeEnumerateFiles(normalizedRoot))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fullPath = Path.GetFullPath(path);
            seenPaths.Add(fullPath);
            scanned++;

            try
            {
                var existing = await _repository.GetFileByPathAsync(fullPath, cancellationToken);
                var info = new FileInfo(fullPath);
                if (!info.Exists)
                {
                    continue;
                }

                var fileType = FileTypeClassifier.Classify(fullPath);
                var modifiedAt = new DateTimeOffset(info.LastWriteTimeUtc, TimeSpan.Zero);
                var createdAt = new DateTimeOffset(info.CreationTimeUtc, TimeSpan.Zero);
                var needsThumbnail = NeedsThumbnail(existing, fileType);
                var hasChanged = existing is null
                    || existing.IsDeleted
                    || existing.Size != info.Length
                    || existing.ModifiedAt?.UtcDateTime != info.LastWriteTimeUtc;

                if (!hasChanged && !needsThumbnail)
                {
                    skipped++;
                    Report(progress, scanned, indexed, updated, skipped, errors, fullPath);
                    continue;
                }

                var record = new FileRecord
                {
                    Id = existing?.Id ?? 0,
                    FullPath = fullPath,
                    FileName = info.Name,
                    Extension = info.Extension.ToLowerInvariant(),
                    FileType = fileType,
                    Size = info.Length,
                    CreatedAt = createdAt,
                    ModifiedAt = modifiedAt,
                    Hash = hasChanged ? await FileHash.ComputeSha256Async(fullPath, cancellationToken) : existing?.Hash,
                    ThumbnailPath = existing?.ThumbnailPath,
                    IndexedAt = DateTimeOffset.UtcNow,
                    AnalysisStatus = "Indexed",
                    DocumentText = existing?.DocumentText,
                    Tags = existing?.Tags
                };

                if (fileType is FileTypeKind.Image or FileTypeKind.Video)
                {
                    var thumbnail = await _thumbnailGenerator.GenerateThumbnailAsync(record, cancellationToken);
                    if (thumbnail is null)
                    {
                        record.AnalysisStatus = "ThumbnailFailed";
                        thumbnailFailed++;
                    }
                    else
                    {
                        record.ThumbnailPath = thumbnail;
                    }
                }

                await _repository.UpsertFileAsync(record, cancellationToken);

                if (existing is null || existing.IsDeleted)
                {
                    indexed++;
                }
                else
                {
                    updated++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception)
            {
                errors++;
            }

            Report(progress, scanned, indexed, updated, skipped, errors, fullPath);
        }

        var deleted = 0;
        foreach (var storedPath in activePaths)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (seenPaths.Contains(storedPath))
            {
                continue;
            }

            await _repository.MarkDeletedAsync(storedPath, DateTimeOffset.UtcNow, cancellationToken);
            deleted++;
        }

        return new IndexingSummary(scanned, indexed, updated, skipped, deleted, thumbnailFailed, errors);
    }

    private static bool NeedsThumbnail(FileRecord? existing, FileTypeKind fileType)
    {
        if (fileType is not (FileTypeKind.Image or FileTypeKind.Video))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(existing?.ThumbnailPath) || !File.Exists(existing.ThumbnailPath);
    }

    private static void Report(
        IProgress<IndexingProgress>? progress,
        int scanned,
        int indexed,
        int updated,
        int skipped,
        int errors,
        string currentPath)
    {
        progress?.Report(new IndexingProgress(scanned, indexed, updated, skipped, errors, currentPath));
    }

    private static IEnumerable<string> SafeEnumerateFiles(string rootPath)
    {
        var pending = new Stack<string>();
        pending.Push(rootPath);

        while (pending.Count > 0)
        {
            var current = pending.Pop();

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(current);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }
            catch (IOException)
            {
                continue;
            }

            foreach (var file in files)
            {
                yield return file;
            }

            IEnumerable<string> directories;
            try
            {
                directories = Directory.EnumerateDirectories(current);
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }
            catch (IOException)
            {
                continue;
            }

            foreach (var directory in directories)
            {
                pending.Push(directory);
            }
        }
    }
}
