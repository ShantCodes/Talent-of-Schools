
using Krtakan.Application.Abstractions;
using Krtakan.Application.Exceptions;
using Krtakan.Application.Options;
using Krtakan.Domain.Constants;
using Krtakan.Domain.Entities;
using Krtakan.Domain.Interfaces;
using Microsoft.Extensions.Options;
using System.IO;
using SkiaSharp;
using System.Diagnostics;

namespace Krtakan.Application.Services;

public class MediaService(
    IMediaRepository mediaRepository,
    IFileStorage fileStorage,
    IUnitOfWork unitOfWork,
    IOptions<FileStorageOptions> storageOptions,
    IMediaFolderRepository folderRepository) : IMediaService
{
    public async Task<Media?> GetMediaByIdAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        return await mediaRepository.GetByIdWithDetailsAsync(id, cancellationToken);
    }

    public async Task<Media> UploadMediaAsync(
        Stream content,
        string fileName,
        int folderId,
        int formatId,
        CancellationToken cancellationToken = default)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(extension))
            throw new InvalidOperationException("A file extension is required.");

        var folder = await folderRepository.GetByIdAsync(folderId, cancellationToken);

        if (folder == null)
            throw new AppException("Media folder not found.", 404);

        var directory = !string.IsNullOrEmpty(folder.Path)
            ? folder.Path
            : folder.Name;

        Stream uploadContent = content;
        var uploadFileName = fileName;

        MemoryStream? compressedStream = null;
        string? compressedVideoPath = null;
        FileStream? compressedVideoStream = null;

        try
        {
            var imageExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

            if (extension == ".mp4")
            {
                compressedVideoPath = await CompressVideoAsync(content, cancellationToken);
                compressedVideoStream = new FileStream(compressedVideoPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                uploadContent = compressedVideoStream;
            }
            else if (imageExtensions.Contains(extension))
            {
                compressedStream = await CompressImageAsync(
                    content,
                    cancellationToken
                );

                uploadContent = compressedStream;
                uploadFileName = Path.ChangeExtension(fileName, ".webp");
            }

            var storedFile = await fileStorage.SaveAsync(
                uploadContent,
                uploadFileName,
                directory,
                cancellationToken
            );

            var media = new Media
            {
                RelativePath = storedFile.RelativePath,
                Size = storedFile.SizeBytes,
                FormatId = formatId,
                FolderId = folderId
            };

            await mediaRepository.AddAsync(media, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return media;
        }
        finally
        {
            compressedStream?.Dispose();
            compressedVideoStream?.Dispose();
            if (compressedVideoPath != null && File.Exists(compressedVideoPath)) File.Delete(compressedVideoPath);
        }
    }

    public string GetDownloadUrl(Media media)
    {
        return $"{MediaUrlConstants.DownloadUrl}{media.Id}";
    }

    public async Task<Stream> GetFileStreamAsync(
        int id,
        CancellationToken cancellationToken = default)
    {
        var media = await GetMediaByIdAsync(id, cancellationToken);

        if (media == null)
            throw new AppException("Media not found.", 404);

        var relativePath = media.RelativePath.TrimStart('/');
        var physicalPath = fileStorage.GetPhysicalPath(relativePath);

        if (!File.Exists(physicalPath))
            throw new AppException($"File not found at {physicalPath}", 404);

        return File.OpenRead(physicalPath);
    }

    // Requires FFmpeg to be installed on the application host and available on PATH.
    // H.264/AAC in an MP4 container keeps browser playback broadly compatible.
    private static async Task<string> CompressVideoAsync(Stream content, CancellationToken cancellationToken)
    {
        var inputPath = Path.Combine(Path.GetTempPath(), $"krtakan-{Guid.NewGuid():N}-input.mp4");
        var outputPath = Path.Combine(Path.GetTempPath(), $"krtakan-{Guid.NewGuid():N}-compressed.mp4");
        try
        {
            await using (var input = File.Create(inputPath))
            {
                if (content.CanSeek) content.Position = 0;
                await content.CopyToAsync(input, cancellationToken);
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = "ffmpeg",
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                CreateNoWindow = true
            };
            foreach (var argument in new[] { "-y", "-i", inputPath, "-map", "0:v:0", "-map", "0:a?", "-c:v", "libx264", "-preset", "medium", "-crf", "28", "-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", outputPath })
                startInfo.ArgumentList.Add(argument);

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start FFmpeg.");
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            var error = await errorTask;
            if (process.ExitCode != 0 || !File.Exists(outputPath) || new FileInfo(outputPath).Length == 0)
                throw new InvalidOperationException($"Video compression failed. Ensure FFmpeg with H.264 support is installed. {error}");

            return outputPath;
        }
        catch
        {
            if (File.Exists(outputPath)) File.Delete(outputPath);
            throw;
        }
        finally
        {
            if (File.Exists(inputPath)) File.Delete(inputPath);
        }
    }

    private async Task<MemoryStream> CompressImageAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (content.CanSeek)
            content.Position = 0;

        using var original = SKBitmap.Decode(content);

        if (original == null)
            throw new InvalidOperationException("Unable to decode image.");

        SKBitmap image = original;

        if (original.Width > 1920 || original.Height > 1920)
        {
            var scale = Math.Min(
                1920f / original.Width,
                1920f / original.Height
            );

            var width = (int)(original.Width * scale);
            var height = (int)(original.Height * scale);

            image = original.Resize(
    new SKImageInfo(width, height),
    SKFilterQuality.Medium
) ?? throw new InvalidOperationException("Unable to resize image.");
        }

        try
        {
            using var skImage = SKImage.FromBitmap(image);
            using var encoded = skImage.Encode(SKEncodedImageFormat.Webp, 80);

            if (encoded == null)
                throw new InvalidOperationException("Unable to encode image as WebP.");

            var output = new MemoryStream();
            encoded.SaveTo(output);
            output.Position = 0;

            return output;
        }
        finally
        {
            if (image != original)
                image.Dispose();
        }
    }
}
