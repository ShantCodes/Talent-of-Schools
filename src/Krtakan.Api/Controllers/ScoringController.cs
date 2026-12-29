using Krtakan.Application.DTOs;
using Krtakan.Application.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Threading.Tasks;

namespace Krtakan.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScoringController : ControllerBase
{
    private readonly IScoringService _scoringService;

    public ScoringController(IScoringService scoringService)
    {
        _scoringService = scoringService;
    }

    [HttpPut("{eventId:int}/{participantId:int}")]
    [Authorize(Roles = "Juror,Admin")]
    public async Task<IActionResult> UpdateScoring(int eventId, int participantId, [FromBody] UpdateScoringRequest request)
    {
        var jurorId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var result = await _scoringService.UpdateScoringAsync(participantId, jurorId, eventId, request.Score);
        return result == null ? NotFound() : Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateScoring([FromBody] CreateScoringRequest request)
    {
        var result = await _scoringService.CreateScoringAsync(request);
        return Ok(result);
    }
}
