#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Department", Schema = "org")]
[Index("PublicId", Name = "UX_org_Department_PublicId", IsUnique = true)]
public partial class Department
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string? Code { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    public long? ParentDepartmentId { get; set; }

    public long? HeadEmployeeId { get; set; }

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

    [InverseProperty("TargetDepartment")]
    public virtual ICollection<Announcement> Announcements { get; set; } = new List<Announcement>();

    [InverseProperty("ResponsibleDepartment")]
    public virtual ICollection<AssetCategory> AssetCategories { get; set; } = new List<AssetCategory>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Departments")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Department")]
    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    [ForeignKey("HeadEmployeeId")]
    [InverseProperty("Departments")]
    public virtual Employee? HeadEmployee { get; set; }

    [InverseProperty("Department")]
    public virtual ICollection<HolidayDepartment> HolidayDepartments { get; set; } = new List<HolidayDepartment>();

    [InverseProperty("AssignedDepartment")]
    public virtual ICollection<InductionChecklistItem> InductionChecklistItems { get; set; } = new List<InductionChecklistItem>();

    [InverseProperty("AssignedDepartment")]
    public virtual ICollection<InductionChecklistTemplateItem> InductionChecklistTemplateItems { get; set; } = new List<InductionChecklistTemplateItem>();

    [InverseProperty("Department")]
    public virtual ICollection<InductionChecklistTemplate> InductionChecklistTemplates { get; set; } = new List<InductionChecklistTemplate>();

    [InverseProperty("ParentDepartment")]
    public virtual ICollection<Department> InverseParentDepartment { get; set; } = new List<Department>();

    [InverseProperty("Department")]
    public virtual ICollection<JobPosting> JobPostings { get; set; } = new List<JobPosting>();

    [InverseProperty("Department")]
    public virtual ICollection<Kpi> Kpis { get; set; } = new List<Kpi>();

    [InverseProperty("Department")]
    public virtual ICollection<LeavePolicyAssignment> LeavePolicyAssignments { get; set; } = new List<LeavePolicyAssignment>();

    [InverseProperty("Department")]
    public virtual ICollection<OfferLetter> OfferLetters { get; set; } = new List<OfferLetter>();

    [ForeignKey("ParentDepartmentId")]
    [InverseProperty("InverseParentDepartment")]
    public virtual Department? ParentDepartment { get; set; }

    [InverseProperty("Department")]
    public virtual ICollection<SalaryStructure> SalaryStructures { get; set; } = new List<SalaryStructure>();

    [InverseProperty("TargetDepartment")]
    public virtual ICollection<Survey> Surveys { get; set; } = new List<Survey>();

    [InverseProperty("FromDepartment")]
    public virtual ICollection<Transfer> TransferFromDepartments { get; set; } = new List<Transfer>();

    [InverseProperty("ToDepartment")]
    public virtual ICollection<Transfer> TransferToDepartments { get; set; } = new List<Transfer>();

    [InverseProperty("Department")]
    public virtual ICollection<WorkCalendarAssignment> WorkCalendarAssignments { get; set; } = new List<WorkCalendarAssignment>();
}
