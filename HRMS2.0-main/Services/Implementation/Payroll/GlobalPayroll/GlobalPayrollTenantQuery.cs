#nullable enable
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Explicit company scoping for Global Payroll. Never rely on EF tenant filters alone —
/// system admins bypass those filters and would otherwise see cross-tenant rows.
/// </summary>
public static class GlobalPayrollTenantQuery
{
    public static IQueryable<GpOrganization> Organizations(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpOrganizations.IgnoreQueryFilters()
            .Where(o => !o.IsDeleted && o.CompanyId == scope.CompanyId);

    public static IQueryable<GpLegalEntity> LegalEntities(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpLegalEntities.IgnoreQueryFilters()
            .Where(e => !e.IsDeleted && e.CompanyId == scope.CompanyId);

    /// <summary>
    /// Company-scoped legal entities narrowed to the session legal entity for non-admins.
    /// Does not silently fall back to company-wide access when LegalEntityId is missing.
    /// </summary>
    public static IQueryable<GpLegalEntity> LegalEntitiesForSession(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope,
        ICurrentUserService currentUser)
    {
        var query = LegalEntities(db, scope);
        if (currentUser.IsSystemAdmin)
            return query;
        if (currentUser.LegalEntityId is long sessionLeId)
            return query.Where(e => e.Id == sessionLeId);
        return query.Where(_ => false);
    }

    /// <summary>Applies session LE filter to company-scoped rows that carry LegalEntityId.</summary>
    public static IQueryable<T> ForSessionLegalEntity<T>(
        IQueryable<T> query,
        ICurrentUserService currentUser,
        System.Linq.Expressions.Expression<Func<T, long>> legalEntityIdSelector)
    {
        if (currentUser.IsSystemAdmin)
            return query;
        if (currentUser.LegalEntityId is not long sessionLeId)
            return query.Where(_ => false);

        var parameter = legalEntityIdSelector.Parameters[0];
        var body = System.Linq.Expressions.Expression.Equal(
            legalEntityIdSelector.Body,
            System.Linq.Expressions.Expression.Constant(sessionLeId));
        var predicate = System.Linq.Expressions.Expression.Lambda<Func<T, bool>>(body, parameter);
        return query.Where(predicate);
    }

    /// <summary>
    /// Loads a company-scoped legal entity by public id and enforces the session entity binding.
    /// </summary>
    public static async Task<GpLegalEntity> RequireLegalEntityAsync(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope,
        ICurrentUserService currentUser,
        Guid publicId,
        CancellationToken ct)
    {
        var entity = await LegalEntities(db, scope)
            .FirstOrDefaultAsync(e => e.PublicId == publicId, ct)
            ?? throw new KeyNotFoundException("Legal entity was not found.");
        LegalEntityScope.EnsureAuthorized(currentUser, entity.CompanyId, entity.Id);
        return entity;
    }

    public static IQueryable<GpOrganizationActivity> OrganizationActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpOrganizationActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollConfigurationProfile> ConfigurationProfiles(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollConfigurationProfiles.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && p.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollConfigurationProfileActivity> ConfigurationProfileActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollConfigurationProfileActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpCalculationSettings> CalculationSettings(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpCalculationSettings.IgnoreQueryFilters()
            .Where(s => !s.IsDeleted && s.CompanyId == scope.CompanyId);

    public static IQueryable<GpCalculationSettingsVersion> CalculationSettingsVersions(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpCalculationSettingsVersions.IgnoreQueryFilters()
            .Where(v => !v.IsDeleted && v.CompanyId == scope.CompanyId);

    public static IQueryable<GpCalculationSettingsActivity> CalculationSettingsActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpCalculationSettingsActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayslipTemplate> PayslipTemplates(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayslipTemplates.IgnoreQueryFilters()
            .Where(t => !t.IsDeleted && t.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayslipTemplateVersion> PayslipTemplateVersions(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayslipTemplateVersions.IgnoreQueryFilters()
            .Where(v => !v.IsDeleted && v.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayslipTemplateActivity> PayslipTemplateActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayslipTemplateActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static readonly string[] ExcludedLegacyComponentCodes =
    {
        "GEN_BASIC",
        "GEN_HRA",
        "GEN_SPECIAL",
        "INTERN_BASIC",
        "INTERN_HRA",
        "INTERN_SPECIAL",
    };

    public static IQueryable<GpPayrollComponent> PayrollComponents(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollComponents.IgnoreQueryFilters()
            .Where(c => !c.IsDeleted
                && c.CompanyId == scope.CompanyId
                && !ExcludedLegacyComponentCodes.Contains(c.Code));

    public static IQueryable<GpPayrollComponentVersion> PayrollComponentVersions(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollComponentVersions.IgnoreQueryFilters()
            .Where(v => !v.IsDeleted && v.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollComponentActivity> PayrollComponentActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollComponentActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollFormula> Formulas(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpPayrollFormulas.IgnoreQueryFilters()
            .Where(f => !f.IsDeleted && f.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollFormulaVersion> FormulaVersions(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollFormulaVersions.IgnoreQueryFilters()
            .Where(v => !v.IsDeleted && v.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollFormulaActivity> FormulaActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollFormulaActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpStatutoryRule> StatutoryRules(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpStatutoryRules.IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && r.CompanyId == scope.CompanyId);

    public static IQueryable<GpStatutoryRuleVersion> StatutoryRuleVersions(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpStatutoryRuleVersions.IgnoreQueryFilters()
            .Where(v => !v.IsDeleted && v.CompanyId == scope.CompanyId);

    public static IQueryable<GpStatutoryRuleActivity> StatutoryRuleActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpStatutoryRuleActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollPolicy> PayrollPolicies(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpPayrollPolicies.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && p.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollPolicyVersion> PayrollPolicyVersions(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollPolicyVersions.IgnoreQueryFilters()
            .Where(v => !v.IsDeleted && v.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollPolicyActivity> PayrollPolicyActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollPolicyActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpSalaryStructure> SalaryStructures(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpSalaryStructures.IgnoreQueryFilters()
            .Where(s => !s.IsDeleted && s.CompanyId == scope.CompanyId);

    public static IQueryable<GpSalaryStructureVersion> SalaryStructureVersions(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpSalaryStructureVersions.IgnoreQueryFilters()
            .Where(v => !v.IsDeleted && v.CompanyId == scope.CompanyId);

    public static IQueryable<GpSalaryStructureLine> SalaryStructureLines(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpSalaryStructureLines.IgnoreQueryFilters()
            .Where(l => !l.IsDeleted && l.CompanyId == scope.CompanyId);

    public static IQueryable<GpSalaryStructureActivity> SalaryStructureActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpSalaryStructureActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpEmployeePayrollProfile> EmployeePayrollProfiles(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpEmployeePayrollProfiles.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && p.CompanyId == scope.CompanyId);

    public static IQueryable<GpEmployeePayrollComponentOverride> EmployeePayrollComponentOverrides(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpEmployeePayrollComponentOverrides.IgnoreQueryFilters()
            .Where(o => !o.IsDeleted && o.CompanyId == scope.CompanyId);

    public static IQueryable<GpEmployeePayrollProfileActivity> EmployeePayrollProfileActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpEmployeePayrollProfileActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpTimeMastersMapping> TimeMastersMappings(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpTimeMastersMappings.IgnoreQueryFilters()
            .Where(m => !m.IsDeleted && m.CompanyId == scope.CompanyId);

    public static IQueryable<GpTimeMastersMappingActivity> TimeMastersMappingActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpTimeMastersMappingActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollCalculationResult> PayrollCalculationResults(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollCalculationResults.IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && r.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollRun> PayrollRuns(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpPayrollRuns.IgnoreQueryFilters()
            .Where(r => !r.IsDeleted && r.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollRunLine> PayrollRunLines(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollRunLines.IgnoreQueryFilters()
            .Where(l => !l.IsDeleted && l.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayrollRunActivity> PayrollRunActivities(
        HrmsDbContext db,
        ICurrentUserCompanyScope scope) =>
        db.GpPayrollRunActivities.IgnoreQueryFilters()
            .Where(a => a.CompanyId == scope.CompanyId);

    public static IQueryable<GpPayslip> Payslips(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.GpPayslips.IgnoreQueryFilters()
            .Where(p => !p.IsDeleted && p.CompanyId == scope.CompanyId);

    /// <summary>
    /// Company-scoped employees for Global Payroll assignment. Never return cross-company rows.
    /// </summary>
    public static IQueryable<Employee> Employees(HrmsDbContext db, ICurrentUserCompanyScope scope) =>
        db.Employees.IgnoreQueryFilters()
            .Where(e => !e.IsDeleted && e.CompanyId == scope.CompanyId);

    /// <summary>
    /// Employees Global Payroll may pay from the session company: the session company's own employees
    /// plus employees of other active companies in the same organization group
    /// (<c>org.Company.OrganizationGroupId</c>). A company without a group sees only its own employees.
    /// Use this wherever an employee is resolved for a payroll setup, so a setup created for a group
    /// employee is found again by the list, detail, readiness and payroll run.
    /// </summary>
    public static IQueryable<Employee> GroupEmployees(HrmsDbContext db, ICurrentUserCompanyScope scope)
    {
        var sessionGroup = db.Companies.IgnoreQueryFilters()
            .Where(c => c.Id == scope.CompanyId && c.OrganizationGroupId != null)
            .Select(c => c.OrganizationGroupId);

        var groupCompanyIds = db.Companies.IgnoreQueryFilters()
            .Where(c => !c.IsDeleted && c.IsActive && sessionGroup.Contains(c.OrganizationGroupId))
            .Select(c => c.Id);

        return db.Employees.IgnoreQueryFilters()
            .Where(e => !e.IsDeleted
                && (e.CompanyId == scope.CompanyId || groupCompanyIds.Contains(e.CompanyId)));
    }

    public static void EnsureSameCompany(long recordCompanyId, ICurrentUserCompanyScope scope, string resource)
    {
        if (recordCompanyId != scope.CompanyId)
            throw new UnauthorizedAccessException(
                $"Access denied: {resource} belongs to another company.");
    }
}
