using System.Linq.Expressions;
using Krtakan.Domain.Common;
using Krtakan.Domain.Entities;
using Krtakan.Domain.Interfaces;
using Krtakan.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;

namespace Krtakan.Infrastructure.Repositories;

public class EventParticipantRepository(AppDbContext context) : EfRepository<EventParticipant>(context), IEventParticipantRepository
{
    public async Task<PagedResult<EventParticipant>> GetParticipantsByEventIdAsync(int eventId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        return await base.ListAsync(p => p.EventId == eventId, pageNumber, pageSize, cancellationToken);
    }

    public async Task<EventParticipant?> GetEventParticipantByUserIdAndEventIdAsync(int userId, int eventId, CancellationToken cancellationToken = default)
    {
        return await Set.FirstOrDefaultAsync(p => p.UserId == userId && p.EventId == eventId, cancellationToken);
    }

    public async Task<List<EventParticipant>> GetMyParticipantsByEventIdAsync(
        int userId,
        int eventId,
        CancellationToken cancellationToken = default)
    {
        return await Set.AsNoTracking()
            .Where(p => p.UserId == userId && p.EventId == eventId)
            .Include(p => p.User)
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);
    }



    public async Task<PagedResult<EventParticipant>> GetParticipantsWithUserDetailsAsync(
        int eventId,
        int jurorId,
        int pageNumber,
        int pageSize,
        List<int>? schoolIds,
        string? search,
        int ageSort,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = Set.AsNoTracking()
            .Where(p => p.EventId == eventId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            baseQuery = baseQuery.Where(p =>
                p.User.Name.Contains(term) ||
                p.User.LastName.Contains(term) ||
                p.User.Email.Contains(term) ||
                p.User.PhoneNumber.Contains(term));
        }

        var totalCount = await baseQuery.CountAsync(cancellationToken);

        IQueryable<EventParticipant> query = baseQuery
            .Include(p => p.User)
                .ThenInclude(u => u.School)
            .Include(p => p.Scorings.Where(s => s.JurorId == jurorId));

        IOrderedQueryable<EventParticipant> orderedQuery;
        if (schoolIds is { Count: > 0 })
        {
            var parameter = Expression.Parameter(typeof(EventParticipant), "p");
            var user = Expression.Property(parameter, nameof(EventParticipant.User));
            var schoolId = Expression.Property(user, nameof(User.SchoolId));
            Expression priorityExpression = Expression.Constant(int.MaxValue);

            for (int i = schoolIds.Count - 1; i >= 0; i--)
            {
                var schoolIdValue = Expression.Convert(
                    Expression.Constant(schoolIds[i]),
                    schoolId.Type);
                var condition = Expression.Equal(schoolId, schoolIdValue);
                priorityExpression = Expression.Condition(
                    condition,
                    Expression.Constant(i),
                    priorityExpression);
            }

            var prioritySelector = Expression.Lambda<Func<EventParticipant, int>>(
                priorityExpression, parameter);
            orderedQuery = query.OrderBy(prioritySelector);

            if (ageSort == 1)
            {
                orderedQuery = orderedQuery
                    .ThenBy(p => p.User.BirthDate == null)
                    .ThenByDescending(p => p.User.BirthDate);
            }
            else if (ageSort == 2)
            {
                orderedQuery = orderedQuery
                    .ThenBy(p => p.User.BirthDate == null)
                    .ThenBy(p => p.User.BirthDate);
            }

            orderedQuery = orderedQuery.ThenBy(p => p.Id);
        }
        else if (ageSort == 1)
        {
            // Newer birth dates are younger; missing birth dates remain last.
            orderedQuery = query
                .OrderBy(p => p.User.BirthDate == null)
                .ThenByDescending(p => p.User.BirthDate)
                .ThenBy(p => p.Id);
        }
        else if (ageSort == 2)
        {
            orderedQuery = query
                .OrderBy(p => p.User.BirthDate == null)
                .ThenBy(p => p.User.BirthDate)
                .ThenBy(p => p.Id);
        }
        else
        {
            orderedQuery = query.OrderBy(p => p.Id);
        }

        var items = await orderedQuery
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<EventParticipant>(
            items,
            totalCount,
            pageNumber,
            pageSize);
    }


    public async Task<List<EventParticipant>> GetParticipantsWithUserDetailsByIdsAsync(
    IEnumerable<int> participantIds,
    CancellationToken cancellationToken = default)
    {
        if (participantIds is null || !participantIds.Any())
            return new List<EventParticipant>();

        return await Set.AsNoTracking()
            .Where(p => participantIds.Contains(p.Id))
            .Include(p => p.User)
            .ThenInclude(u => u.School)
            .ToListAsync(cancellationToken);
    }
}