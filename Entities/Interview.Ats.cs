using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Hrms.Entities;

public partial class Interview
{
    public virtual ICollection<InterviewPanelMember> PanelMembers { get; set; } = new List<InterviewPanelMember>();

    [StringLength(500)] public string? MeetingLink { get; set; }
    [StringLength(2000)] public string? Instructions { get; set; }
    [StringLength(40)] public string? StageName { get; set; }
    [StringLength(300)] public string? PanelNames { get; set; }
    public long? JobApplicationId { get; set; }
    public DateTime? FeedbackDueAt { get; set; }
    public DateTime? FeedbackSubmittedAt { get; set; }
    [StringLength(2000)] public string? Strengths { get; set; }
    [StringLength(2000)] public string? Weaknesses { get; set; }
    [StringLength(40)] public string? Recommendation { get; set; }
}
