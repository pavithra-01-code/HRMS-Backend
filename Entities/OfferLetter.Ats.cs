namespace Hrms.Entities;

public partial class OfferLetter
{
    public long? JobApplicationId { get; set; }
    [System.ComponentModel.DataAnnotations.StringLength(30)]
    public string? CandidateResponse { get; set; }
    public string? BreakupJson { get; set; }
    public int RevisionNumber { get; set; } = 1;
}
