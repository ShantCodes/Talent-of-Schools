using Krtakan.Application.DTOs;
using Krtakan.Application.Services;
using Krtakan.Domain.Entities;
using Microsoft.AspNetCore.Mvc;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;

namespace Krtakan.Api.Controllers;

[ApiController]
[Route("api/media")]
[Authorize]
public class MediaController(IMediaService mediaService, IMemoryCache cache) : ControllerBase
{
    [HttpGet("download/{id:int}")]
    public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
    {
        var stream = await mediaService.GetFileStreamAsync(id, cancellationToken);

        // For now, we'll just return the stream.
        // In a real app, you'd want to set the Content-Type based on the extension.
        return File(stream, "application/octet-stream", $"media_{id}");
    }

    [HttpPost("stream-token/{id:int}")]
    [Authorize(Roles = "Admin,Juror")]
    public async Task<IActionResult> CreateStreamToken(int id, CancellationToken cancellationToken)
    {
        var media = await mediaService.GetMediaByIdAsync(id, cancellationToken);
        var extension = media == null ? string.Empty : Path.GetExtension(media.RelativePath);
        if (media == null ||
            (!string.Equals(extension, ".mp4", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(extension, ".webm", StringComparison.OrdinalIgnoreCase)))
            return NotFound();

        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set($"video-stream:{token}", id, TimeSpan.FromMinutes(60));
        return Ok(new { token, expiresInSeconds = 3600 });
    }

    [HttpGet("stream/{id:int}")]
    [AllowAnonymous]
    public async Task<IActionResult> Stream(int id, [FromQuery] string token, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) ||
            !cache.TryGetValue<int>($"video-stream:{token}", out var authorizedMediaId) ||
            authorizedMediaId != id)
            return Unauthorized();

        var media = await mediaService.GetMediaByIdAsync(id, cancellationToken);
        if (media == null) return NotFound();

        var stream = await mediaService.GetFileStreamAsync(id, cancellationToken);
        var contentType = Path.GetExtension(media.RelativePath).ToLowerInvariant() switch
        {
            ".webm" => "video/webm",
            _ => "video/mp4"
        };
        Response.Headers.CacheControl = "private, no-store";
        return File(stream, contentType, enableRangeProcessing: true);
    }
}