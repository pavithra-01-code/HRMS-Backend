#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.Mapping;

/// <summary>
/// Dubai / UAE Global Payroll Draft catalog derived from HRMS payroll requirements.
/// Rates/notes are Draft placeholders for legal review — not production certification.
/// </summary>
public static class GlobalPayrollUaeConfigurationCatalog
{
    public const string CountryCode = "AE";
    public const string CurrencyCode = "AED";
    public const string DraftStatus = "Draft";
    public const string PolicyCode = "POL-PAY-AE";

    public sealed record ComponentDef(
        string Code,
        string Name,
        string Category,
        string CalculationType,
        string? FormulaReference,
        string? CalculationBase,
        string Treatment);

    public sealed record FormulaDef(
        string Code,
        string Name,
        string? MappedComponentCode,
        string AstJson,
        string ExpressionPreview,
        string Notes);

    public sealed record StatutoryDef(
        string Code,
        string Name,
        string RuleType,
        decimal? EmployeeRate,
        decimal? EmployerRate,
        decimal? WageCeiling,
        string? Notes);

    public sealed record StructureLineDef(
        string ComponentCode,
        string ComponentName,
        string LineType,
        decimal? FixedAmount,
        decimal? PercentOfBase,
        string? PercentBase,
        string? FormulaReference,
        int SortOrder);

    public sealed record StructureDef(
        string Code,
        string Name,
        string SalaryBasis,
        decimal ReferenceGross,
        IReadOnlyList<StructureLineDef> Lines);

    public static IReadOnlyList<ComponentDef> Components { get; } =
    [
        // Earnings
        new("BASIC_SALARY", "Basic Salary", "Earnings", "Fixed", null, null, "Monthly"),
        // Housing uses Fixed structure lines as source of truth (not AE_HOUSING_PCT simultaneously).
        new("HOUSING", "Housing Allowance", "Fixed Earnings", "Fixed", null, null, "Monthly"),
        new("SOCIAL_ALLOW", "Social Allowance", "Earnings", "Fixed", null, null, "Monthly"),
        new("TRANSPORT", "Transport Allowance", "Fixed Earnings", "Fixed", null, null, "Monthly"),
        new("INCENTIVE", "Incentives", "Earnings", "FixedAmount", null, null, "Monthly"),
        new("VARIABLE_PAY", "Variable Pay", "Variable Earnings", "FixedAmount", null, null, "Monthly"),
        new("OVERTIME", "Overtime Earnings", "Additional Earnings", "FixedAmount", null, null, "Monthly"),
        new("TRAVEL_ALLOW", "Travel Allowance", "Earnings", "FixedAmount", null, null, "Monthly"),
        new("OTHER_ALLOW", "Other Allowances", "Earnings", "Fixed", null, null, "Monthly"),
        new("LEAVE_ENCASH", "Leave Encashment", "Earnings", "Formula", "AE_LEAVE_ENCASH", null, "Settlement"),

        // Deductions
        new("SALARY_ADVANCE", "Salary Advance Recovery", "Deduction", "FixedAmount", null, null, "Monthly"),
        new("LOAN_RECOVERY", "Loan Recovery", "Deduction", "FixedAmount", null, null, "Monthly"),
        new("WITHHELD_SALARY", "Withheld Salary", "Deduction", "FixedAmount", null, null, "Monthly"),
        new("FINES_DAMAGES", "Fines / Damages", "Deduction", "FixedAmount", null, null, "Monthly"),
        new("NOTICE_PAY", "Notice Pay Deduction", "Deduction", "FixedAmount", null, null, "Settlement"),
        new("LOP", "Loss of Pay", "Employee Deductions", "Formula", "AE_LOP", null, "Monthly"),
        new("HEALTH_INS_COPAY", "Health Insurance Co-payment", "Deduction", "FixedAmount", null, null, "Monthly"),
        new("OTHER_DED", "Other Deductions", "Deduction", "Fixed", null, null, "Monthly"),

        // Statutory / employer / settlement (separate treatment)
        new("GPSSA_EE", "GPSSA (Employee)", "Deduction", "Statutory", "GPSSA-AE", null, "Emirati"),
        new("GPSSA_ER", "GPSSA (Employer)", "Contribution", "Statutory", "GPSSA-AE", null, "Emirati"),
        new("GRATUITY", "Gratuity / EOS Provision", "Contribution", "Statutory", "GRATUITY-AE", null, "Settlement"),
        new("LEAVE_SALARY", "Leave Salary", "Earnings", "Formula", "AE_LEAVE_SALARY", null, "Settlement"),
        new("FNF_SETTLEMENT", "Full & Final Settlement", "Adjustment", "FixedAmount", null, null, "Settlement"),
        new("WPS_FEE", "WPS Channel Fee", "Deduction", "Fixed", null, null, "Monthly"),
    ];

    public static IReadOnlyList<FormulaDef> Formulas { get; } =
    [
        new(
            "AE_HOUSING_PCT",
            "Housing 30% of Basic",
            "HOUSING",
            """{"kind":"binary","op":"*","left":{"kind":"variable","name":"Salary.Basic"},"right":{"kind":"literal","number":0.3}}""",
            "Salary.Basic * 0.3",
            "Draft UAE housing default — adjust per company policy."),
        new(
            "AE_LOP",
            "Loss of Pay (days × daily gross)",
            "LOP",
            """{"kind":"binary","op":"*","left":{"kind":"binary","op":"/","left":{"kind":"variable","name":"Salary.Gross"},"right":{"kind":"variable","name":"Attendance.PayableDays"}},"right":{"kind":"variable","name":"Attendance.LopDays"}}""",
            "Salary.Gross / Attendance.PayableDays * Attendance.LopDays",
            "Draft LOP — coordinator also enforces Approach A/B to prevent double deduction with proration."),
        new(
            "AE_LEAVE_ENCASH",
            "Leave Encashment",
            "LEAVE_ENCASH",
            """{"kind":"binary","op":"*","left":{"kind":"binary","op":"/","left":{"kind":"variable","name":"Salary.Basic"},"right":{"kind":"literal","number":30}},"right":{"kind":"variable","name":"Leave.EncashDays"}}""",
            "Salary.Basic / 30 * Leave.EncashDays",
            "Draft leave encashment — uses Leave.EncashDays from approved balance / field values."),
        new(
            "AE_LEAVE_SALARY",
            "Leave Salary",
            "LEAVE_SALARY",
            """{"kind":"variable","name":"Salary.Basic"}""",
            "Salary.Basic",
            "Draft leave-salary stub — separate from monthly run."),
        new(
            "AE_BASIC_FIXED",
            "UAE Basic (fixed input)",
            "BASIC_SALARY",
            """{"kind":"variable","name":"Salary.Base"}""",
            "Salary.Base",
            "Employee Excel / setup supplies Basic amount."),
    ];

    public static IReadOnlyList<StatutoryDef> StatutoryRules { get; } =
    [
        new(
            "GPSSA-AE",
            "UAE GPSSA / Social Security",
            "GPSSA",
            0.11m,
            0.15m,
            70000m,
            "DRAFT — Law 57/2023 private-sector reference (EE 11% / ER 15%, ceiling AED 70,000). Emirati cohort only. Legal review required. Legacy Law 7/1999 and GCC extension handled in Global Tax UAE engine (preview)."),
        new(
            "GRATUITY-AE",
            "UAE End of Service / Gratuity",
            "Gratuity",
            null,
            null,
            null,
            "DRAFT — Expat EOS (Decree-Law 33/2021 Art.51) placeholder. Separate from monthly earnings. Not certified."),
        new(
            "WPS-AE",
            "UAE WPS / SIF",
            "WPS",
            null,
            null,
            null,
            "DRAFT — WPS/SIF generation rules placeholder. Applies to employees paid via WPS."),
    ];

    public static IReadOnlyList<StructureDef> Structures { get; } = BuildStructures();

    static IReadOnlyList<StructureDef> BuildStructures()
    {
        return
        [
            AeStructure("AE-JUNIOR", "UAE Junior / Entry", 4000m),
            AeStructure("AE-MID", "UAE Mid-Level", 8000m),
            AeStructure("AE-SENIOR", "UAE Senior", 14000m),
            AeStructure("AE-MANAGER", "UAE Manager / Leadership", 22000m),
            AeStructure("AE-ADMIN", "UAE Administration", 7000m),
            AeStructure("AE-FINANCE", "UAE Finance", 10000m),
            AeStructure("AE-HR", "UAE Human Resource Management", 9000m),
            AeStructure("AE-SALES", "UAE Marketing and Sales", 11000m),
        ];

        static StructureDef AeStructure(string code, string name, decimal gross)
        {
            var basic = Math.Round(gross * 0.55m, 2);
            var housing = Math.Round(gross * 0.30m, 2);
            var transport = Math.Round(gross * 0.10m, 2);
            var social = Math.Round(gross * 0.03m, 2);
            var other = Math.Round(gross - basic - housing - transport - social, 2);
            return new(
                code,
                name,
                "Monthly",
                gross,
                [
                    // Earnings only — GPSSA/Gratuity come from Draft statutory adapter, not structure formulas.
                    new("BASIC_SALARY", "Basic Salary", "Fixed", basic, null, null, null, 1),
                    new("HOUSING", "Housing Allowance", "Fixed", housing, null, null, null, 2),
                    new("TRANSPORT", "Transport Allowance", "Fixed", transport, null, null, null, 3),
                    new("SOCIAL_ALLOW", "Social Allowance", "Fixed", social, null, null, null, 4),
                    new("OTHER_ALLOW", "Other Allowances", "Fixed", other, null, null, null, 5),
                ]);
        }
    }
}
