using System.Diagnostics;

namespace Krtakan.Application.Services;

/// <summary>
/// Server-side MP4 optimization. The host must provide FFmpeg (with libx264) on PATH.
/// CRF 28 and faststart provide a practical size/quality balance and progressive playback.
/// </summary>
public sealed class FfmpegVideoCompressionService : IVideoCompressionService
{
    public async Task<string> CompressAsync(Stream content, CancellationToken cancellationToken = default)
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
                RedirectStandardOutput = false,
                CreateNoWindow = true
            };
            foreach (var argument in new[] { "-y", "-i", inputPath, "-map", "0:v:0", "-map", "0:a?", "-vf", "scale=1280:1280:force_original_aspect_ratio=decrease:force_divisible_by=2", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "medium", "-crf", "28", "-c:a", "aac", "-b:a", "128k", "-movflags", "+faststart", outputPath })
                startInfo.ArgumentList.Add(argument);

            using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("Unable to start FFmpeg.");
            var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                throw;
            }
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
}
