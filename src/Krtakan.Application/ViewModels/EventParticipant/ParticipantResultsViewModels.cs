namespace Krtakan.Api.ViewModels;

public class ParticipantResultViewModel
{
    public int EventParticipantId { get; set; }
    public int? DocumentId { get; set; }
    public int? Rank { get; set; }
    public string Title { get; set; }
    public string Author { get; set; }
    public string UserName { get; set; }
    public string UserLastName { get; set; }
    public int? ProfilePictureId { get; set; }
    public string School { get; set; }
    public decimal? AverageScore { get; set; }
}
