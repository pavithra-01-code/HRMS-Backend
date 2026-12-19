#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Canonical UAE (Dubai / AE / AED) Formula Builder AST catalogue (16 component formulas)
/// and Statutory / Employer Liability rule specifications (5 statutory/resolver rules).
/// All items are seeded in Draft status; statutory rules carry explicit provenance and
/// verified=false until verified by authorized payroll administrators before publishing.
/// </summary>
public static class GlobalPayrollUaeFormulaCatalog
{
    public const string CountryCode = "AE";
    public const string CurrencyCode = "AED";

    public sealed record UaeFormulaSpec(
        string Code,
        string Name,
        string TargetComponentCode,
        string ExactCategory,
        string FormulaType,
        string ExpressionPreview,
        string ReturnType,
        string Notes,
        Func<FormulaNode> BuildAst);

    public sealed record UaeStatutoryRuleSpec(
        string Code,
        string Name,
        string LinkedComponentCode,
        string ExactCategory,
        string RuleType,
        string Description,
        decimal? EmployeeRate,
        decimal? EmployerRate,
        decimal? WageCeiling,
        decimal? ContributionCeiling,
        string RatesJson,
        string? SlabsJson,
        string Notes);

    public static readonly IReadOnlyList<UaeFormulaSpec> Formulas =
    [
        // === A. Fixed Earnings (1–4) ===
        new(
            Code: "UAE_BASIC_PCT",
            Name: "UAE Basic Salary (%)",
            TargetComponentCode: "BASIC",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
            FormulaType: "Percentage",
            ExpressionPreview: "(Salary.MonthlyGross * 0.50)",
            ReturnType: "Decimal",
            Notes: "Illustrative 50% of Salary.MonthlyGross (AED 40,000 on AED 80,000 test package). Configurable per salary structure; not a statutory minimum.",
            BuildAst: () => FormulaAstFactory.Binary(
                "*",
                FormulaAstFactory.Var("Salary.MonthlyGross"),
                FormulaAstFactory.Number(0.50m))),

        new(
            Code: "UAE_HOUSING_PCT",
            Name: "UAE Housing Allowance (%)",
            TargetComponentCode: "HOUSING",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
            FormulaType: "Percentage",
            ExpressionPreview: "(Salary.MonthlyGross * 0.25)",
            ReturnType: "Decimal",
            Notes: "Illustrative 25% of Salary.MonthlyGross (AED 20,000 on AED 80,000 test package). Configurable per salary structure.",
            BuildAst: () => FormulaAstFactory.Binary(
                "*",
                FormulaAstFactory.Var("Salary.MonthlyGross"),
                FormulaAstFactory.Number(0.25m))),

        new(
            Code: "TRANSPORT",
            Name: "UAE Transport Allowance (Direct Input)",
            TargetComponentCode: "TRANSPORT",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
            FormulaType: "DirectInput",
            ExpressionPreview: "Salary.TransportAllowance",
            ReturnType: "Decimal",
            Notes: "Employee-specific direct input from Salary.TransportAllowance (AED 5,000 on AED 80,000 test package).",
            BuildAst: () => FormulaAstFactory.Var("Salary.TransportAllowance")),

        new(
            Code: "UAE_OTHER_BALANCE",
            Name: "UAE Other Fixed Allowance (Balance)",
            TargetComponentCode: "OTHER",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
            FormulaType: "Balance",
            ExpressionPreview: "(((Salary.MonthlyGross - Component.BASIC) - Component.HOUSING) - Component.TRANSPORT)",
            ReturnType: "Decimal",
            Notes: "Residual balance ensuring BASIC + HOUSING + TRANSPORT + OTHER equals Salary.MonthlyGross without duplication (AED 15,000 on AED 80,000 test package).",
            BuildAst: () => FormulaAstFactory.Binary(
                "-",
                FormulaAstFactory.Binary(
                    "-",
                    FormulaAstFactory.Binary(
                        "-",
                        FormulaAstFactory.Var("Salary.MonthlyGross"),
                        FormulaAstFactory.Var("Component.BASIC")),
                    FormulaAstFactory.Var("Component.HOUSING")),
                FormulaAstFactory.Var("Component.TRANSPORT"))),

        // === B. Variable Earnings (5–6) ===
        new(
            Code: "UAE_SALES_INCENTIVE",
            Name: "UAE Sales Incentive (%)",
            TargetComponentCode: "SALES_INCENTIVE",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings,
            FormulaType: "Percentage",
            ExpressionPreview: "((Input.ApprovedSalesAmount * Config.CommissionRate) / 100)",
            ReturnType: "Decimal",
            Notes: "Requires approved sales input (Input.ApprovedSalesAmount) and effective-dated Config.CommissionRate.",
            BuildAst: () => FormulaAstFactory.Binary(
                "/",
                FormulaAstFactory.Binary(
                    "*",
                    FormulaAstFactory.Var("Input.ApprovedSalesAmount"),
                    FormulaAstFactory.Var("Config.CommissionRate")),
                FormulaAstFactory.Number(100m))),

        new(
            Code: "UAE_VARIABLE_PAY",
            Name: "UAE Variable Pay (Approved Input)",
            TargetComponentCode: "VARIABLE_PAY",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings,
            FormulaType: "DirectInput",
            ExpressionPreview: "Input.ApprovedVariablePay",
            ReturnType: "Decimal",
            Notes: "Requires HR/Finance approval before payroll inclusion.",
            BuildAst: () => FormulaAstFactory.Var("Input.ApprovedVariablePay")),

        // === C. Reimbursements (7) ===
        new(
            Code: "UAE_TRAVEL_REIMBURSEMENT",
            Name: "UAE Travel Reimbursement (Capped Claim)",
            TargetComponentCode: "TRAVEL_REIMBURSEMENT",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryReimbursements,
            FormulaType: "CapFloor",
            ExpressionPreview: "Min(Input.ApprovedClaimAmount, Config.ClaimLimit)",
            ReturnType: "Decimal",
            Notes: "Requires an approved travel claim; kept separately identifiable from fixed salary earnings.",
            BuildAst: () => FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Var("Input.ApprovedClaimAmount"),
                FormulaAstFactory.Var("Config.ClaimLimit"))),

        // === D. Additional Earnings (8–9) ===
        new(
            Code: "UAE_OVERTIME",
            Name: "UAE Overtime (Normal, Night & Weekly Rest Day)",
            TargetComponentCode: "OVERTIME",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings,
            FormulaType: "Conditional",
            ExpressionPreview: "Normal OT (Basic / Divisor / Hours × NormalOT × 1.25) + Eligible Non-Shift Night OT (× 1.50) + Weekly Rest Day Paid OT (Basic / Divisor × RestDays × 1.50)",
            ReturnType: "Decimal",
            Notes: "UAE Article 19 configurable overtime supporting Normal OT (+25% ref), Night OT 10 PM–4 AM (+50% ref, non-shift workers by default), and Weekly Rest Day (Substitute Day or +50% Paid alternative). Requires approved hours and prevents duplicate compensation.",
            BuildAst: () => GlobalPayrollUaeOvertimeFormula.BuildOvertimeAst()),

        new(
            Code: "UAE_LEAVE_ENCASHMENT",
            Name: "UAE Leave Encashment",
            TargetComponentCode: "LEAVE_ENCASHMENT",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings,
            FormulaType: "Conditional",
            ExpressionPreview: "IF (Input.EligibleUnusedLeaveDays > 0) THEN ((Salary.Basic / Config.LeaveWageDivisor) * Input.EligibleUnusedLeaveDays) ELSE 0",
            ReturnType: "Decimal",
            Notes: "UAE Termination Leave Encashment on Basic Salary (Basic / Divisor × Eligible Unused Leave Days). Uses approved eligible unused leave balance; never treated as an employee deduction.",
            BuildAst: () => GlobalPayrollUaeLeaveEncashmentFormula.BuildLeaveEncashmentAst()),

        // === E. Employee Deductions (10–17) ===
        new(
            Code: "UAE_SALARY_ADVANCE",
            Name: "UAE Salary Advance Recovery",
            TargetComponentCode: "SALARY_ADVANCE",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "CapFloor",
            ExpressionPreview: "Min(Input.ApprovedAdvanceInstalment, Input.OutstandingAdvanceBalance)",
            ReturnType: "Decimal",
            Notes: "Requires an active approved salary advance schedule; prevents over-recovery beyond remaining outstanding balance.",
            BuildAst: () => FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Var("Input.ApprovedAdvanceInstalment"),
                FormulaAstFactory.Var("Input.OutstandingAdvanceBalance"))),

        new(
            Code: "UAE_LOAN_EMI",
            Name: "UAE Loan EMI Recovery",
            TargetComponentCode: "LOAN_EMI",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "CapFloor",
            ExpressionPreview: "Min(Input.ApprovedEMI, Input.OutstandingLoanBalance)",
            ReturnType: "Decimal",
            Notes: "Requires an active approved loan and recovery authorization; never exceeds outstanding loan balance.",
            BuildAst: () => FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Var("Input.ApprovedEMI"),
                FormulaAstFactory.Var("Input.OutstandingLoanBalance"))),

        new(
            Code: "UAE_FINE",
            Name: "UAE Disciplinary Fine (Capped)",
            TargetComponentCode: "FINE",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "CapFloor",
            ExpressionPreview: "Min(Input.ApprovedFineAmount, Config.MonthlyFineLimit)",
            ReturnType: "Decimal",
            Notes: "Requires disciplinary authorization; enforces UAE Labour Law 5% monthly wage limit (Config.MonthlyFineLimit) and prevents duplicate fines.",
            BuildAst: () => FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Var("Input.ApprovedFineAmount"),
                FormulaAstFactory.Var("Config.MonthlyFineLimit"))),

        new(
            Code: "UAE_DAMAGE_RECOVERY",
            Name: "UAE Damage Recovery (Capped)",
            TargetComponentCode: "DAMAGE_RECOVERY",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "CapFloor",
            ExpressionPreview: "Min(Input.ApprovedDamageRecovery, Config.MonthlyDamageLimit)",
            ReturnType: "Decimal",
            Notes: "Supports 5-days-wage monthly limit (Config.MonthlyDamageLimit) and explicit legally authorized court exceptions.",
            BuildAst: () => FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Var("Input.ApprovedDamageRecovery"),
                FormulaAstFactory.Var("Config.MonthlyDamageLimit"))),

        new(
            Code: "UAE_SALARY_WITHHELD",
            Name: "UAE Salary Withheld (Tracked Hold)",
            TargetComponentCode: "SALARY_WITHHELD",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "DirectInput",
            ExpressionPreview: "Input.ApprovedWithheldAmount",
            ReturnType: "Decimal",
            Notes: "Temporarily withheld amount tracked with reason, approval, withholding date, release date, and amount released — never classified as a permanent deduction.",
            BuildAst: () => FormulaAstFactory.Var("Input.ApprovedWithheldAmount")),

        new(
            Code: "UAE_NOTICE_RECOVERY",
            Name: "UAE Notice Period Recovery",
            TargetComponentCode: "NOTICE_PERIOD_RECOVERY",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "Conditional",
            ExpressionPreview: "IF (Input.UnservedNoticeDays > 0) THEN ((Salary.LastMonthlyWage / Config.PayrollDivisor) * Input.UnservedNoticeDays) ELSE 0",
            ReturnType: "Decimal",
            Notes: "Requires validated termination and notice shortfall; dynamically reads last monthly wage and configured payroll divisor.",
            BuildAst: () => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Input.UnservedNoticeDays"), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(
                    "*",
                    FormulaAstFactory.Binary("/", FormulaAstFactory.Var("Salary.LastMonthlyWage"), FormulaAstFactory.Var("Config.PayrollDivisor")),
                    FormulaAstFactory.Var("Input.UnservedNoticeDays")),
                FormulaAstFactory.Number(0m))),

        new(
            Code: "UAE_LOP",
            Name: "UAE Loss of Pay (LOP)",
            TargetComponentCode: "LOP",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "Conditional",
            ExpressionPreview: "IF (Input.ApprovedUnpaidDays > 0) THEN ((Salary.MonthlyGross / Config.PayrollDivisor) * Input.ApprovedUnpaidDays) ELSE 0",
            ReturnType: "Decimal",
            Notes: "Uses approved unpaid days from Time Masters attendance/leave and configured payroll divisor; guarded against duplicate LOP deduction.",
            BuildAst: () => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Input.ApprovedUnpaidDays"), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(
                    "*",
                    FormulaAstFactory.Binary("/", FormulaAstFactory.Var("Salary.MonthlyGross"), FormulaAstFactory.Var("Config.PayrollDivisor")),
                    FormulaAstFactory.Var("Input.ApprovedUnpaidDays")),
                FormulaAstFactory.Number(0m))),

        new(
            Code: "UAE_HEALTH_COPAY",
            Name: "UAE Health Insurance Co-Pay (Capped)",
            TargetComponentCode: "HEALTH_COPAY",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions,
            FormulaType: "CapFloor",
            ExpressionPreview: "Min((Input.EligibleMedicalBill * Input.CopayPercentage) / 100, Config.EmployeeCopayLimit)",
            ReturnType: "Decimal",
            Notes: "Uses approved medical claim bill, employee co-pay percentage, and configured employee co-pay limit; never deducts employer insurance premiums.",
            BuildAst: () => FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Binary(
                    "/",
                    FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Input.EligibleMedicalBill"), FormulaAstFactory.Var("Input.CopayPercentage")),
                    FormulaAstFactory.Number(100m)),
                FormulaAstFactory.Var("Config.EmployeeCopayLimit"))),
    ];

    // === F. Statutory & Employer Liability Rules (17–21) ===
    public static readonly IReadOnlyList<UaeStatutoryRuleSpec> StatutoryRules =
    [
        new(
            Code: "UAE-GPSSA",
            Name: "UAE GPSSA Pension (Old Law 7/1999 & New Law 57/2023)",
            LinkedComponentCode: "GPSSA",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryStatutory,
            RuleType: "GPSSA",
            Description: "General Pension and Social Security Authority (GPSSA) scheme for eligible registered UAE nationals. Independently configures Old Scheme (Federal Law No. 7 of 1999) and New Scheme (Federal Decree-Law No. 57 of 2023) rates, contribution limits, effective dates, and private-sector government support eligibility.",
            EmployeeRate: 11m,
            EmployerRate: 15m,
            WageCeiling: 70_000m,
            ContributionCeiling: null,
            RatesJson: """{"scheme":"NEW_LAW_57_2023","linkedComponent":"GPSSA","contributionSalaryBasis":"PensionableSalary","privateSectorApplicable":true,"employeeRate":11,"employerRate":15,"governmentSupportRate":2.5,"governmentSupportMaxSalary":20000,"minContributionSalary":3000,"maxContributionSalary":70000,"schemes":{"OLD_LAW_7_1999":{"schemeName":"Old Scheme – Federal Law No. 7 of 1999","effectiveFrom":"1999-05-01","effectiveTo":"2023-10-30","employeeRate":5,"employerRate":12.5,"governmentSupportRate":2.5,"governmentSupportEnabled":true,"governmentSupportMaxSalary":null,"minContributionSalary":null,"maxContributionSalary":50000,"privateSectorApplicable":true,"contributionSalaryBasis":"PensionableSalary"},"NEW_LAW_57_2023":{"schemeName":"New Scheme – Federal Decree-Law No. 57 of 2023","effectiveFrom":"2023-10-31","effectiveTo":null,"employeeRate":11,"employerRate":15,"governmentSupportRate":2.5,"governmentSupportEnabled":true,"governmentSupportMaxSalary":20000,"minContributionSalary":3000,"maxContributionSalary":70000,"privateSectorApplicable":true,"contributionSalaryBasis":"PensionableSalary"}},"eligibleNationalities":["AE"],"requiresRegistration":true,"applyOnlyToVerifiedFirstTimeContributors":true,"legalReference":"Federal Law No. 7 of 1999 & Federal Decree-Law No. 57 of 2023 (GPSSA)","verified":false,"source":"UAE GPSSA (Law No. 7 of 1999 & Decree-Law No. 57 of 2023)","verificationDate":null}""",
            SlabsJson: null,
            Notes: "Draft statutory configuration. Verify Old/New GPSSA scheme rates, limits, effective dates, and government support eligibility against official GPSSA sources before publishing."),

        new(
            Code: "UAE-GCC-SOCIAL",
            Name: "UAE GCC Social Insurance (Unified Extension)",
            LinkedComponentCode: "GCC_SOCIAL_INSURANCE",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryStatutory,
            RuleType: "GCC_SOCIAL_INSURANCE",
            Description: "GCC Pension Extension Protection for eligible non-UAE GCC nationals (SA, KW, BH, OM, QA). Uses employee home-country scheme rates and wage limits — never borrows UAE GPSSA rates.",
            EmployeeRate: null,
            EmployerRate: null,
            WageCeiling: null,
            ContributionCeiling: null,
            RatesJson: """{"linkedComponent":"GCC_SOCIAL_INSURANCE","requiresHomeCountryScheme":true,"eligibleNationalities":["SA","KW","BH","OM","QA"],"homeCountrySchemes":{"SA":{"schemeName":"GOSI","employeeRate":null,"employerRate":null,"maxContributionSalary":null,"effectiveFrom":null},"OM":{"schemeName":"SPF_OMAN","employeeRate":null,"employerRate":null,"maxContributionSalary":null,"effectiveFrom":null},"BH":{"schemeName":"SIO_BAHRAIN","employeeRate":null,"employerRate":null,"maxContributionSalary":null,"effectiveFrom":null},"KW":{"schemeName":"PIFSS_KUWAIT","employeeRate":null,"employerRate":null,"maxContributionSalary":null,"effectiveFrom":null},"QA":{"schemeName":"GRSIA_QATAR","employeeRate":null,"employerRate":null,"maxContributionSalary":null,"effectiveFrom":null}},"neverFallbackToGpssa":true,"verified":false,"source":"GCC Unified Law of Insurance Protection Extension","verificationDate":null}""",
            SlabsJson: null,
            Notes: "Draft statutory configuration. Configure verified home-country rates and wage caps per GCC nationality before publishing."),

        new(
            Code: "UAE-ILOE",
            Name: "UAE ILOE Unemployment Insurance",
            LinkedComponentCode: "ILOE",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryStatutory,
            RuleType: "ILOE",
            Description: "Involuntary Loss of Employment (ILOE) subscription tracking. Employee payment responsibility; configurable published tiers (Basic <= AED 16,000: AED 5/mo; Basic > AED 16,000: AED 10/mo before VAT). Never treated as percentage pension or employer contribution.",
            EmployeeRate: null,
            EmployerRate: 0m,
            WageCeiling: null,
            ContributionCeiling: null,
            RatesJson: """{"linkedComponent":"ILOE","categoryAThresholdBasic":16000,"categoryAMonthlyBeforeVat":5,"categoryBMonthlyBeforeVat":10,"vatRatePercent":5,"applyVat":true,"employeeResponsibilityOnly":true,"payrollDeductionRequiresApproval":true,"verified":false,"source":"UAE MOHRE / ILOE Insurance Pool (Federal Decree-Law No. 13 of 2022)","verificationDate":null}""",
            SlabsJson: """[{"category":"A","maxBasic":16000,"monthlyBeforeVat":5},{"category":"B","minBasicExclusive":16000,"monthlyBeforeVat":10}]""",
            Notes: "Draft statutory configuration. Employee-subscribed scheme; employer contribution is strictly 0."),

        new(
            Code: "UAE-EMPLOYER-PENSION",
            Name: "UAE Employer Pension Liability",
            LinkedComponentCode: "EMPLOYER_PENSION",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
            RuleType: "EMPLOYER_PENSION",
            Description: "Employer-only GPSSA / GCC pension liability (ContributionSalary * EmployerRate / 100). Links to the applicable GPSSA or GCC rule, keeps government support separate, never deducts from employee net pay, and prevents duplicate employer pension calculation.",
            EmployeeRate: 0m,
            EmployerRate: 15m,
            WageCeiling: 70_000m,
            ContributionCeiling: null,
            RatesJson: """{"linkedComponent":"EMPLOYER_PENSION","employerOnly":true,"reducesNetPay":false,"linksToApplicablePensionRule":true,"employerRate":15,"governmentSupportRate":2.5,"governmentSupportMaxSalary":20000,"minContributionSalary":3000,"maxContributionSalary":70000,"preventDuplicateWithGpssaEmployer":true,"verified":false,"source":"UAE GPSSA / GCC Pension Extension Employer Liability","verificationDate":null}""",
            SlabsJson: null,
            Notes: "Draft employer-liability rule. Employee deduction is strictly 0; never reduces employee Net Pay."),

        new(
            Code: "UAE-EOSB",
            Name: "UAE End of Service Gratuity (EOSB)",
            LinkedComponentCode: "EOSB_GRATUITY",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
            RuleType: "EOSB_GRATUITY",
            Description: "Service-based UAE private-sector expatriate gratuity (<1 yr: 0; first 5 yrs: 21 days basic/yr; >5 yrs: 30 days basic/yr; proportional partial years; excludes unpaid absence; capped at 2 years' basic wage). Supports MonthlyAccrual and TerminationSettlement modes plus AlternativeSavings scheme.",
            EmployeeRate: 0m,
            EmployerRate: null,
            WageCeiling: null,
            ContributionCeiling: null,
            RatesJson: """{"linkedComponent":"EOSB_GRATUITY","scheme":"STANDARD_GRATUITY","calculationMode":"MonthlyAccrual","minEligibleServiceYears":1,"firstFiveYearsDaysPerYear":21,"additionalYearsDaysPerYear":30,"dayDivisor":30,"maxCapMonths":24,"excludeUnpaidAbsence":true,"employerOnly":true,"reducesNetPay":false,"supportsAlternativeSavingsScheme":true,"verified":false,"source":"UAE Federal Decree-Law No. 33 of 2021 (Article 51)","verificationDate":null}""",
            SlabsJson: """[{"fromYear":0,"toYear":1,"daysPerYear":0},{"fromYear":1,"toYear":5,"daysPerYear":21},{"fromYear":5,"toYear":null,"daysPerYear":30}]""",
            Notes: "Draft employer-liability rule. Never deducted from employee monthly salary; tracks monthly accrual separately from termination settlement."),
    ];

    // === G. Statutory & Employer Liability Formula Builder ASTs (linked to Statutory Rules 17–21) ===
    public static readonly IReadOnlyList<UaeFormulaSpec> StatutoryFormulas =
    [
        new(
            Code: "UAE_GPSSA_OLD_EMPLOYEE",
            Name: "UAE GPSSA Old Scheme – Employee Contribution",
            TargetComponentCode: "UAE-GPSSA",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryStatutory,
            FormulaType: "Conditional",
            ExpressionPreview: "((IF (Config.GPSSA.WageCeiling > 0) THEN Min(Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor), Config.GPSSA.WageCeiling) ELSE Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor)) * Config.GPSSA.EmployeeRate) / 100",
            ReturnType: "Decimal",
            Notes: "GPSSA Old Scheme (Federal Law No. 7 of 1999) employee statutory deduction. Dynamically reads rate and min/max contribution salary from published UAE-GPSSA configuration.",
            BuildAst: BuildGpssaEmployeeAst),

        new(
            Code: "UAE_GPSSA_OLD_EMPLOYER",
            Name: "UAE GPSSA Old Scheme – Employer Contribution",
            TargetComponentCode: "UAE-GPSSA",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
            FormulaType: "Conditional",
            ExpressionPreview: "((IF (Config.GPSSA.WageCeiling > 0) THEN Min(Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor), Config.GPSSA.WageCeiling) ELSE Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor)) * Config.GPSSA.EmployerRate) / 100",
            ReturnType: "Decimal",
            Notes: "GPSSA Old Scheme (Federal Law No. 7 of 1999) employer liability. Dynamically reads employer rate and limits from published UAE-GPSSA configuration; never reduces employee net pay.",
            BuildAst: BuildGpssaEmployerAst),

        new(
            Code: "UAE_GPSSA_NEW_EMPLOYEE",
            Name: "UAE GPSSA New Scheme – Employee Contribution",
            TargetComponentCode: "UAE-GPSSA",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryStatutory,
            FormulaType: "Conditional",
            ExpressionPreview: "((IF (Config.GPSSA.WageCeiling > 0) THEN Min(Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor), Config.GPSSA.WageCeiling) ELSE Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor)) * Config.GPSSA.EmployeeRate) / 100",
            ReturnType: "Decimal",
            Notes: "GPSSA New Scheme (Federal Decree-Law No. 57 of 2023) employee statutory deduction. Dynamically reads rate and min/max contribution salary from published UAE-GPSSA configuration.",
            BuildAst: BuildGpssaEmployeeAst),

        new(
            Code: "UAE_GPSSA_NEW_EMPLOYER",
            Name: "UAE GPSSA New Scheme – Employer Contribution",
            TargetComponentCode: "UAE-GPSSA",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
            FormulaType: "Conditional",
            ExpressionPreview: "((IF (Config.GPSSA.WageCeiling > 0) THEN Min(Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor), Config.GPSSA.WageCeiling) ELSE Max(Salary.ContributionAccountSalary, Config.GPSSA.WageFloor)) * Config.GPSSA.EmployerRate) / 100",
            ReturnType: "Decimal",
            Notes: "GPSSA New Scheme (Federal Decree-Law No. 57 of 2023) employer liability. Dynamically reads employer rate and limits from published UAE-GPSSA configuration; never reduces employee net pay.",
            BuildAst: BuildGpssaEmployerAst),

        new(
            Code: "UAE_GPSSA_GOVERNMENT_SUPPORT",
            Name: "UAE GPSSA Government Support Subsidy",
            TargetComponentCode: "UAE-GPSSA",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
            FormulaType: "Conditional",
            ExpressionPreview: "IF ((Config.GPSSA.GovernmentSupportEligible > 0) && ((Config.GPSSA.GovernmentSupportMaxSalary <= 0) || (Config.GPSSA.ContributionSalary < Config.GPSSA.GovernmentSupportMaxSalary))) THEN ((Config.GPSSA.ContributionSalary * Config.GPSSA.GovernmentSupportRate) / 100) ELSE 0",
            ReturnType: "Decimal",
            Notes: "Qualifying private-sector GPSSA government support subsidy. Applies only when configured eligibility conditions and salary threshold are satisfied; reported separately and never deducted from employee.",
            BuildAst: BuildGpssaGovernmentSupportAst),

        new(
            Code: "UAE_GCC_SOCIAL_EE",
            Name: "UAE GCC Social Insurance Employee Contribution",
            TargetComponentCode: "UAE-GCC-SOCIAL",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryStatutory,
            FormulaType: "Conditional",
            ExpressionPreview: "IF (Config.GCC.WageCeiling > 0) THEN ((Min(Salary.ContributionAccountSalary, Config.GCC.WageCeiling) * Config.GCC.EmployeeRate) / 100) ELSE ((Salary.ContributionAccountSalary * Config.GCC.EmployeeRate) / 100)",
            ReturnType: "Decimal",
            Notes: "Home-country GCC social insurance employee share. Uses nationality-specific rate and cap from UAE-GCC-SOCIAL; never borrows GPSSA rates.",
            BuildAst: () => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Config.GCC.WageCeiling"), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(
                    "/",
                    FormulaAstFactory.Binary(
                        "*",
                        FormulaAstFactory.Call(
                            "Min",
                            FormulaAstFactory.Var("Salary.ContributionAccountSalary"),
                            FormulaAstFactory.Var("Config.GCC.WageCeiling")),
                        FormulaAstFactory.Var("Config.GCC.EmployeeRate")),
                    FormulaAstFactory.Number(100m)),
                FormulaAstFactory.Binary(
                    "/",
                    FormulaAstFactory.Binary(
                        "*",
                        FormulaAstFactory.Var("Salary.ContributionAccountSalary"),
                        FormulaAstFactory.Var("Config.GCC.EmployeeRate")),
                    FormulaAstFactory.Number(100m)))),

        new(
            Code: "UAE_ILOE_EE",
            Name: "UAE ILOE Subscription Premium",
            TargetComponentCode: "UAE-ILOE",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryStatutory,
            FormulaType: "Conditional",
            ExpressionPreview: "IF (Input.IloePayrollDeductionAuthorized > 0) THEN (IF (Salary.Basic <= Config.ILOE.CategoryAThreshold) THEN (Config.ILOE.CategoryAPremium * (1 + (Config.ILOE.VatRate / 100))) ELSE (Config.ILOE.CategoryBPremium * (1 + (Config.ILOE.VatRate / 100)))) ELSE 0",
            ReturnType: "Decimal",
            Notes: "Published ILOE fixed-tier subscription (Basic <= AED 16,000: AED 5 + VAT; > AED 16,000: AED 10 + VAT). Employee subscription only; Employer = 0.",
            BuildAst: () => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Input.IloePayrollDeductionAuthorized"), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.If(
                    FormulaAstFactory.Binary("<=", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Var("Config.ILOE.CategoryAThreshold")),
                    FormulaAstFactory.Binary(
                        "*",
                        FormulaAstFactory.Var("Config.ILOE.CategoryAPremium"),
                        FormulaAstFactory.Binary(
                            "+",
                            FormulaAstFactory.Number(1m),
                            FormulaAstFactory.Binary("/", FormulaAstFactory.Var("Config.ILOE.VatRate"), FormulaAstFactory.Number(100m)))),
                    FormulaAstFactory.Binary(
                        "*",
                        FormulaAstFactory.Var("Config.ILOE.CategoryBPremium"),
                        FormulaAstFactory.Binary(
                            "+",
                            FormulaAstFactory.Number(1m),
                            FormulaAstFactory.Binary("/", FormulaAstFactory.Var("Config.ILOE.VatRate"), FormulaAstFactory.Number(100m))))),
                FormulaAstFactory.Number(0m))),

        new(
            Code: "UAE_EMPLOYER_PENSION",
            Name: "UAE Employer Pension Contribution",
            TargetComponentCode: "UAE-EMPLOYER-PENSION",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
            FormulaType: "Conditional",
            ExpressionPreview: "IF (Config.Pension.WageCeiling > 0) THEN ((Max(Min(Salary.ContributionAccountSalary, Config.Pension.WageCeiling), Config.Pension.WageFloor) * Config.Pension.EmployerRate) / 100) ELSE ((Salary.ContributionAccountSalary * Config.Pension.EmployerRate) / 100)",
            ReturnType: "Decimal",
            Notes: "Employer-only GPSSA / GCC pension liability. Links to employee's applicable GPSSA or GCC scheme; never reduces employee Net Pay and never duplicates GPSSA employer share.",
            BuildAst: () => FormulaAstFactory.If(
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Config.Pension.WageCeiling"), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(
                    "/",
                    FormulaAstFactory.Binary(
                        "*",
                        FormulaAstFactory.Call(
                            "Max",
                            FormulaAstFactory.Call(
                                "Min",
                                FormulaAstFactory.Var("Salary.ContributionAccountSalary"),
                                FormulaAstFactory.Var("Config.Pension.WageCeiling")),
                            FormulaAstFactory.Var("Config.Pension.WageFloor")),
                        FormulaAstFactory.Var("Config.Pension.EmployerRate")),
                    FormulaAstFactory.Number(100m)),
                FormulaAstFactory.Binary(
                    "/",
                    FormulaAstFactory.Binary(
                        "*",
                        FormulaAstFactory.Var("Salary.ContributionAccountSalary"),
                        FormulaAstFactory.Var("Config.Pension.EmployerRate")),
                    FormulaAstFactory.Number(100m)))),

        new(
            Code: "UAE_EOSB",
            Name: "UAE End of Service Gratuity",
            TargetComponentCode: "UAE-EOSB",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities,
            FormulaType: "Conditional",
            ExpressionPreview: "IF (Employee.EligibleServiceYears < 1) THEN 0 ELSE Min((Salary.Basic / 30) * ((21 * Min(Employee.EligibleServiceYears, 5)) + (30 * Max(Employee.EligibleServiceYears - 5, 0))), Salary.Basic * 24)",
            ReturnType: "Decimal",
            Notes: "Standard UAE private-sector expatriate EOSB gratuity model: DailyBasic = Basic / 30; <1 yr = 0; first 5 yrs = 21 days/yr; >5 yrs = 30 days/yr; prorated partial years; unpaid absence excluded; capped at 24 months' basic wage. Employer liability only. Verify applicable UAE legal scheme and wage definition before production certification.",
            BuildAst: BuildUaeEosbAst),
    ];

    public static FormulaNode BuildGpssaContributionSalaryAst() =>
        FormulaAstFactory.If(
            FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Config.GPSSA.WageCeiling"), FormulaAstFactory.Number(0m)),
            FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Call(
                    "Max",
                    FormulaAstFactory.Var("Salary.ContributionAccountSalary"),
                    FormulaAstFactory.Var("Config.GPSSA.WageFloor")),
                FormulaAstFactory.Var("Config.GPSSA.WageCeiling")),
            FormulaAstFactory.Call(
                "Max",
                FormulaAstFactory.Var("Salary.ContributionAccountSalary"),
                FormulaAstFactory.Var("Config.GPSSA.WageFloor")));

    public static FormulaNode BuildGpssaEmployeeAst() =>
        FormulaAstFactory.Binary(
            "/",
            FormulaAstFactory.Binary("*", BuildGpssaContributionSalaryAst(), FormulaAstFactory.Var("Config.GPSSA.EmployeeRate")),
            FormulaAstFactory.Number(100m));

    public static FormulaNode BuildGpssaEmployerAst() =>
        FormulaAstFactory.Binary(
            "/",
            FormulaAstFactory.Binary("*", BuildGpssaContributionSalaryAst(), FormulaAstFactory.Var("Config.GPSSA.EmployerRate")),
            FormulaAstFactory.Number(100m));

    public static FormulaNode BuildGpssaGovernmentSupportAst() =>
        FormulaAstFactory.If(
            FormulaAstFactory.Binary(
                "&&",
                FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Config.GPSSA.GovernmentSupportEligible"), FormulaAstFactory.Number(0m)),
                FormulaAstFactory.Binary(
                    "||",
                    FormulaAstFactory.Binary("<=", FormulaAstFactory.Var("Config.GPSSA.GovernmentSupportMaxSalary"), FormulaAstFactory.Number(0m)),
                    FormulaAstFactory.Binary("<", FormulaAstFactory.Var("Config.GPSSA.ContributionSalary"), FormulaAstFactory.Var("Config.GPSSA.GovernmentSupportMaxSalary")))),
            FormulaAstFactory.Binary(
                "/",
                FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Config.GPSSA.ContributionSalary"), FormulaAstFactory.Var("Config.GPSSA.GovernmentSupportRate")),
                FormulaAstFactory.Number(100m)),
            FormulaAstFactory.Number(0m));

    public static FormulaNode BuildUaeEosbAst() =>
        FormulaAstFactory.If(
            FormulaAstFactory.Binary("<", FormulaAstFactory.Var("Employee.EligibleServiceYears"), FormulaAstFactory.Number(1m)),
            FormulaAstFactory.Number(0m),
            FormulaAstFactory.Call(
                "Min",
                FormulaAstFactory.Binary(
                    "*",
                    FormulaAstFactory.Binary("/", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(30m)),
                    FormulaAstFactory.Binary(
                        "+",
                        FormulaAstFactory.Binary(
                            "*",
                            FormulaAstFactory.Number(21m),
                            FormulaAstFactory.Call("Min", FormulaAstFactory.Var("Employee.EligibleServiceYears"), FormulaAstFactory.Number(5m))),
                        FormulaAstFactory.Binary(
                            "*",
                            FormulaAstFactory.Number(30m),
                            FormulaAstFactory.Call(
                                "Max",
                                FormulaAstFactory.Binary("-", FormulaAstFactory.Var("Employee.EligibleServiceYears"), FormulaAstFactory.Number(5m)),
                                FormulaAstFactory.Number(0m))))),
                FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.Basic"), FormulaAstFactory.Number(24m))));

    // === H. UAE Hourly, Part-Time & Intern Pay-Basis Formulas (for AE-HOURLY, AE-PART, AE-INTERN) ===
    public static readonly IReadOnlyList<UaeFormulaSpec> PayBasisFormulas =
    [
        new(
            Code: "UAE_HOURLY_BASIC",
            Name: "UAE Hourly Basic Wage",
            TargetComponentCode: "BASIC",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
            FormulaType: "Arithmetic",
            ExpressionPreview: "Input.ApprovedWorkingHours * Input.HourlyRate",
            ReturnType: "Decimal",
            Notes: "Hourly wage calculation for AE-HOURLY using approved working hours and effective-dated hourly rate (never simulates hourly wages with arbitrary monthly percentages).",
            BuildAst: () => FormulaAstFactory.Binary(
                "*",
                FormulaAstFactory.Var("Input.ApprovedWorkingHours"),
                FormulaAstFactory.Var("Input.HourlyRate"))),

        new(
            Code: "UAE_PARTTIME_BASIC",
            Name: "UAE Part-Time Basic Salary",
            TargetComponentCode: "BASIC",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
            FormulaType: "Conditional",
            ExpressionPreview: "IF ((Input.FullTimeReferenceHours > 0) && (Input.AgreedPartTimeHours > 0)) THEN ((Salary.PartTimeSalary * Input.AgreedPartTimeHours) / Input.FullTimeReferenceHours) ELSE Salary.PartTimeSalary",
            ReturnType: "Decimal",
            Notes: "Part-time salary calculation for AE-PART supporting agreed part-time salary or effective-dated working-hour proration.",
            BuildAst: () => FormulaAstFactory.If(
                FormulaAstFactory.Binary(
                    "&&",
                    FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Input.FullTimeReferenceHours"), FormulaAstFactory.Number(0m)),
                    FormulaAstFactory.Binary(">", FormulaAstFactory.Var("Input.AgreedPartTimeHours"), FormulaAstFactory.Number(0m))),
                FormulaAstFactory.Binary(
                    "/",
                    FormulaAstFactory.Binary("*", FormulaAstFactory.Var("Salary.PartTimeSalary"), FormulaAstFactory.Var("Input.AgreedPartTimeHours")),
                    FormulaAstFactory.Var("Input.FullTimeReferenceHours")),
                FormulaAstFactory.Var("Salary.PartTimeSalary"))),

        new(
            Code: "UAE_INTERN_STIPEND",
            Name: "UAE Internship Stipend (BASIC)",
            TargetComponentCode: "BASIC",
            ExactCategory: GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings,
            FormulaType: "DirectInput",
            ExpressionPreview: "Salary.InternshipStipend",
            ReturnType: "Decimal",
            Notes: "Employee-specific monthly internship stipend mapped to existing BASIC component for AE-INTERN.",
            BuildAst: () => FormulaAstFactory.Var("Salary.InternshipStipend")),
    ];

    public static UaeFormulaSpec? FindFormulaByComponent(string? componentCode) =>
        string.IsNullOrWhiteSpace(componentCode)
            ? null
            : Formulas.FirstOrDefault(f =>
                string.Equals(f.TargetComponentCode, componentCode.Trim(), StringComparison.OrdinalIgnoreCase));

    public static UaeStatutoryRuleSpec? FindStatutoryByComponent(string? componentCode) =>
        string.IsNullOrWhiteSpace(componentCode)
            ? null
            : StatutoryRules.FirstOrDefault(r =>
                string.Equals(r.LinkedComponentCode, componentCode.Trim(), StringComparison.OrdinalIgnoreCase));
}
