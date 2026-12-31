using AutoMapper;
using Krtakan.Domain.Entities;
using Krtakan.Application.ViewModels.Event;
using Krtakan.Application.ViewModels.EventParticipant;
using Krtakan.Domain.Common;

namespace Krtakan.Application.Mapping;

public class EventProfile : Profile
{
    public EventProfile()
    {
        CreateMap<Event, EventViewModel>()
    .ConstructUsing(src => new EventViewModel(
        src.Id,
        src.Name,
        src.Description,
        src.StartDate,
        src.EndDate,
        src.MinBirthDate,
        src.MaxBirthDate,
        null,
        null,
        null,
        null,
        src.IsOnline
    ));
        CreateMap<PagedResult<Event>, PagedResult<EventViewModel>>()
            .ForMember(dest => dest.Items, opt => opt.MapFrom(src => src.Items));
        CreateMap<PagedResult<EventParticipant>, PagedResult<EventParticipantViewModel>>()
            .ForMember(dest => dest.Items, opt => opt.MapFrom(src => src.Items));
        CreateMap<EventParticipant, EventParticipantViewModel>()
            .ForMember(dest => dest.FullName, opt => opt.MapFrom(src => src.User.Name + " " + src.User.LastName))
            .ForMember(dest => dest.Email, opt => opt.MapFrom(src => src.User.Email))
            .ForMember(dest => dest.ProfilePictureMediaId, opt => opt.MapFrom(src => src.User.ProfilePictureMediaId))
            .ForMember(dest => dest.Score,
                        opt => opt.MapFrom(src => src.Scorings
                        .Select(s => (decimal?)s.Score)
                        .FirstOrDefault()))
            .ForMember(s => s.School, opt => opt.MapFrom(src => src.User.School.Name))
            .ForMember(s => s.BirthDate, opt => opt.MapFrom(src => src.User.BirthDate));
    }
}
