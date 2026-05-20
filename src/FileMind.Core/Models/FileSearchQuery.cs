namespace FileMind.Core.Models;

public sealed record FileSearchQuery(string? FileName, int Offset, int Limit);
