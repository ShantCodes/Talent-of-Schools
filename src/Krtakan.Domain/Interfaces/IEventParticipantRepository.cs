using Krtakan.Domain.Common;
using Krtakan.Domain.Entities;
using Krtakan.Domain.Interfaces;

namespace Krtakan.Domain.Interfaces;

public interface IEventParticipantRepository : IRepository<EventParticipant>
{
    Task<PagedResult<EventParticipant>> GetParticipantsByEventIdAsync(int eventId, int pageNumber, int pageSize, CancellationToken cancellationToken = default);
    Task<EventParticipant?> GetEventParticipantByUserIdAndEventIdAsync(int userId, int eventId, CancellationToken cancellationToken = default);
    Task<List<EventParticipant>> GetMyParticipantsByEventIdAsync(int userId, int eventId, CancellationToken cancellationToken = default);
    Task<PagedResult<EventParticipant>> GetParticipantsWithUserDetailsAsync(
        int eventId,
        int jurorId,
        int pageNumber,
        int pageSize,
        List<int>? schoolIds,
        string? search,
        int ageSort,
        CancellationToken cancellationToken = default);
    Task<List<EventParticipant>> GetParticipantsWithUserDetailsByIdsAsync(
    IEnumerable<int> participantIds,
    CancellationToken cancellationToken = default);
}
