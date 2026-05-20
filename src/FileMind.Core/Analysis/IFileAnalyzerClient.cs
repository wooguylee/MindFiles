using FileMind.Core.Models;

namespace FileMind.Core.Analysis;

public interface IFileAnalyzerClient
{
    Task<ImageEmbeddingResult?> CreateImageEmbeddingAsync(FileRecord file, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> RecommendDocumentTagsAsync(
        FileRecord file,
        string documentText,
        CancellationToken cancellationToken = default);
}
