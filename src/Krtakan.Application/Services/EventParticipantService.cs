using Krtakan.Application.Exceptions;
using Krtakan.Application.ViewModels.EventParticipant;
using Krtakan.Domain.Entities;
using Krtakan.Domain.Constants;
using Krtakan.Domain.Interfaces;
using AutoMapper;
using Krtakan.Domain.Common;
using System.Security.Claims;
using Krtakan.Api.ViewModels;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Krtakan.Application.Services;

public class EventParticipantService(
    IEventParticipantRepository eventParticipantRepository,
    IUnitOfWork unitOfWork,
    IMapper mapper,
    IMediaService mediaService,
    IAuthService authService,
    IEventService eventService,
    IScoringRepository scoringRepository,
    IMediaFolderRepository mediaFolderRepository) : IEventParticipantService
{
    public async Task<EventParticipantViewModel> CreateEventParticipantAsync(CreateEventParticipantRequest request, int userId, CancellationToken cancellationToken = default)
    {
        var existingUser = await eventParticipantRepository.GetEventParticipantByUserIdAndEventIdAsync(request.UserId, request.EventId);
        var existingEvent = await eventService.GetEventAsync(request.EventId);
        var user = await authService.GetCurrentUserAsync(userId);

        var submittedExtension = Path.GetExtension(request.FileName);
        var isSupportedOnlineVideo = string.Equals(submittedExtension, ".mp4", StringComparison.OrdinalIgnoreCase)
            || string.Equals(submittedExtension, ".webm", StringComparison.OrdinalIgnoreCase);

        if (existingEvent.IsOnline && (request.FileStream == null || !isSupportedOnlineVideo))
        {
            throw new AppException("Online competitions require an MP4 or WebM video submission.", 400);
        }

        if (request.Grade <= 0)
            throw new AppException("Grade must be a positive number.", 400);

        var sheetExtension = Path.GetExtension(request.MusicSheetFileName);
        var allowedSheetExtensions = new[] { ".jpg", ".jpeg", ".png" };
        if (existingEvent.IsOnline && (request.MusicSheetStream == null || !allowedSheetExtensions.Contains(sheetExtension, StringComparer.OrdinalIgnoreCase)))
            throw new AppException("Online competitions require a JPG, JPEG, or PNG music sheet.", 400);
        if (!existingEvent.IsOnline && request.MusicSheetStream != null)
            throw new AppException("Offline competitions do not accept a separate music sheet.", 400);

        var offlineAllowedExtensions = new[]
        {
            $".{MediaFormatNames.Mp3}", $".{MediaFormatNames.Jpg}",
            $".{MediaFormatNames.Jpeg}", $".{MediaFormatNames.Png}"
        };
        if (!existingEvent.IsOnline && request.FileStream != null &&
            !offlineAllowedExtensions.Contains(submittedExtension, StringComparer.OrdinalIgnoreCase))
        {
            throw new AppException("Offline submissions support only MP3, JPG, JPEG, and PNG files.", 400);
        }

        // if (user.BirthDate < existingEvent.MinBirthDate || user.BirthDate > existingEvent.MaxBirthDate)
        // {
        //     throw new InvalidOperationException("the user is not in the age range");
        // }
        // if (existingUser != null)
        // {
        //     throw new InvalidOperationException(
        //         $"User {request.UserId} is already a participant of event {request.EventId}.");
        // }
        int? documentId = request.DocumentId;
        int? musicSheetId = null;

        if (request.FileStream != null && !string.IsNullOrEmpty(request.FileName))
        {
            var uploadFolderId = 2;
            if (existingEvent.IsOnline)
            {
                var musicFolders = await mediaFolderRepository.ListAsync(
                    folder => folder.Name == "Music", 1, 1, cancellationToken);
                var musicFolder = musicFolders.Items.FirstOrDefault();
                if (musicFolder == null)
                    throw new AppException("The Music media folder is not configured.", 500);
                uploadFolderId = musicFolder.Id;
            }

            var media = await mediaService.UploadMediaAsync(
                request.FileStream,
                request.FileName,
                uploadFolderId,
                existingEvent.IsOnline ? 2 : 1,
                cancellationToken
            );
            documentId = media.Id;
        }

        if (existingEvent.IsOnline && request.MusicSheetStream != null && !string.IsNullOrWhiteSpace(request.MusicSheetFileName))
        {
            var sheetFormatId = sheetExtension.ToLowerInvariant() switch
            {
                ".jpg" => 3,
                ".jpeg" => 4,
                ".png" => 5,
                _ => throw new AppException("Unsupported music sheet format.", 400)
            };
            var musicFolders = await mediaFolderRepository.ListAsync(folder => folder.Name == "Music", 1, 1, cancellationToken);
            var musicFolder = musicFolders.Items.FirstOrDefault();
            if (musicFolder == null)
                throw new AppException("The Music media folder is not configured.", 500);
            var sheetMedia = await mediaService.UploadMediaAsync(request.MusicSheetStream, request.MusicSheetFileName, musicFolder.Id, sheetFormatId, cancellationToken);
            musicSheetId = sheetMedia.Id;
        }

        var participant = new EventParticipant
        {
            Title = request.Title,
            Author = request.Author,
            UserId = request.UserId,
            EventId = request.EventId,
            DocumentId = documentId,
            Grade = request.Grade,
            MusicSheetId = musicSheetId
        };

        await eventParticipantRepository.AddAsync(participant, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return mapper.Map<EventParticipantViewModel>(participant);
    }

    public async Task<PagedResult<EventParticipantViewModel>> GetParticipantsByEventIdAsync(int eventId, int pageNumber, int pageSize, CancellationToken cancellationToken = default)
    {
        var pagedResult = await eventParticipantRepository.GetParticipantsByEventIdAsync(eventId, pageNumber, pageSize, cancellationToken);
        return mapper.Map<PagedResult<EventParticipantViewModel>>(pagedResult);
    }

    public async Task<PagedResult<EventParticipantViewModel>> GetParticipantsWithUserDetailsAsync(
        int jurorId,
        int eventId,
        int pageNumber,
        int pageSize,
        List<int>? schoolIds,
        string? search,
        int ageSort,
        CancellationToken cancellationToken = default)
    {
        var pagedResult = await eventParticipantRepository.GetParticipantsWithUserDetailsAsync(
            eventId, jurorId, pageNumber, pageSize, schoolIds, search, ageSort, cancellationToken);

        return mapper.Map<PagedResult<EventParticipantViewModel>>(pagedResult);
    }

    public async Task<bool> DeleteEventParticipantAsync(int id, CancellationToken cancellationToken = default)
    {
        var entity = await eventParticipantRepository.GetByIdAsync(id, cancellationToken);
        if (entity == null)
        {
            return false;
        }

        eventParticipantRepository.Remove(entity);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UpdateEventParticipantAsync(int id, UpdateEventParticipantRequest request, int currentUserId, CancellationToken cancellationToken = default)
    {
        var entity = await eventParticipantRepository.GetByIdAsync(id, cancellationToken);
        if (entity == null)
        {
            return false;
        }

        // Ownership check
        if (entity.UserId != currentUserId)
        {
            throw new AppException("You can only edit your own data.", 403);
        }

        entity.Title = request.Title;
        entity.Author = request.Author;
        entity.DocumentId = request.DocumentId;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IReadOnlyList<ParticipantResultViewModel>> GetMyParticipantResultsAsync(
        int eventId,
        int userId,
        CancellationToken cancellationToken = default)
    {
        var submissions = await eventParticipantRepository.GetMyParticipantsByEventIdAsync(
            userId, eventId, cancellationToken);
        if (submissions.Count == 0)
            return Array.Empty<ParticipantResultViewModel>();

        var scores = await scoringRepository.GetScoresByEventIdAsync(eventId);
        var averages = (scores?.AsEnumerable() ?? Enumerable.Empty<Scoring>())
            .GroupBy(s => s.EventParticipantId)
            .Select(g => new { EventParticipantId = g.Key, AverageScore = g.Average(s => s.Score) })
            .OrderByDescending(r => r.AverageScore)
            .ToList();

        var ranks = averages
            .Select((result, index) => new { result.EventParticipantId, Rank = index + 1 })
            .ToDictionary(x => x.EventParticipantId, x => x.Rank);
        var averageLookup = averages.ToDictionary(x => x.EventParticipantId, x => Math.Round(x.AverageScore, 2));

        return submissions.Select(participant => new ParticipantResultViewModel
        {
            EventParticipantId = participant.Id,
            DocumentId = participant.DocumentId,
            Rank = ranks.TryGetValue(participant.Id, out var rank) ? rank : null,
            Title = participant.Title,
            Author = participant.Author,
            UserName = participant.User.Name,
            UserLastName = participant.User.LastName,
            ProfilePictureId = participant.User.ProfilePictureMediaId,
            School = participant.User.School?.Name,
            AverageScore = averageLookup.TryGetValue(participant.Id, out var average) ? average : null
        }).ToList();
    }

    public async Task<IReadOnlyList<ParticipantResultViewModel>> GetParticipantResultsAsync(
    int eventId,
    CancellationToken cancellationToken = default)
    {
        var scores = await scoringRepository.GetScoresByEventIdAsync(eventId);

        if (scores is null || !scores.Any())
        {
            return Array.Empty<ParticipantResultViewModel>();
        }

        var results = scores
            .GroupBy(s => s.EventParticipantId)
            .Select(g => new
            {
                EventParticipantId = g.Key,
                AverageScore = g.Average(s => s.Score)
            })
            .ToList();

        var participantIds = results.Select(r => r.EventParticipantId).ToList();

        var participants = await eventParticipantRepository
            .GetParticipantsWithUserDetailsByIdsAsync(participantIds, cancellationToken);

        var participantLookup = participants.ToDictionary(p => p.Id);

        return results
            .Where(r => participantLookup.ContainsKey(r.EventParticipantId))
            .Select(r =>
            {
                var participant = participantLookup[r.EventParticipantId];

                return new ParticipantResultViewModel
                {
                    Title = participant.Title,
                    Author = participant.Author,
                    UserName = participant.User.Name,                
                    UserLastName = participant.User.LastName,
                    School = participant.User?.School?.Name,
                    ProfilePictureId = participant.User.ProfilePictureMediaId,
                    AverageScore = Math.Round(r.AverageScore, 2)
                };
            })
            .OrderByDescending(r => r.AverageScore)   // optional: ranked by score
            .ToList();
    }
}
