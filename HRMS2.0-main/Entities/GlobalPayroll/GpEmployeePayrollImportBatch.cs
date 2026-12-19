#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("EmployeePayrollImportBatch", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_EmpPayrollImportBatch_PublicId", IsUnique = true)]
public class GpEmployeePayrollImportBatch
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long? OrganizationId { get; set; }

    public long? LegalEntityId { get; set; }

    public long? ConfigurationProfileId { get; set; }

    [StringLength(2)]
    public string CountryCode { get; set; } = "IN";

    [StringLength(260)]
    public string FileName { get; set; } = "";

    [StringLength(30)]
    public string Status { get; set; } = "Preview";

    public int TotalRows { get; set; }

    public int ValidRows { get; set; }

    public int ErrorRows { get; set; }

    public int ImportedRows { get; set; }

    /// <summary>Preview / result rows JSON (no full bank account numbers).</summary>
    public string? ResultsJson { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ConfirmedDate { get; set; }

    public long? ConfirmedBy { get; set; }

    public bool IsDeleted { get; set; }
}
