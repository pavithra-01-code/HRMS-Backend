#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Hrms.Entities;

[Table("UaeStatutoryRuleConfig", Schema = "pay")]
public class UaeStatutoryRuleConfig
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long? CompanyId { get; set; }
    [StringLength(40)] public string ConfigCode { get; set; } = "";
    [StringLength(40)] public string AuthorityCode { get; set; } = "GPSSA";
    [StringLength(40)] public string JurisdictionCode { get; set; } = "AE-NAT";
    [StringLength(500)] public string SourceUrl { get; set; } = "";
    [StringLength(300)] public string? LegalReference { get; set; }
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public bool RequiresLegalReview { get; set; } = true;
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string ParametersJson { get; set; } = "{}";
    [StringLength(2000)] public string? Notes { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("UaeEmployeeStatutoryProfile", Schema = "pay")]
public class UaeEmployeeStatutoryProfile
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(40)] public string EmirateCode { get; set; } = "";
    [StringLength(40)] public string JurisdictionCode { get; set; } = "";
    [StringLength(3)] public string NationalityCode { get; set; } = "";
    [StringLength(30)] public string EmployerSector { get; set; } = "Private";
    [StringLength(40)] public string AuthorityCode { get; set; } = "";
    [StringLength(40)] public string PensionCohort { get; set; } = "Unknown";
    public DateOnly? FirstInsuredDate { get; set; }
    [StringLength(100)] public string? PensionRegistrationRef { get; set; }
    [StringLength(4)] public string? RegistrationLast4 { get; set; }
    [StringLength(3)] public string? GccHomeCountryCode { get; set; }
    [StringLength(100)] public string? GccRegistrationRef { get; set; }
    [StringLength(40)] public string EndOfServiceRegime { get; set; } = "Awaiting";
    [StringLength(150)] public string? SavingsFundProvider { get; set; }
    public DateOnly? SavingsEnrollmentDate { get; set; }
    public bool IsEmployerEnrolledInSavings { get; set; }
    public bool IsEmployeeInSavingsScheme { get; set; }
    [StringLength(30)] public string EmploymentPattern { get; set; } = "FullTime";
    [Column(TypeName = "decimal(9,4)")] public decimal? WorkingHoursFraction { get; set; }
    [StringLength(30)] public string Status { get; set; } = "Draft";
    [StringLength(200)] public string? EvidenceRef { get; set; }
    public long? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? SnapshotJson { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("UaeContributionSalaryComponent", Schema = "pay")]
public class UaeContributionSalaryComponent
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    [StringLength(50)] public string ComponentCode { get; set; } = "";
    public bool IncludeInContributionSalary { get; set; } = true;
    [StringLength(200)] public string? SourceReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    [StringLength(30)] public string ApprovalStatus { get; set; } = "Draft";
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("UaeStatutoryCalculationSnapshot", Schema = "pay")]
public class UaeStatutoryCalculationSnapshot
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    [StringLength(50)] public string ProgramCode { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public Guid? RuleConfigPublicId { get; set; }
    public Guid? ProfilePublicId { get; set; }
    public bool IsPreview { get; set; } = true;
    [Column(TypeName = "decimal(18,2)")] public decimal EmployeeAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal EmployerAmount { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal GovernmentSupport { get; set; }
    public string? TraceJson { get; set; }
    public string? ResultJson { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}

[Table("UaeGratuitySettlement", Schema = "pay")]
public class UaeGratuitySettlement
{
    [Key] public long Id { get; set; }
    public Guid PublicId { get; set; }
    public long CompanyId { get; set; }
    public long EmployeeId { get; set; }
    public DateOnly ServiceFrom { get; set; }
    public DateOnly ServiceTo { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal AmountPaid { get; set; }
    [Column(TypeName = "decimal(18,2)")] public decimal BasicWageUsed { get; set; }
    [StringLength(200)] public string? EvidenceRef { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool IsDeleted { get; set; }
}
