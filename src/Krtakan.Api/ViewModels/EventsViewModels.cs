namespace Krtakan.Api.ViewModels;

public class EventsViewModels
{
    public class SignUpFormViewModel
    {
        public required string Title { get; set; }
        public required string Author { get; set; }
        public required int EventId { get; set; }
        public IFormFile? File { get; set; }
        [System.ComponentModel.DataAnnotations.Range(1, int.MaxValue)]
        public int Grade { get; set; }
        public IFormFile? MusicSheet { get; set; }
    }

    public class GetParticipantsDetailsRequest
    {
        public required int PageNumber { get; set; }
        public required int PageSize { get; set; }
        public List<int>? SchoolIds { get; set; }
        public string? Search { get; set; }
        // 0 = none, 1 = youngest to oldest, 2 = oldest to youngest.
        public int AgeSort { get; set; }
    }
}
