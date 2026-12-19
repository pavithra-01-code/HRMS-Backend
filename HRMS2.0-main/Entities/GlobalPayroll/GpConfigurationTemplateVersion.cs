#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities.GlobalPayroll;

[Table("ConfigurationTemplateVersion", Schema = "gp")]
[Index(nameof(PublicId), Name = "UX_gp_ConfigTemplateVersion_PublicId", IsUnique = true)]
public class GpConfigurationTemplateVersion
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    public long TemplateId { get; set; }

    public long CountryPackVersionId { get; set; }

    [StringLength(40)]
    public string VersionLabel { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = "Draft";

    public DateOnly? EffectiveFrom { get; set; }

    public DateOnly? EffectiveTo { get; set; }

    public bool IsImmutable { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ValidatedDate { get; set; }

    public long? ValidatedBy { get; set; }

    [Precision(3)]
    public DateTime? ApprovedDate { get; set; }

    public long? ApprovedBy { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    public long? PublishedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    public bool IsDeleted { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey(nameof(TemplateId))]
    [InverseProperty(nameof(GpConfigurationTemplate.Versions))]
    public virtual GpConfigurationTemplate Template { get; set; } = null!;

    [ForeignKey(nameof(CountryPackVersionId))]
    public virtual GpCountryPackVersion CountryPackVersion { get; set; } = null!;

    [InverseProperty(nameof(GpTemplateConfigurationSection.Version))]
    public virtual ICollection<GpTemplateConfigurationSection> ConfigurationSections { get; set; } =
        new List<GpTemplateConfigurationSection>();

    [InverseProperty(nameof(GpTemplateComponent.Version))]
    public virtual ICollection<GpTemplateComponent> Components { get; set; } = new List<GpTemplateComponent>();

    [InverseProperty(nameof(GpTemplateFormulaMapping.Version))]
    public virtual ICollection<GpTemplateFormulaMapping> FormulaMappings { get; set; } =
        new List<GpTemplateFormulaMapping>();

    [InverseProperty(nameof(GpTemplateSalaryStructure.Version))]
    public virtual ICollection<GpTemplateSalaryStructure> SalaryStructures { get; set; } =
        new List<GpTemplateSalaryStructure>();

    [InverseProperty(nameof(GpTemplatePolicyMapping.Version))]
    public virtual ICollection<GpTemplatePolicyMapping> PolicyMappings { get; set; } =
        new List<GpTemplatePolicyMapping>();

    [InverseProperty(nameof(GpTemplateEligibilityRule.Version))]
    public virtual ICollection<GpTemplateEligibilityRule> EligibilityRules { get; set; } =
        new List<GpTemplateEligibilityRule>();

    [InverseProperty(nameof(GpTemplateLegalEntityAssignment.Version))]
    public virtual ICollection<GpTemplateLegalEntityAssignment> Assignments { get; set; } =
        new List<GpTemplateLegalEntityAssignment>();
}
