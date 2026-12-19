#nullable enable
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

/// <summary>
/// Global Payroll Configuration Hub (`gp` schema). Additive and isolated from India V1 `pay` run tables.
/// Note: <see cref="HrmsDbContext.GlobalPayroll"/> already maps legal-entity structure under `pay`.
/// </summary>
public partial class HrmsDbContext
{
    public virtual DbSet<OrganizationGroup> OrganizationGroups { get; set; }
    public virtual DbSet<CountryRegion> CountryRegions { get; set; }
    public virtual DbSet<GpOrganization> GpOrganizations { get; set; }
    public virtual DbSet<GpCountryPack> GpCountryPacks { get; set; }
    public virtual DbSet<GpCountryPackVersion> GpCountryPackVersions { get; set; }
    public virtual DbSet<GpCountryPackConfigurationSection> GpCountryPackConfigurationSections { get; set; }
    public virtual DbSet<GpCountryPackAssignment> GpCountryPackAssignments { get; set; }
    public virtual DbSet<GpCountryPackActivity> GpCountryPackActivities { get; set; }
    public virtual DbSet<GpLegalEntity> GpLegalEntities { get; set; }
    public virtual DbSet<GpEntityConfigurationSection> GpEntityConfigurationSections { get; set; }
    public virtual DbSet<GpOrganizationActivity> GpOrganizationActivities { get; set; }
    public virtual DbSet<GpConfigurationTemplate> GpConfigurationTemplates { get; set; }
    public virtual DbSet<GpConfigurationTemplateVersion> GpConfigurationTemplateVersions { get; set; }
    public virtual DbSet<GpTemplateConfigurationSection> GpTemplateConfigurationSections { get; set; }
    public virtual DbSet<GpTemplateComponent> GpTemplateComponents { get; set; }
    public virtual DbSet<GpTemplateFormulaMapping> GpTemplateFormulaMappings { get; set; }
    public virtual DbSet<GpTemplateSalaryStructure> GpTemplateSalaryStructures { get; set; }
    public virtual DbSet<GpTemplatePolicyMapping> GpTemplatePolicyMappings { get; set; }
    public virtual DbSet<GpTemplateEligibilityRule> GpTemplateEligibilityRules { get; set; }
    public virtual DbSet<GpTemplateLegalEntityAssignment> GpTemplateLegalEntityAssignments { get; set; }
    public virtual DbSet<GpTemplateActivity> GpTemplateActivities { get; set; }
    public virtual DbSet<GpPayrollConfigurationProfile> GpPayrollConfigurationProfiles { get; set; }
    public virtual DbSet<GpPayrollConfigurationProfileActivity> GpPayrollConfigurationProfileActivities { get; set; }
    public virtual DbSet<GpCalculationSettings> GpCalculationSettings { get; set; }
    public virtual DbSet<GpCalculationSettingsVersion> GpCalculationSettingsVersions { get; set; }
    public virtual DbSet<GpCalculationSettingsActivity> GpCalculationSettingsActivities { get; set; }
    public virtual DbSet<GpPayslipTemplate> GpPayslipTemplates { get; set; }
    public virtual DbSet<GpPayslipTemplateVersion> GpPayslipTemplateVersions { get; set; }
    public virtual DbSet<GpPayslipTemplateActivity> GpPayslipTemplateActivities { get; set; }
    public virtual DbSet<GpPayrollComponent> GpPayrollComponents { get; set; }
    public virtual DbSet<GpPayrollComponentVersion> GpPayrollComponentVersions { get; set; }
    public virtual DbSet<GpPayrollComponentActivity> GpPayrollComponentActivities { get; set; }
    public virtual DbSet<GpPayrollFormula> GpPayrollFormulas { get; set; }
    public virtual DbSet<GpPayrollFormulaVersion> GpPayrollFormulaVersions { get; set; }
    public virtual DbSet<GpPayrollFormulaTestCase> GpPayrollFormulaTestCases { get; set; }
    public virtual DbSet<GpPayrollFormulaDependency> GpPayrollFormulaDependencies { get; set; }
    public virtual DbSet<GpPayrollFormulaActivity> GpPayrollFormulaActivities { get; set; }
    public virtual DbSet<GpStatutoryRule> GpStatutoryRules { get; set; }
    public virtual DbSet<GpStatutoryRuleVersion> GpStatutoryRuleVersions { get; set; }
    public virtual DbSet<GpStatutoryRuleActivity> GpStatutoryRuleActivities { get; set; }
    public virtual DbSet<GpPayrollPolicy> GpPayrollPolicies { get; set; }
    public virtual DbSet<GpPayrollPolicyVersion> GpPayrollPolicyVersions { get; set; }
    public virtual DbSet<GpPayrollPolicyActivity> GpPayrollPolicyActivities { get; set; }
    public virtual DbSet<GpSalaryStructure> GpSalaryStructures { get; set; }
    public virtual DbSet<GpSalaryStructureVersion> GpSalaryStructureVersions { get; set; }
    public virtual DbSet<GpSalaryStructureLine> GpSalaryStructureLines { get; set; }
    public virtual DbSet<GpSalaryStructureActivity> GpSalaryStructureActivities { get; set; }
    public virtual DbSet<GpEmployeePayrollProfile> GpEmployeePayrollProfiles { get; set; }
    public virtual DbSet<GpEmployeePayrollComponentOverride> GpEmployeePayrollComponentOverrides { get; set; }
    public virtual DbSet<GpEmployeePayrollProfileActivity> GpEmployeePayrollProfileActivities { get; set; }
    public virtual DbSet<GpEmployeePayrollImportBatch> GpEmployeePayrollImportBatches { get; set; }
    public virtual DbSet<GpTimeMastersMapping> GpTimeMastersMappings { get; set; }
    public virtual DbSet<GpTimeMastersMappingActivity> GpTimeMastersMappingActivities { get; set; }
    public virtual DbSet<GpPayrollCalculationResult> GpPayrollCalculationResults { get; set; }
    public virtual DbSet<GpPayrollRun> GpPayrollRuns { get; set; }
    public virtual DbSet<GpPayrollRunLine> GpPayrollRunLines { get; set; }
    public virtual DbSet<GpPayrollRunActivity> GpPayrollRunActivities { get; set; }
    public virtual DbSet<GpPayslip> GpPayslips { get; set; }
    public virtual DbSet<GpDemoPackageInstallation> GpDemoPackageInstallations { get; set; }
    public virtual DbSet<GpEmployeePtPeriodAccount> GpEmployeePtPeriodAccounts { get; set; }
}
