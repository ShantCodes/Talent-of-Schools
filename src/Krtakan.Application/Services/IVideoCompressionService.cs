namespace Krtakan.Application.Services;

public interface IVideoCompressionService
{
    /// <summary>Compresses an MP4 stream and returns the path to a temporary optimized MP4.</summary>
    Task<string> CompressAsync(Stream content, CancellationToken cancellationToken = default);
}
