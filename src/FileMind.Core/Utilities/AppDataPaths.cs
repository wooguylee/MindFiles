namespace FileMind.Core.Utilities;

public sealed record AppDataPaths(
    string DataDirectory,
    string DatabasePath,
    string ThumbnailDirectory,
    string ModelsDirectory)
{
    public static AppDataPaths CreateDefault()
    {
        var root = FindAncestorContaining(AppContext.BaseDirectory, "FileMind.sln") ?? AppContext.BaseDirectory;
        var dataDirectory = Path.GetFullPath(Path.Combine(root, "data"));
        var thumbnailDirectory = Path.Combine(dataDirectory, "thumbnails");
        var modelsDirectory = Path.Combine(dataDirectory, "models");

        Directory.CreateDirectory(dataDirectory);
        Directory.CreateDirectory(thumbnailDirectory);
        Directory.CreateDirectory(modelsDirectory);

        return new AppDataPaths(
            dataDirectory,
            Path.Combine(dataDirectory, "app.db"),
            thumbnailDirectory,
            modelsDirectory);
    }

    private static string? FindAncestorContaining(string startDirectory, string fileName)
    {
        var directory = new DirectoryInfo(startDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, fileName)))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
