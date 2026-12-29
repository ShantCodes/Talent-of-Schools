namespace Krtakan.Application.DTOs;

public record CreateScoringRequest(
    int EventParticipantId,
    int JurorId,
    int EventId,
    decimal Score,
    int? PerformanceId
)
{
    public bool IsValid => Score >= 1 && Score <= 5;
}

public record ScoringResponse(
    int Id,
    int EventParticipantId,
    int JurorId,
    int? EventId,
    decimal Score,
    int? PerformanceId
);

public record UpdateScoringRequest(decimal Score)
{
    public bool IsValid => Score >= 1 && Score <= 5;
}
