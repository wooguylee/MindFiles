using FileMind.Core.Models;

namespace FileMind.Core.Services;

public interface IThumbnailGenerator
{
    Task<string?> GenerateThumbnailAsync(FileRecord file, CancellationToken cancellationToken = default);
}
