using System.Data;
using System.Globalization;
using FileMind.Core.Models;
using Microsoft.Data.Sqlite;

namespace FileMind.Core.Data;

public sealed class FileRepository
{
    private readonly string _databasePath;

    public FileRepository(string databasePath)
    {
        _databasePath = databasePath;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var databaseDirectory = Path.GetDirectoryName(_databasePath);
        if (!string.IsNullOrWhiteSpace(databaseDirectory))
        {
            Directory.CreateDirectory(databaseDirectory);
        }

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await ExecuteNonQueryAsync(connection, "PRAGMA journal_mode = WAL;", cancellationToken);
        await ExecuteNonQueryAsync(connection, "PRAGMA foreign_keys = ON;", cancellationToken);

        const string schema = """
            CREATE TABLE IF NOT EXISTS root_folders (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                path TEXT NOT NULL UNIQUE,
                added_at TEXT NOT NULL,
                is_active INTEGER NOT NULL DEFAULT 1
            );

            CREATE TABLE IF NOT EXISTS files (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                full_path TEXT NOT NULL UNIQUE,
                file_name TEXT NOT NULL,
                extension TEXT NOT NULL,
                file_type TEXT NOT NULL,
                size INTEGER NOT NULL,
                created_at TEXT NULL,
                modified_at TEXT NULL,
                hash TEXT NULL,
                thumbnail_path TEXT NULL,
                indexed_at TEXT NOT NULL,
                analysis_status TEXT NOT NULL,
                is_deleted INTEGER NOT NULL DEFAULT 0,
                deleted_at TEXT NULL,
                document_text TEXT NULL,
                tags TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS tags (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                name TEXT NOT NULL UNIQUE
            );

            CREATE TABLE IF NOT EXISTS file_tags (
                file_id INTEGER NOT NULL,
                tag_id INTEGER NOT NULL,
                source TEXT NOT NULL DEFAULT 'manual',
                created_at TEXT NOT NULL,
                PRIMARY KEY (file_id, tag_id),
                FOREIGN KEY (file_id) REFERENCES files(id) ON DELETE CASCADE,
                FOREIGN KEY (tag_id) REFERENCES tags(id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS file_embeddings (
                file_id INTEGER NOT NULL,
                embedding_type TEXT NOT NULL,
                model_name TEXT NOT NULL,
                dimensions INTEGER NOT NULL,
                vector BLOB NOT NULL,
                created_at TEXT NOT NULL,
                PRIMARY KEY (file_id, embedding_type, model_name),
                FOREIGN KEY (file_id) REFERENCES files(id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS idx_files_name ON files(file_name COLLATE NOCASE);
            CREATE INDEX IF NOT EXISTS idx_files_type ON files(file_type);
            CREATE INDEX IF NOT EXISTS idx_files_extension ON files(extension COLLATE NOCASE);
            CREATE INDEX IF NOT EXISTS idx_files_deleted ON files(is_deleted);
            CREATE INDEX IF NOT EXISTS idx_files_modified ON files(modified_at);
            """;

        await ExecuteNonQueryAsync(connection, schema, cancellationToken);
    }

    public async Task<IReadOnlyList<RootFolderRecord>> GetRootFoldersAsync(CancellationToken cancellationToken = default)
    {
        var folders = new List<RootFolderRecord>();

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, path, added_at, is_active
            FROM root_folders
            WHERE is_active = 1
            ORDER BY path COLLATE NOCASE;
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            folders.Add(new RootFolderRecord
            {
                Id = reader.GetInt64(0),
                Path = reader.GetString(1),
                AddedAt = ParseDate(reader.GetString(2)),
                IsActive = reader.GetInt64(3) != 0
            });
        }

        return folders;
    }

    public async Task AddRootFolderAsync(string path, CancellationToken cancellationToken = default)
    {
        var normalizedPath = Path.GetFullPath(path);

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO root_folders (path, added_at, is_active)
            VALUES (@path, @added_at, 1)
            ON CONFLICT(path) DO UPDATE SET is_active = 1;
            """;
        Add(command, "@path", normalizedPath);
        Add(command, "@added_at", ToDb(DateTimeOffset.UtcNow));

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<FileRecord?> GetFileByPathAsync(string path, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, full_path, file_name, extension, file_type, size, created_at, modified_at,
                   hash, thumbnail_path, indexed_at, analysis_status, is_deleted, deleted_at,
                   document_text, tags
            FROM files
            WHERE full_path = @full_path;
            """;
        Add(command, "@full_path", Path.GetFullPath(path));

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadFile(reader) : null;
    }

    public async Task UpsertFileAsync(FileRecord file, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO files (
                full_path, file_name, extension, file_type, size, created_at, modified_at,
                hash, thumbnail_path, indexed_at, analysis_status, is_deleted, deleted_at,
                document_text, tags
            )
            VALUES (
                @full_path, @file_name, @extension, @file_type, @size, @created_at, @modified_at,
                @hash, @thumbnail_path, @indexed_at, @analysis_status, 0, NULL,
                @document_text, @tags
            )
            ON CONFLICT(full_path) DO UPDATE SET
                file_name = excluded.file_name,
                extension = excluded.extension,
                file_type = excluded.file_type,
                size = excluded.size,
                created_at = excluded.created_at,
                modified_at = excluded.modified_at,
                hash = excluded.hash,
                thumbnail_path = excluded.thumbnail_path,
                indexed_at = excluded.indexed_at,
                analysis_status = excluded.analysis_status,
                is_deleted = 0,
                deleted_at = NULL,
                document_text = excluded.document_text,
                tags = excluded.tags;
            """;

        AddFileParameters(command, file);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<FileRecord>> SearchFilesAsync(FileSearchQuery query, CancellationToken cancellationToken = default)
    {
        var files = new List<FileRecord>();

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, full_path, file_name, extension, file_type, size, created_at, modified_at,
                   hash, thumbnail_path, indexed_at, analysis_status, is_deleted, deleted_at,
                   document_text, tags
            FROM files
            WHERE is_deleted = 0
              AND (@file_name IS NULL OR file_name LIKE @file_name ESCAPE '\')
            ORDER BY modified_at DESC, file_name COLLATE NOCASE ASC
            LIMIT @limit OFFSET @offset;
            """;
        Add(command, "@file_name", BuildLikeParameter(query.FileName));
        Add(command, "@limit", query.Limit);
        Add(command, "@offset", query.Offset);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            files.Add(ReadFile(reader));
        }

        return files;
    }

    public async Task<int> CountFilesAsync(string? fileName, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*)
            FROM files
            WHERE is_deleted = 0
              AND (@file_name IS NULL OR file_name LIKE @file_name ESCAPE '\');
            """;
        Add(command, "@file_name", BuildLikeParameter(fileName));

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return Convert.ToInt32(result, CultureInfo.InvariantCulture);
    }

    public async Task<IReadOnlySet<string>> GetActivePathsUnderRootAsync(string rootPath, CancellationToken cancellationToken = default)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var normalizedRoot = NormalizeRootPath(rootPath);
        var prefix = normalizedRoot + Path.DirectorySeparatorChar;

        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT full_path
            FROM files
            WHERE is_deleted = 0
              AND (full_path = @root OR substr(full_path, 1, @prefix_length) = @prefix);
            """;
        Add(command, "@root", normalizedRoot);
        Add(command, "@prefix", prefix);
        Add(command, "@prefix_length", prefix.Length);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            paths.Add(reader.GetString(0));
        }

        return paths;
    }

    public async Task MarkDeletedAsync(string fullPath, DateTimeOffset deletedAt, CancellationToken cancellationToken = default)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE files
            SET is_deleted = 1,
                deleted_at = @deleted_at,
                indexed_at = @indexed_at,
                analysis_status = 'Deleted'
            WHERE full_path = @full_path;
            """;
        Add(command, "@deleted_at", ToDb(deletedAt));
        Add(command, "@indexed_at", ToDb(DateTimeOffset.UtcNow));
        Add(command, "@full_path", Path.GetFullPath(fullPath));

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private SqliteConnection CreateConnection()
    {
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();

        return new SqliteConnection(connectionString);
    }

    private static async Task ExecuteNonQueryAsync(SqliteConnection connection, string commandText, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddFileParameters(SqliteCommand command, FileRecord file)
    {
        Add(command, "@full_path", Path.GetFullPath(file.FullPath));
        Add(command, "@file_name", file.FileName);
        Add(command, "@extension", file.Extension);
        Add(command, "@file_type", file.FileType.ToString());
        Add(command, "@size", file.Size);
        Add(command, "@created_at", ToDb(file.CreatedAt));
        Add(command, "@modified_at", ToDb(file.ModifiedAt));
        Add(command, "@hash", file.Hash);
        Add(command, "@thumbnail_path", file.ThumbnailPath);
        Add(command, "@indexed_at", ToDb(file.IndexedAt));
        Add(command, "@analysis_status", file.AnalysisStatus);
        Add(command, "@document_text", file.DocumentText);
        Add(command, "@tags", file.Tags);
    }

    private static void Add(SqliteCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private static FileRecord ReadFile(IDataRecord reader)
    {
        return new FileRecord
        {
            Id = reader.GetInt64(0),
            FullPath = reader.GetString(1),
            FileName = reader.GetString(2),
            Extension = reader.GetString(3),
            FileType = Enum.TryParse<FileTypeKind>(reader.GetString(4), ignoreCase: true, out var fileType)
                ? fileType
                : FileTypeKind.Unknown,
            Size = reader.GetInt64(5),
            CreatedAt = ReadNullableDate(reader, 6),
            ModifiedAt = ReadNullableDate(reader, 7),
            Hash = ReadNullableString(reader, 8),
            ThumbnailPath = ReadNullableString(reader, 9),
            IndexedAt = ParseDate(reader.GetString(10)),
            AnalysisStatus = reader.GetString(11),
            IsDeleted = reader.GetInt64(12) != 0,
            DeletedAt = ReadNullableDate(reader, 13),
            DocumentText = ReadNullableString(reader, 14),
            Tags = ReadNullableString(reader, 15)
        };
    }

    private static string NormalizeRootPath(string rootPath)
    {
        return Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    }

    private static string? BuildLikeParameter(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var escaped = value.Trim()
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);

        return $"%{escaped}%";
    }

    private static string? ReadNullableString(IDataRecord reader, int index)
    {
        return reader.IsDBNull(index) ? null : reader.GetString(index);
    }

    private static DateTimeOffset? ReadNullableDate(IDataRecord reader, int index)
    {
        return reader.IsDBNull(index) ? null : ParseDate(reader.GetString(index));
    }

    private static DateTimeOffset ParseDate(string value)
    {
        return DateTimeOffset.Parse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
    }

    private static string? ToDb(DateTimeOffset? value)
    {
        return value?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
    }
}
