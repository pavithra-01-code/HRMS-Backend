#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("Branch", Schema = "org")]
[Index("PublicId", Name = "UX_org_Branch_PublicId", IsUnique = true)]
public partial class Branch
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(30)]
    public string? Code { get; set; }

    [StringLength(200)]
    public string Name { get; set; } = null!;

    [StringLength(200)]
    public string? AddressLine1 { get; set; }

    [StringLength(200)]
    public string? AddressLine2 { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [StringLength(100)]
    public string? State { get; set; }

    [StringLength(20)]
    public string? PostalCode { get; set; }

    [StringLength(100)]
    public string? Country { get; set; }

    [StringLength(2)]
    public string? CountryCode { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    [StringLength(256)]
    public string? Email { get; set; }

    [StringLength(64)]
    public string? TimeZoneId { get; set; }

    [Column(TypeName = "decimal(9, 6)")]
    public decimal? Latitude { get; set; }

    [Column(TypeName = "decimal(9, 6)")]
    public decimal? Longitude { get; set; }

    public int? GeoFenceRadiusMeters { get; set; }

    public bool IsHeadOffice { get; set; }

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

    [InverseProperty("TargetBranch")]
    public virtual ICollection<Announcement> Announcements { get; set; } = new List<Announcement>();

    [InverseProperty("Branch")]
    public virtual ICollection<Asset> Assets { get; set; } = new List<Asset>();

    [InverseProperty("Branch")]
    public virtual ICollection<BiometricDevice> BiometricDevices { get; set; } = new List<BiometricDevice>();

    [ForeignKey("CompanyId")]
    [InverseProperty("Branches")]
    public virtual Company Company { get; set; } = null!;

    [InverseProperty("Branch")]
    public virtual ICollection<Employee> Employees { get; set; } = new List<Employee>();

    [InverseProperty("Branch")]
    public virtual ICollection<Holiday> Holidays { get; set; } = new List<Holiday>();

    [InverseProperty("Branch")]
    public virtual ICollection<JobPosting> JobPostings { get; set; } = new List<JobPosting>();

    [InverseProperty("Branch")]
    public virtual ICollection<LeavePolicyAssignment> LeavePolicyAssignments { get; set; } = new List<LeavePolicyAssignment>();

    [InverseProperty("Branch")]
    public virtual ICollection<SalaryStructure> SalaryStructures { get; set; } = new List<SalaryStructure>();

    [InverseProperty("FromBranch")]
    public virtual ICollection<Transfer> TransferFromBranches { get; set; } = new List<Transfer>();

    [InverseProperty("ToBranch")]
    public virtual ICollection<Transfer> TransferToBranches { get; set; } = new List<Transfer>();

    [InverseProperty("Branch")]
    public virtual ICollection<WorkCalendarAssignment> WorkCalendarAssignments { get; set; } = new List<WorkCalendarAssignment>();

    [InverseProperty("Branch")]
    public virtual ICollection<WorkCalendar> WorkCalendars { get; set; } = new List<WorkCalendar>();
}
