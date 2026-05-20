using FileMind.Core.Models;

namespace FileMind.Core.Analysis;

public sealed class NoOpFileAnalyzerClient : IFileAnalyzerClient
{
    public Task<ImageEmbeddingResult?> CreateImageEmbeddingAsync(FileRecord file, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<ImageEmbeddingResult?>(null);
    }

    public Task<IReadOnlyList<string>> RecommendDocumentTagsAsync(
        FileRecord file,
        string documentText,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
    }
}
