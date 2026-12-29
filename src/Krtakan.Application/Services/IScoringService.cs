using Krtakan.Application.DTOs;

public interface IScoringService
{
    Task<ScoringResponse> CreateScoringAsync(CreateScoringRequest request);
    Task<ScoringResponse?> UpdateScoringAsync(int eventParticipantId, int jurorId, int eventId, decimal score);
}