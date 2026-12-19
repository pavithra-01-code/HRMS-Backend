#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Designation", Schema = "org")]
[Index("PublicId", Name = "UX_org_Designation_PublicId", IsUnique = true)]
public partial class Designation
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string? Code { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public int? Level { get; set; }

    public bool IsLead { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("Designations")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Designation")]
    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    [InverseProperty("Designation")]
    public virtual ICollection<ExpenseCategoryDesignation> ExpenseCategoryDesignations { get; set; } = new List<ExpenseCategoryDesignation>();

    [InverseProperty("Designation")]
    public virtual ICollection<InductionChecklistTemplate> InductionChecklistTemplates { get; set; } = new List<InductionChecklistTemplate>();

    [InverseProperty("Designation")]
    public virtual ICollection<JobPosting> JobPostings { get; set; } = new List<JobPosting>();

    [InverseProperty("Designation")]
    public virtual ICollection<Kpi> Kpis { get; set; } = new List<Kpi>();

    [InverseProperty("Designation")]
    public virtual ICollection<LeavePolicyAssignment> LeavePolicyAssignments { get; set; } = new List<LeavePolicyAssignment>();

    [InverseProperty("Designation")]
    public virtual ICollection<OfferLetter> OfferLetters { get; set; } = new List<OfferLetter>();

    [InverseProperty("FromDesignation")]
    public virtual ICollection<Promotion> PromotionFromDesignations { get; set; } = new List<Promotion>();

    [InverseProperty("ToDesignation")]
    public virtual ICollection<Promotion> PromotionToDesignations { get; set; } = new List<Promotion>();

    [InverseProperty("Designation")]
    public virtual ICollection<SalaryStructure> SalaryStructures { get; set; } = new List<SalaryStructure>();

    [InverseProperty("TargetDesignation")]
    public virtual ICollection<Survey> Surveys { get; set; } = new List<Survey>();

    [InverseProperty("Designation")]
    public virtual ICollection<WorkCalendarAssignment> WorkCalendarAssignments { get; set; } = new List<WorkCalendarAssignment>();
}
