#nullable enable

namespace Hrms.Entities;

public partial class EmployeeReferral
{
    public string? Relationship { get; set; }

    public long? JobRequisitionId { get; set; }

    public long? JobApplicationId { get; set; }
}
