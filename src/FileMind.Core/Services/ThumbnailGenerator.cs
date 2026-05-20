using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FileMind.Core.Models;

namespace FileMind.Core.Services;

public sealed class ThumbnailGenerator : IThumbnailGenerator
{
    private const int MaxThumbnailWidth = 256;
    private const int MaxThumbnailHeight = 256;

    private readonly string _thumbnailDirectory;
    private readonly string _ffmpegPath;

    public ThumbnailGenerator(string thumbnailDirectory, string ffmpegPath = "ffmpeg")
    {
        _thumbnailDirectory = thumbnailDirectory;
        _ffmpegPath = ffmpegPath;
        Directory.CreateDirectory(_thumbnailDirectory);
    }

    public Task<string?> GenerateThumbnailAsync(FileRecord file, CancellationToken cancellationToken = default)
    {
        return file.FileType switch
        {
            FileTypeKind.Image => GenerateImageThumbnailAsync(file.FullPath, file.ModifiedAt, cancellationToken),
            FileTypeKind.Video => GenerateVideoThumbnailAsync(file.FullPath, file.ModifiedAt, cancellationToken),
            _ => Task.FromResult<string?>(null)
        };
    }

    private Task<string?> GenerateImageThumbnailAsync(
        string sourcePath,
        DateTimeOffset? modifiedAt,
        CancellationToken cancellationToken)
    {
        return Task.Run<string?>(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var outputPath = BuildThumbnailPath(sourcePath, modifiedAt);
            if (File.Exists(outputPath))
            {
                return outputPath;
            }

            using var input = new FileStream(
                sourcePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);

            var decoder = BitmapDecoder.Create(
                input,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);

            if (decoder.Frames.Count == 0)
            {
                return null;
            }

            var frame = decoder.Frames[0];
            var scale = Math.Min(
                (double)MaxThumbnailWidth / frame.PixelWidth,
                (double)MaxThumbnailHeight / frame.PixelHeight);

            BitmapSource thumbnail = frame;
            if (scale < 1)
            {
                var transformed = new TransformedBitmap(frame, new ScaleTransform(scale, scale));
                transformed.Freeze();
                thumbnail = transformed;
            }

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(thumbnail));

            using var output = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.Read);
            encoder.Save(output);

            return outputPath;
        }, cancellationToken);
    }

    private async Task<string?> GenerateVideoThumbnailAsync(
        string sourcePath,
        DateTimeOffset? modifiedAt,
        CancellationToken cancellationToken)
    {
        var outputPath = BuildThumbnailPath(sourcePath, modifiedAt);
        if (File.Exists(outputPath))
        {
            return outputPath;
        }

        var tempPath = outputPath + ".tmp";

        try
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = _ffmpegPath,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            startInfo.ArgumentList.Add("-hide_banner");
            startInfo.ArgumentList.Add("-loglevel");
            startInfo.ArgumentList.Add("error");
            startInfo.ArgumentList.Add("-y");
            startInfo.ArgumentList.Add("-ss");
            startInfo.ArgumentList.Add("00:00:01");
            startInfo.ArgumentList.Add("-i");
            startInfo.ArgumentList.Add(sourcePath);
            startInfo.ArgumentList.Add("-frames:v");
            startInfo.ArgumentList.Add("1");
            startInfo.ArgumentList.Add("-vf");
            startInfo.ArgumentList.Add($"scale={MaxThumbnailWidth}:-2");
            startInfo.ArgumentList.Add(tempPath);

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return null;
            }

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                TryKill(process);
                throw;
            }
            if (process.ExitCode != 0 || !File.Exists(tempPath))
            {
                return null;
            }

            File.Move(tempPath, outputPath, overwrite: true);
            return outputPath;
        }
        catch (Win32Exception)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                TryDelete(tempPath);
            }
        }
    }

    private string BuildThumbnailPath(string sourcePath, DateTimeOffset? modifiedAt)
    {
        var input = $"{Path.GetFullPath(sourcePath)}|{modifiedAt?.UtcDateTime.Ticks ?? 0}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        var fileName = Convert.ToHexString(hash).ToLowerInvariant() + ".png";

        return Path.Combine(_thumbnailDirectory, fileName);
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (InvalidOperationException)
        {
        }
        catch (Win32Exception)
        {
        }
    }
}
