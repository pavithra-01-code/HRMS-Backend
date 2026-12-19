#nullable enable
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.DBContext;

public partial class HrmsDbContext
{
    public virtual DbSet<CompanyTaxRoute> CompanyTaxRoutes { get; set; } = null!;
    public virtual DbSet<GlobalTaxProgram> GlobalTaxPrograms { get; set; } = null!;
    public virtual DbSet<GlobalTaxCountry> GlobalTaxCountries { get; set; } = null!;
    public virtual DbSet<GlobalTaxJurisdiction> GlobalTaxJurisdictions { get; set; } = null!;
    public virtual DbSet<GlobalTaxSourceReference> GlobalTaxSourceReferences { get; set; } = null!;
    public virtual DbSet<GlobalTaxApprovalHistory> GlobalTaxApprovalHistories { get; set; } = null!;
    public virtual DbSet<CompanyTaxConfiguration> CompanyTaxConfigurations { get; set; } = null!;
    public virtual DbSet<GlobalTaxPeriod> GlobalTaxPeriods { get; set; } = null!;
    public virtual DbSet<GlobalTaxFrameworkVersion> GlobalTaxFrameworkVersions { get; set; } = null!;
    public virtual DbSet<GlobalTaxRuleSet> GlobalTaxRuleSets { get; set; } = null!;
    public virtual DbSet<GlobalTaxRuleSetVersion> GlobalTaxRuleSetVersions { get; set; } = null!;
    public virtual DbSet<GlobalTaxBracket> GlobalTaxBrackets { get; set; } = null!;
    public virtual DbSet<GlobalTaxEarningTreatment> GlobalTaxEarningTreatments { get; set; } = null!;
    public virtual DbSet<CompanyTaxRegistration> CompanyTaxRegistrations { get; set; } = null!;
    public virtual DbSet<IndiaTaxStatutoryParameter> IndiaTaxStatutoryParameters { get; set; } = null!;
    public virtual DbSet<IndiaTaxDeductionCategory> IndiaTaxDeductionCategories { get; set; } = null!;
    public virtual DbSet<EmployeeTaxElectionV2> EmployeeTaxElectionsV2 { get; set; } = null!;
    public virtual DbSet<EmployeeTaxDeclarationV2> EmployeeTaxDeclarationsV2 { get; set; } = null!;
    public virtual DbSet<EmployeeTaxDeclarationItemV2> EmployeeTaxDeclarationItemsV2 { get; set; } = null!;
    public virtual DbSet<EmployeePreviousEmployerTaxV2> EmployeePreviousEmployerTaxesV2 { get; set; } = null!;
    public virtual DbSet<IndiaTaxCalculationSnapshotV2> IndiaTaxCalculationSnapshotsV2 { get; set; } = null!;
    public virtual DbSet<IndiaTaxShadowComparison> IndiaTaxShadowComparisons { get; set; } = null!;
    public virtual DbSet<UsFitWithholdingTableSet> UsFitWithholdingTableSets { get; set; } = null!;
    public virtual DbSet<EmployeeFormW4> EmployeeFormW4s { get; set; } = null!;
    public virtual DbSet<UsFitEarningTreatment> UsFitEarningTreatments { get; set; } = null!;
    public virtual DbSet<UsFitCalculationSnapshot> UsFitCalculationSnapshots { get; set; } = null!;
    public virtual DbSet<MauritiusPayeRuleConfig> MauritiusPayeRuleConfigs { get; set; } = null!;
    public virtual DbSet<EmployeeMauritiusEdf> EmployeeMauritiusEdfs { get; set; } = null!;
    public virtual DbSet<MauritiusEmployeeResidency> MauritiusEmployeeResidencies { get; set; } = null!;
    public virtual DbSet<MauritiusPayeEarningTreatment> MauritiusPayeEarningTreatments { get; set; } = null!;
    public virtual DbSet<MauritiusPayeCalculationSnapshot> MauritiusPayeCalculationSnapshots { get; set; } = null!;
    public virtual DbSet<MauritiusPayeReturnExport> MauritiusPayeReturnExports { get; set; } = null!;
    public virtual DbSet<UaeStatutoryRuleConfig> UaeStatutoryRuleConfigs { get; set; } = null!;
    public virtual DbSet<UaeEmployeeStatutoryProfile> UaeEmployeeStatutoryProfiles { get; set; } = null!;
    public virtual DbSet<UaeContributionSalaryComponent> UaeContributionSalaryComponents { get; set; } = null!;
    public virtual DbSet<UaeStatutoryCalculationSnapshot> UaeStatutoryCalculationSnapshots { get; set; } = null!;
    public virtual DbSet<UaeGratuitySettlement> UaeGratuitySettlements { get; set; } = null!;

    // Global Tax Configuration workspace (`tax` schema) — isolated from India TDS V1
    public virtual DbSet<TaxConfigRecord> TaxConfigRecords { get; set; } = null!;
    public virtual DbSet<TaxAuditEvent> TaxAuditEvents { get; set; } = null!;
    public virtual DbSet<TaxRuleVersionRecord> TaxRuleVersionRecords { get; set; } = null!;
    // Phase F — snapshot / calculation / ledger foundation (no country formulas)
    public virtual DbSet<TaxPublishedConfigurationSnapshot> TaxPublishedConfigurationSnapshots { get; set; } = null!;
    public virtual DbSet<TaxCalculationRecord> TaxCalculations { get; set; } = null!;
    public virtual DbSet<TaxCalculationSnapshotRecord> TaxCalculationSnapshots { get; set; } = null!;
    public virtual DbSet<TaxLedgerEntryRecord> TaxLedgerEntries { get; set; } = null!;
    // Phase I/J/K — payroll integration / UAT / rollout (isolated; no India TDS V1 writes)
    public virtual DbSet<PayrollTaxIntegrationRun> PayrollTaxIntegrationRuns { get; set; } = null!;
    public virtual DbSet<PayrollTaxIntegrationEmployee> PayrollTaxIntegrationEmployees { get; set; } = null!;
    public virtual DbSet<PayrollTaxActivation> PayrollTaxActivations { get; set; } = null!;
    public virtual DbSet<PayrollTaxUatSession> PayrollTaxUatSessions { get; set; } = null!;
    public virtual DbSet<PayrollTaxIntegrationAudit> PayrollTaxIntegrationAudits { get; set; } = null!;
}
