#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("AttendanceRequestSetting", Schema = "att")]
public class AttendanceRequestSetting
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(40)]
    public string RequestType { get; set; } = "";

    public bool IsEnabled { get; set; } = true;

    public int? BeforeValue { get; set; }

    [StringLength(10)]
    public string? BeforeUnit { get; set; }

    public int? AfterDays { get; set; }

    public DateTime CreatedDate { get; set; }

    public DateTime? ModifiedDate { get; set; }

    public bool IsDeleted { get; set; }
}

[Table("VendorPunchQueue", Schema = "att")]
public class VendorPunchQueueItem
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(40)]
    public string EmployeeCode { get; set; } = "";

    public DateTime PunchTime { get; set; }

    [StringLength(10)]
    public string PunchType { get; set; } = "IN";

    [StringLength(20)]
    public string Status { get; set; } = "Queued";

    [StringLength(400)]
    public string? Error { get; set; }

    public DateTime CreatedDate { get; set; }

    public DateTime? ProcessedDate { get; set; }
}

[Table("CandidateScreening", Schema = "onb")]
public class CandidateScreening
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long InvitationId { get; set; }

    [StringLength(40)]
    public string CheckType { get; set; } = "Identity";

    [StringLength(20)]
    public string Status { get; set; } = "Queued";

    [StringLength(1000)]
    public string? Summary { get; set; }

    public DateTime CreatedDate { get; set; }

    public DateTime? CompletedDate { get; set; }
}

[Table("WorkforceOperation", Schema = "emp")]
public class WorkforceOperation
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? EmployeeId { get; set; }

    [StringLength(40)]
    public string OperationType { get; set; } = "AttendanceCorrection";

    public DateOnly OperationDate { get; set; }

    [StringLength(20)]
    public string Status { get; set; } = "Pending";

    [StringLength(500)]
    public string Reason { get; set; } = "";

    public DateTime CreatedDate { get; set; }
}
