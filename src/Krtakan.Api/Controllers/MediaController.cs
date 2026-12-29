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

    [HttpGet("stream/{id:int}")]
    [Authorize(Roles = "Admin,Juror")]
    public async Task<IActionResult> Stream(int id, CancellationToken cancellationToken)
    {
        var media = await mediaService.GetMediaByIdAsync(id, cancellationToken);
        if (media == null) return NotFound();

        var extension = Path.GetExtension(media.RelativePath).ToLowerInvariant();
        var contentType = extension == ".mp4" ? "video/mp4" : "application/octet-stream";
        var stream = await mediaService.GetFileStreamAsync(id, cancellationToken);
        return File(stream, contentType, enableRangeProcessing: true);
    }

    [HttpPost("stream-token/{id:int}")]
    [Authorize(Roles = "Admin,Juror")]
    public async Task<IActionResult> CreateStreamToken(int id, CancellationToken cancellationToken)
    {
        var media = await mediaService.GetMediaByIdAsync(id, cancellationToken);
        if (media == null || !string.Equals(Path.GetExtension(media.RelativePath), ".mp4", StringComparison.OrdinalIgnoreCase))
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
        Response.Headers.CacheControl = "private, no-store";
        return File(stream, "video/mp4", enableRangeProcessing: true);
    }
}