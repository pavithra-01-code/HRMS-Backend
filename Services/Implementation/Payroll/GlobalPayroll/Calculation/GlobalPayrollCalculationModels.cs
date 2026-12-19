#nullable enable
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Calculation;

public static class GlobalPayrollCalculationEngineVersions
{
    public const string Current = "gp-calc-1.0.0";
}

public enum GlobalPayrollCalculationPhase
{
    Earnings,
    PreTax,
    Statutory,
    PostTax,
    Employer,
}

public sealed class GlobalPayrollResolvedComponent
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "Earnings";
    public GlobalPayrollCalculationPhase Phase { get; init; } = GlobalPayrollCalculationPhase.Earnings;
    public string CalculationType { get; init; } = "Fixed";
    public decimal? FixedAmount { get; set; }
    public decimal? PercentOfBase { get; init; }
    /// <summary>Percent base key: Salary.Base (default), Salary.Gross, or a component code.</summary>
    public string? PercentBase { get; init; }
    public string? FormulaReference { get; init; }
    public FormulaNode? FormulaAst { get; init; }
    public int Precision { get; init; } = 2;
    public string Rounding { get; init; } = "HalfUp";
    public string? Taxability { get; init; }
    public string? EligibilityJson { get; init; }
    public int SortOrder { get; init; }
    public IReadOnlyList<string> DependsOn { get; init; } = [];
}

public sealed class GlobalPayrollResolvedStatutoryRule
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string CountryCode { get; init; } = "IN";
    public string RuleType { get; init; } = "Contribution";
    public decimal? EmployeeRate { get; init; }
    public decimal? EmployerRate { get; init; }
    public decimal? WageCeiling { get; init; }
    public decimal? ContributionCeiling { get; init; }
    public string? RatesJson { get; init; }
    public string? SlabsJson { get; init; }
}

public sealed class GlobalPayrollResolvedPolicy
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string? PayrollFrequency { get; init; }
    public string? ProrationRule { get; init; }
    public string? LopRule { get; init; }
    public string? RoundingRule { get; init; }
    public string? NegativeNetHandling { get; init; }
    public string? DeductionPriority { get; init; }
    public string? PolicyJson { get; init; }
}

public sealed class GlobalPayrollResolvedConfiguration
{
    public long CompanyId { get; init; }
    public long OrganizationId { get; init; }
    public Guid OrganizationPublicId { get; init; }
    public long LegalEntityId { get; init; }
    public Guid LegalEntityPublicId { get; init; }
    public string CountryCode { get; init; } = "IN";
    public string CurrencyCode { get; init; } = "INR";
    public long? ConfigurationProfileId { get; init; }
    public Guid? ConfigurationProfilePublicId { get; init; }
    public string ProfileVersionsJson { get; init; } = "{}";
    public long? CountryPackId { get; init; }
    public long? CountryPackVersionId { get; init; }
    public long? TemplateId { get; init; }
    public long? TemplateVersionId { get; init; }
    public Guid? CalculationSettingsVersionId { get; init; }
    public string? CalculationSettingsVersionLabel { get; init; }
    public GlobalPayrollCalculationSettingsBagDto? CalculationSettings { get; init; }
}

public sealed class GlobalPayrollResolvedEmployee
{
    public long EmployeeId { get; init; }
    public Guid EmployeePublicId { get; init; }
    public string EmployeeCode { get; init; } = "";
    public long? EmployeePayrollProfileId { get; init; }
    public long? ConfigurationProfileId { get; init; }
    public Guid? ConfigurationProfilePublicId { get; init; }
    public decimal BaseSalary { get; init; }
    public string EmploymentType { get; init; } = "Permanent";
    public string? PayrollGroup { get; init; }
    public string PayFrequency { get; init; } = "Monthly";
    public long? SalaryStructureId { get; init; }
    public string CountryCode { get; init; } = "IN";
    public string CurrencyCode { get; init; } = "INR";
    public string? TaxProfileJson { get; init; }
    public string? FieldValuesJson { get; init; }
    public string? StatutoryAssignmentsJson { get; init; }
    public IReadOnlyDictionary<string, decimal> ComponentOverrides { get; init; } =
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
}

/// <summary>Prior PT half-year accrual loaded from gp.EmployeePtPeriodAccount (optional).</summary>
public sealed class GlobalPayrollPtPeriodState
{
    public string AssessmentPeriodKey { get; init; } = "";
    public decimal CumulativePtWage { get; init; }
    public decimal TotalDeducted { get; init; }
    public decimal HalfYearlyLiability { get; init; }
    public decimal SelectedSlabAmount { get; init; }
    public IReadOnlyList<string> ProcessedMonthKeys { get; init; } = [];
    public string? LedgerJson { get; init; }
}

/// <summary>Fully resolved, DB-free input for the calculation core (unit-test friendly).</summary>
public sealed record GlobalPayrollResolvedCalculationInput
{
    public GlobalPayrollResolvedConfiguration Configuration { get; init; } = new();
    public GlobalPayrollResolvedEmployee Employee { get; init; } = new();
    public DateOnly PeriodStart { get; init; }
    public DateOnly PeriodEnd { get; init; }
    public IReadOnlyDictionary<string, decimal> AttendanceVariables { get; init; } =
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<GlobalPayrollResolvedComponent> Components { get; init; } = [];
    public IReadOnlyList<GlobalPayrollResolvedStatutoryRule> StatutoryRules { get; init; } = [];
    public GlobalPayrollResolvedPolicy? Policy { get; init; }
    /// <summary>Optional prior PT accrual state for half-yearly installments.</summary>
    public GlobalPayrollPtPeriodState? PtPeriodState { get; init; }
}

public sealed class GlobalPayrollComponentEvaluationOutcome
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Category { get; init; } = "";
    public GlobalPayrollCalculationPhase Phase { get; init; }
    public decimal Amount { get; init; }
    public string? FormulaPreview { get; init; }
    public string? Note { get; init; }
    public bool Skipped { get; init; }
}
