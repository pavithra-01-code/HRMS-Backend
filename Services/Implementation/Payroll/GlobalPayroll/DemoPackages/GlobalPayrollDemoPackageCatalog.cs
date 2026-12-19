#nullable enable
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll.DemoPackages;

/// <summary>
/// Static country demo package definitions for Global Payroll (`gp` schema only).
/// Independent of India V1 DemoDataSeeder / AetramPayrollCatalog / pay.* tables.
/// </summary>
public static class GlobalPayrollDemoPackageCatalog
{
    public const string ModuleComponents = "Components";
    public const string ModuleFormulas = "Formulas";
    public const string ModuleStatutory = "StatutoryRules";
    public const string ModulePolicies = "Policies";
    public const string ModuleStructures = "SalaryStructures";
    public const string ModuleTimeMasters = "TimeMastersMappings";

    public static readonly IReadOnlyList<string> AllModules =
    [
        ModuleComponents,
        ModuleFormulas,
        ModuleStatutory,
        ModulePolicies,
        ModuleStructures,
        ModuleTimeMasters,
    ];

    public static IReadOnlyList<DemoPackageDefinition> All { get; } =
    [
        BuildIndia(),
        BuildUae(),
        BuildUs(),
        BuildUk(),
        BuildSriLanka(),
    ];

    public static DemoPackageDefinition? Find(string? packageCode) =>
        All.FirstOrDefault(p =>
            string.Equals(p.PackageCode, packageCode?.Trim(), StringComparison.OrdinalIgnoreCase));

    public static IReadOnlyList<DemoPackageDefinition> ForCountry(string? countryCode)
    {
        if (string.IsNullOrWhiteSpace(countryCode))
            return All;
        var cc = countryCode.Trim().ToUpperInvariant();
        return All.Where(p => string.Equals(p.CountryCode, cc, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    static DemoPackageDefinition BuildIndia()
    {
        const string country = "IN";
        const string currency = "INR";

        var components = new List<DemoComponentDef>
        {
            Comp("BASIC", "Basic Salary", "Earnings", "Formula", "BASIC_PCT", "MASTER", country),
            Comp("HRA", "House Rent Allowance", "Earnings", "Formula", "HRA_PCT", "MASTER", country),
            Comp("LTA", "LTA", "Earnings", "Formula", "LTA_FIXED", null, country),
            Comp("SPECIAL", "Special Allowance", "Earnings", "Formula", "SPECIAL_BALANCE", "MASTER", country),
            Comp("OTHER_EARN", "Other Allowance", "Earnings", "Fixed", null, null, country),
            Comp("PF", "Provident Fund", "Deduction", "Statutory", "PF-IN", null, country),
            Comp("ESI", "Employee State Insurance", "Deduction", "Statutory", "ESI-IN", null, country),
            Comp("PT", "Professional Tax", "Deduction", "Statutory", "PT-TN", null, country),
            Comp("VPF", "VPF", "Deduction", "Fixed", null, null, country),
            Comp("TDS", "TDS", "Deduction", "Statutory", "TDS-IN", null, country),
            Comp("OTHER_DED", "Other Deductions", "Deduction", "Fixed", null, null, country),
            Comp("EMP_PF", "Employer Provident Fund", "Contribution", "Statutory", "PF-IN", null, country),
            Comp("EMP_ESI", "Employer ESI", "Contribution", "Statutory", "ESI-IN", null, country),
        };

        var formulas = new List<DemoFormulaDef>
        {
            new("BASIC_PCT", "Basic 50% of Master", country, currency, "BASIC",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Salary.Base"},"right":{"kind":"literal","number":0.5}}""",
                "Salary.Base * 0.5"),
            new("HRA_PCT", "HRA 25% of Master", country, currency, "HRA",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Salary.Base"},"right":{"kind":"literal","number":0.25}}""",
                "Salary.Base * 0.25"),
            new("LTA_FIXED", "LTA Fixed 5340", country, currency, "LTA",
                """{"kind":"literal","number":5340}""",
                "5340"),
            new("SPECIAL_BALANCE", "Special Allowance Balance", country, currency, "SPECIAL",
                """{"kind":"binary","operator":"-","left":{"kind":"binary","operator":"-","left":{"kind":"binary","operator":"-","left":{"kind":"variable","name":"Salary.Base"},"right":{"kind":"variable","name":"Component.BASIC"}},"right":{"kind":"variable","name":"Component.HRA"}},"right":{"kind":"variable","name":"Component.LTA"}}""",
                "Salary.Base - Component.BASIC - Component.HRA - Component.LTA"),
            // Employee PF for statutory rule PF-IN — rates/ceiling from Statutory Rules via Config.PF.*.
            new("PF_EE_IN", "Employee PF (PF-IN)", country, currency, "PF-IN",
                """{"kind":"binary","operator":"/","left":{"kind":"binary","operator":"*","left":{"kind":"function","name":"Min","arguments":[{"kind":"variable","name":"Salary.Basic"},{"kind":"variable","name":"Salary.Gross"},{"kind":"variable","name":"Config.PF.WageCeiling"}]},"right":{"kind":"variable","name":"Config.PF.EmployeeRate"}},"right":{"kind":"literal","number":100}}""",
                "(Min(Salary.Basic, Salary.Gross, Config.PF.WageCeiling) * Config.PF.EmployeeRate / 100)"),
            // Employee ESI for statutory rule ESI-IN — rates/ceiling/continuation from Config.ESI.*.
            new("ESI_EE_IN", "Employee ESI (ESI-IN)", country, currency, "ESI-IN",
                GlobalPayrollIndiaEsiFormula.SerializeEmployeeEsiAst(),
                GlobalPayrollIndiaEsiFormula.ExpressionPreview),
            // Employee PT for statutory rule PT-TN — half-yearly FLOOR(liability/6) installments.
            new("PT_EE_TN", "Employee PT (PT-TN)", country, currency, "PT-TN",
                GlobalPayrollIndiaPtHalfYearly.SerializeEmployeePtAst(),
                GlobalPayrollIndiaPtHalfYearly.ExpressionPreview),
            // Employee TDS for statutory rule TDS-IN — progressive annual-to-monthly tax from configured slabs.
            new("TDS_EE_IN", "Employee TDS (TDS-IN)", country, currency, "TDS-IN",
                GlobalPayrollIndiaTdsFormula.SerializeEmployeeTdsAst(),
                GlobalPayrollIndiaTdsFormula.ExpressionPreview),
        };

        var statutory = new List<DemoStatutoryDef>
        {
            new("PF-IN", "Employee PF", "PF", country, 12m, 12m, 15000m, null,
                "India PF demo rates (EE/ER 12%, wage ceiling 15000)."),
            new("ESI-IN", "Employee ESI", "ESI", country, 0.75m, 3.25m, 21000m, null,
                "India ESI demo rates (EE 0.75%, ER 3.25%, wage ceiling 21000)."),
            new("PT-TN", "Tamil Nadu Professional Tax", "PT", country, null, null, null, null,
                "DRAFT — TN PT half-yearly slabs; monthly = FLOOR(liability/6), 6th month remainder. Not legally certified."),
            new("TDS-IN", "India Income Tax (TDS)", "TDS", country, null, null, null, null,
                "DRAFT — India TDS FY 2026-27 New & Old Regime progressive slabs. Not legally certified."),
        };

        var policies = new List<DemoPolicyDef>
        {
            new("POL-PAY-IN", "India Monthly Payroll Policy", country, "Monthly",
                "Default India monthly payroll policy for demo."),
        };

        var structures = new List<DemoStructureDef>
        {
            new("AETRAM-STD", "Aetram Standard", country, "Monthly", 128200m,
            [
                FixedLine("BASIC", "Basic Salary", 64100m, 1),
                FixedLine("HRA", "House Rent Allowance", 32050m, 2),
                FixedLine("LTA", "LTA", 5340m, 3),
                FixedLine("SPECIAL", "Special Allowance", 26710m, 4),
                FixedLine("OTHER_EARN", "Other Allowance", 0m, 5),
                StatutoryLine("PF", "Provident Fund", "PF-IN", 6),
                StatutoryLine("ESI", "Employee State Insurance", "ESI-IN", 7),
                StatutoryLine("PT", "Professional Tax", "PT-TN", 8),
                FixedLine("VPF", "VPF", 0m, 9),
                StatutoryLine("TDS", "TDS", null, 10),
                FixedLine("OTHER_DED", "Other Deductions", 0m, 11),
            ]),
            new("STR-STAFF", "Staff Structure", country, "Monthly", 60000m,
            [
                FixedLine("BASIC", "Basic Salary", 30000m, 1),
                FixedLine("HRA", "House Rent Allowance", 15000m, 2),
                FixedLine("SPECIAL", "Special Allowance", 15000m, 3),
                StatutoryLine("PF", "Provident Fund", "PF-IN", 4),
                StatutoryLine("ESI", "Employee State Insurance", "ESI-IN", 5),
                StatutoryLine("PT", "Professional Tax", "PT-TN", 6),
            ]),
            new("STR-LEAD", "Lead Structure", country, "Monthly", 90000m,
            [
                FixedLine("BASIC", "Basic Salary", 45000m, 1),
                FixedLine("HRA", "House Rent Allowance", 22500m, 2),
                FixedLine("SPECIAL", "Special Allowance", 22500m, 3),
                StatutoryLine("PF", "Provident Fund", "PF-IN", 4),
                StatutoryLine("PT", "Professional Tax", "PT-TN", 5),
            ]),
            new("STR-INTERN", "Intern Structure", country, "Monthly", 30000m,
            [
                FixedLine("BASIC", "Basic Salary", 30000m, 1),
            ]),
        };

        return new DemoPackageDefinition(
            "IN_STANDARD_DEMO",
            "2026.1",
            "India Standard Demo",
            country,
            currency,
            "India demo catalog aligned to India V1 DemoDataSeeder components and Staff/Lead regression structures.",
            components,
            formulas,
            statutory,
            policies,
            structures);
    }

    static DemoPackageDefinition BuildUae()
    {
        // Keep demo package aligned with UAE configuration mapper catalog (Draft stubs).
        const string country = "AE";
        const string currency = "AED";

        var components = new List<DemoComponentDef>
        {
            Comp("BASIC_SALARY", "Basic Salary", "Earnings", "Fixed", null, null, country),
            // Structure Fixed lines are source of truth for housing; AE_HOUSING_PCT remains available as optional formula.
            Comp("HOUSING", "Housing Allowance", "Earnings", "Fixed", null, null, country),
            Comp("SOCIAL_ALLOW", "Social Allowance", "Earnings", "Fixed", null, null, country),
            Comp("TRANSPORT", "Transport Allowance", "Earnings", "Fixed", null, null, country),
            Comp("INCENTIVE", "Incentives", "Earnings", "FixedAmount", null, null, country),
            Comp("VARIABLE_PAY", "Variable Pay", "Earnings", "FixedAmount", null, null, country),
            Comp("OVERTIME", "Overtime Earnings", "Earnings", "FixedAmount", null, null, country),
            Comp("TRAVEL_ALLOW", "Travel Allowance", "Earnings", "FixedAmount", null, null, country),
            Comp("OTHER_ALLOW", "Other Allowances", "Earnings", "Fixed", null, null, country),
            Comp("LEAVE_ENCASH", "Leave Encashment", "Earnings", "Formula", "AE_LEAVE_ENCASH", null, country),
            Comp("SALARY_ADVANCE", "Salary Advance Recovery", "Deduction", "FixedAmount", null, null, country),
            Comp("LOAN_RECOVERY", "Loan Recovery", "Deduction", "FixedAmount", null, null, country),
            Comp("WITHHELD_SALARY", "Withheld Salary", "Deduction", "FixedAmount", null, null, country),
            Comp("FINES_DAMAGES", "Fines / Damages", "Deduction", "FixedAmount", null, null, country),
            Comp("NOTICE_PAY", "Notice Pay Deduction", "Deduction", "FixedAmount", null, null, country),
            Comp("LOP", "Loss of Pay", "Deduction", "Formula", "AE_LOP", null, country),
            Comp("HEALTH_INS_COPAY", "Health Insurance Co-payment", "Deduction", "FixedAmount", null, null, country),
            Comp("OTHER_DED", "Other Deductions", "Deduction", "Fixed", null, null, country),
            Comp("GPSSA_EE", "GPSSA (Employee)", "Deduction", "Statutory", "GPSSA-AE", null, country),
            Comp("GPSSA_ER", "GPSSA (Employer)", "Contribution", "Statutory", "GPSSA-AE", null, country),
            Comp("GRATUITY", "Gratuity / EOS Provision", "Contribution", "Statutory", "GRATUITY-AE", null, country),
            Comp("LEAVE_SALARY", "Leave Salary", "Earnings", "Formula", "AE_LEAVE_SALARY", null, country),
            Comp("FNF_SETTLEMENT", "Full & Final Settlement", "Adjustment", "FixedAmount", null, null, country),
            Comp("WPS_FEE", "WPS Channel Fee", "Deduction", "Fixed", null, null, country),
        };

        var formulas = new List<DemoFormulaDef>
        {
            new("AE_HOUSING_PCT", "Housing 30% of Basic", country, currency, "HOUSING",
                """{"kind":"binary","op":"*","left":{"kind":"variable","name":"Salary.Basic"},"right":{"kind":"literal","number":0.3}}""",
                "Salary.Basic * 0.3"),
            new("AE_LOP", "Loss of Pay (days × daily gross)", country, currency, "LOP",
                """{"kind":"binary","op":"*","left":{"kind":"binary","op":"/","left":{"kind":"variable","name":"Salary.Gross"},"right":{"kind":"variable","name":"Attendance.PayableDays"}},"right":{"kind":"variable","name":"Attendance.LopDays"}}""",
                "Salary.Gross / Attendance.PayableDays * Attendance.LopDays"),
            new("AE_LEAVE_ENCASH", "Leave Encashment", country, currency, "LEAVE_ENCASH",
                """{"kind":"binary","op":"*","left":{"kind":"binary","op":"/","left":{"kind":"variable","name":"Salary.Basic"},"right":{"kind":"literal","number":30}},"right":{"kind":"variable","name":"Leave.EncashDays"}}""",
                "Salary.Basic / 30 * Leave.EncashDays"),
            new("AE_LEAVE_SALARY", "Leave Salary", country, currency, "LEAVE_SALARY",
                """{"kind":"variable","name":"Salary.Basic"}""",
                "Salary.Base"),
            new("AE_BASIC_FIXED", "UAE Basic (fixed input)", country, currency, "BASIC_SALARY",
                """{"kind":"variable","name":"Salary.Base"}""",
                "Salary.Base"),
        };

        var statutory = new List<DemoStatutoryDef>
        {
            new("GPSSA-AE", "UAE GPSSA / Social Security", "GPSSA", country, 0.11m, 0.15m, 70000m, null,
                "DRAFT — Law 57/2023 reference rates; legal review required."),
            new("GRATUITY-AE", "UAE End of Service / Gratuity", "Gratuity", country, null, null, null, null,
                "DRAFT — Expat EOS placeholder; not certified."),
            new("WPS-AE", "UAE WPS / SIF", "WPS", country, null, null, null, null,
                "DRAFT — WPS/SIF generation placeholder."),
        };

        var policies = new List<DemoPolicyDef>
        {
            new("POL-PAY-AE", "UAE Monthly Payroll Policy", country, "Monthly",
                "DRAFT — UAE monthly policy with LOP/approval/lock; settlement flows separate."),
        };

        var structures = new List<DemoStructureDef>
        {
            AeStructure("AE-JUNIOR", "UAE Junior / Entry", 4000m),
            AeStructure("AE-MID", "UAE Mid-Level", 8000m),
            AeStructure("AE-SENIOR", "UAE Senior", 14000m),
            AeStructure("AE-MANAGER", "UAE Manager / Leadership", 22000m),
            AeStructure("AE-ADMIN", "UAE Administration", 7000m),
            AeStructure("AE-FINANCE", "UAE Finance", 10000m),
            AeStructure("AE-HR", "UAE Human Resource Management", 9000m),
            AeStructure("AE-SALES", "UAE Marketing and Sales", 11000m),
        };

        return new DemoPackageDefinition(
            "AE_STANDARD_DEMO",
            "2026.1",
            "UAE Standard Demo",
            country,
            currency,
            "UAE Dubai payroll Draft catalog (earnings/deductions/GPSSA/Gratuity/WPS/structures).",
            components,
            formulas,
            statutory,
            policies,
            structures);

        DemoStructureDef AeStructure(string code, string name, decimal gross)
        {
            var basic = Math.Round(gross * 0.55m, 2);
            var housing = Math.Round(gross * 0.30m, 2);
            var transport = Math.Round(gross * 0.10m, 2);
            var social = Math.Round(gross * 0.03m, 2);
            var other = Math.Round(gross - basic - housing - transport - social, 2);
            return new(code, name, country, "Monthly", gross,
            [
                FixedLine("BASIC_SALARY", "Basic Salary", basic, 1),
                FixedLine("HOUSING", "Housing Allowance", housing, 2),
                FixedLine("TRANSPORT", "Transport Allowance", transport, 3),
                FixedLine("SOCIAL_ALLOW", "Social Allowance", social, 4),
                FixedLine("OTHER_ALLOW", "Other Allowances", other, 5),
                // GPSSA stays on Draft statutory adapter — do not embed as structure formula ref.
            ]);
        }
    }

    static DemoPackageDefinition BuildUs()
    {
        const string country = "US";
        const string currency = "USD";
        const string draftStatutory =
            "DRAFT — incomplete statutory configuration. Rates/limits must come from jurisdiction statutory adapters. Not legally certified. Do not publish as production-ready.";

        var components = new List<DemoComponentDef>
        {
            // Earnings
            Comp("US_BASE", "Base Salary", "Earnings", "Formula", "US_ANNUAL_SALARY_PERIOD", "ANNUAL", country),
            Comp("US_HOURLY", "Hourly Wages", "Earnings", "Formula", "US_HOURLY_CALC", "HOURLY", country),
            Comp("US_OVERTIME", "Overtime", "Earnings", "Formula", "US_OVERTIME_CALC", "HOURLY", country),
            Comp("US_BONUS", "Bonus", "Earnings", "Formula", "US_BONUS_CALC", null, country),
            Comp("US_COMMISSION", "Commission", "Earnings", "FixedAmount", null, null, country),
            Comp("US_ALLOWANCE", "Allowance", "Earnings", "Fixed", null, null, country),
            Comp("US_PTO", "Paid Time Off", "Earnings", "Formula", "US_PTO_CALC", null, country),
            // Employee deductions
            Comp("US_FED_WH", "Federal Withholding", "Deduction", "Statutory", "US_FEDERAL_WITHHOLDING", null, country),
            Comp("US_STATE_WH", "State Withholding", "Deduction", "Statutory", "US_STATE_WITHHOLDING", null, country),
            Comp("US_SOCIAL_SEC", "Social Security", "Deduction", "Statutory", "US_SOCIAL_SECURITY", null, country),
            Comp("US_MEDICARE", "Medicare", "Deduction", "Statutory", "US_MEDICARE", null, country),
            Comp("US_HEALTH", "Health Insurance", "Deduction", "FixedAmount", null, null, country),
            Comp("US_RETIREMENT", "Employee Retirement", "Deduction", "Formula", "US_RETIREMENT", null, country),
            // Employer contributions
            Comp("US_EMP_MATCH", "Employer Retirement Match", "Contribution", "Formula", "US_EMPLOYER_MATCH", null, country),
        };

        var formulas = new List<DemoFormulaDef>
        {
            new("US_ANNUAL_SALARY_PERIOD", "US Annual Salary per Pay Period", country, currency, "US_BASE",
                """{"kind":"binary","operator":"/","left":{"kind":"variable","name":"Salary.Annual"},"right":{"kind":"variable","name":"Config.PayPeriodsPerYear"}}""",
                "Salary.Annual / Config.PayPeriodsPerYear"),
            new("US_HOURLY_CALC", "US Hourly Wages", country, currency, "US_HOURLY",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Attendance.PayableHours"},"right":{"kind":"variable","name":"Salary.HourlyRate"}}""",
                "Attendance.PayableHours * Salary.HourlyRate"),
            new("US_OVERTIME_CALC", "US Overtime", country, currency, "US_OVERTIME",
                """{"kind":"binary","operator":"*","left":{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Attendance.OvertimeHours"},"right":{"kind":"variable","name":"Salary.HourlyRate"}},"right":{"kind":"variable","name":"Config.OvertimeMultiplier"}}""",
                "Attendance.OvertimeHours * Salary.HourlyRate * Config.OvertimeMultiplier"),
            new("US_BONUS_CALC", "US Bonus", country, currency, "US_BONUS",
                """{"kind":"variable","name":"Input.ApprovedBonus"}""",
                "Input.ApprovedBonus"),
            new("US_PTO_CALC", "US PTO Pay", country, currency, "US_PTO",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Leave.PtoHours"},"right":{"kind":"variable","name":"Salary.HourlyRate"}}""",
                "Leave.PtoHours * Salary.HourlyRate"),
            new("US_FEDERAL_WITHHOLDING", "US Federal Withholding (adapter)", country, currency, "US_FED_WH",
                """{"kind":"variable","name":"Statutory.FED-US"}""",
                "Statutory.FED-US"),
            new("US_STATE_WITHHOLDING", "US State Withholding (adapter)", country, currency, "US_STATE_WH",
                """{"kind":"variable","name":"Statutory.STATE-US"}""",
                "Statutory.STATE-US"),
            new("US_SOCIAL_SECURITY", "US Social Security (adapter)", country, currency, "US_SOCIAL_SEC",
                """{"kind":"variable","name":"Statutory.SS-US"}""",
                "Statutory.SS-US"),
            new("US_MEDICARE", "US Medicare (adapter)", country, currency, "US_MEDICARE",
                """{"kind":"variable","name":"Statutory.MED-US"}""",
                "Statutory.MED-US"),
            new("US_RETIREMENT", "US Employee Retirement %", country, currency, "US_RETIREMENT",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Salary.Gross"},"right":{"kind":"variable","name":"Config.EmployeeRetirementRate"}}""",
                "Salary.Gross * Config.EmployeeRetirementRate"),
            new("US_EMPLOYER_MATCH", "US Employer Retirement Match", country, currency, "US_EMP_MATCH",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Component.US_RETIREMENT"},"right":{"kind":"variable","name":"Config.EmployerMatchRate"}}""",
                "Component.US_RETIREMENT * Config.EmployerMatchRate"),
        };

        var statutory = new List<DemoStatutoryDef>
        {
            new("FED-US", "US Federal Income Tax Withholding", "Federal", country, 12m, null, null, null,
                draftStatutory + " Demo flat 12% placeholder when adapter simulates."),
            new("STATE-US", "US State Income Tax Withholding", "State", country, 0m, null, null, null,
                draftStatutory + " Requires work-state / jurisdiction on employee payroll setup."),
            new("SS-US", "US Social Security", "SocialSecurity", country, 6.2m, 6.2m, 168600m, null, draftStatutory),
            new("MED-US", "US Medicare", "Medicare", country, 1.45m, 1.45m, null, null, draftStatutory),
            new("FUTA-US", "US Employer FUTA (placeholder)", "EmployerTax", country, null, 0.6m, 7000m, null,
                draftStatutory + " Employer statutory contribution placeholder only."),
        };

        var policies = new List<DemoPolicyDef>
        {
            new("POL-PAY-US", "US Standard Payroll Policy (Biweekly)", country, "Biweekly",
                "DRAFT — supports Weekly/Biweekly/Semimonthly/Monthly. Covers salaried & hourly, OT, PTO, federal/state WH, benefits, retirement match, approval & lock. Not certified."),
            new("POL-PAY-US-WEEKLY", "US Weekly Payroll Policy", country, "Weekly",
                "DRAFT — weekly frequency variant."),
            new("POL-PAY-US-SEMIMONTHLY", "US Semimonthly Payroll Policy", country, "Semimonthly",
                "DRAFT — semimonthly frequency variant."),
            new("POL-PAY-US-MONTHLY", "US Monthly Payroll Policy", country, "Monthly",
                "DRAFT — monthly frequency variant."),
        };

        var structures = new List<DemoStructureDef>
        {
            UsStructure("US-JUNIOR", "US Junior", 45000m),
            UsStructure("US-STAFF", "US Staff", 60000m),
            UsStructure("US-SENIOR", "US Senior", 85000m),
            UsStructure("US-LEAD", "US Lead", 110000m),
            UsStructure("US-MANAGER", "US Manager", 135000m),
        };

        return new DemoPackageDefinition(
            "US_STANDARD_DEMO",
            "2026.1",
            "US Standard Demo",
            country,
            currency,
            "United States Draft demo catalog for Global Payroll workspace (components, formulas, statutory placeholders, policies, annual structures). Statutory rates not hardcoded — adapter-driven.",
            components,
            formulas,
            statutory,
            policies,
            structures);

        DemoStructureDef UsStructure(string code, string name, decimal annual) =>
            new(code, name, country, "Annual", annual,
            [
                FixedLine("US_BASE", "Base Salary", annual, 1),
                FixedLine("US_ALLOWANCE", "Allowance", 0m, 2),
                FixedLine("US_BONUS", "Bonus", 0m, 3),
                FixedLine("US_OVERTIME", "Overtime", 0m, 4),
                StatutoryLine("US_FED_WH", "Federal Withholding", "FED-US", 5),
                StatutoryLine("US_STATE_WH", "State Withholding", "STATE-US", 6),
                StatutoryLine("US_SOCIAL_SEC", "Social Security", "SS-US", 7),
                StatutoryLine("US_MEDICARE", "Medicare", "MED-US", 8),
                FixedLine("US_RETIREMENT", "Employee Retirement", 0m, 9),
                FixedLine("US_EMP_MATCH", "Employer Retirement Match", 0m, 10),
            ]);
    }

    static DemoPackageDefinition BuildUk()
    {
        // Canonical Global Payroll UK country code is GB (see Country Pack UK_PAYE).
        const string country = "GB";
        const string currency = "GBP";
        const string draftStatutory =
            "DRAFT — incomplete statutory configuration. PAYE/NI/Pension/Student Loan rates and thresholds must come from statutory adapters. Not legally certified. Do not publish as production-ready.";

        var components = new List<DemoComponentDef>
        {
            // Earnings
            Comp("UK_BASIC", "Basic Salary", "Earnings", "Formula", "UK_ANNUAL_SALARY_PERIOD", "ANNUAL", country),
            Comp("UK_HOURLY", "Hourly Wages", "Earnings", "Formula", "UK_HOURLY_CALC", "HOURLY", country),
            Comp("UK_OVERTIME", "Overtime", "Earnings", "Formula", "UK_OVERTIME_CALC", "HOURLY", country),
            Comp("UK_BONUS", "Bonus", "Earnings", "Formula", "UK_BONUS_CALC", null, country),
            Comp("UK_COMMISSION", "Commission", "Earnings", "FixedAmount", null, null, country),
            Comp("UK_ALLOWANCE", "Allowance", "Earnings", "Fixed", null, null, country),
            Comp("UK_HOLIDAY_PAY", "Holiday Pay", "Earnings", "Formula", "UK_HOLIDAY_PAY", null, country),
            // Employee deductions
            Comp("UK_PAYE", "PAYE Income Tax", "Deduction", "Statutory", "UK_PAYE", null, country),
            Comp("UK_EE_NI", "Employee National Insurance", "Deduction", "Statutory", "UK_EMPLOYEE_NI", null, country),
            Comp("UK_PENSION_EE", "Employee Pension", "Deduction", "Formula", "UK_PENSION_EE", null, country),
            Comp("UK_STUDENT_LOAN", "Student Loan", "Deduction", "Statutory", "UK_STUDENT_LOAN", null, country),
            Comp("UK_OTHER_DED", "Other Deductions", "Deduction", "Fixed", null, null, country),
            // Employer contributions
            Comp("UK_ER_NI", "Employer National Insurance", "Contribution", "Statutory", "UK_EMPLOYER_NI", null, country),
            Comp("UK_PENSION_ER", "Employer Pension", "Contribution", "Formula", "UK_PENSION_ER", null, country),
        };

        var formulas = new List<DemoFormulaDef>
        {
            new("UK_ANNUAL_SALARY_PERIOD", "UK Annual Salary per Pay Period", country, currency, "UK_BASIC",
                """{"kind":"binary","operator":"/","left":{"kind":"variable","name":"Salary.Annual"},"right":{"kind":"variable","name":"Config.PayPeriodsPerYear"}}""",
                "Salary.Annual / Config.PayPeriodsPerYear"),
            new("UK_HOURLY_CALC", "UK Hourly Wages", country, currency, "UK_HOURLY",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Attendance.PayableHours"},"right":{"kind":"variable","name":"Salary.HourlyRate"}}""",
                "Attendance.PayableHours * Salary.HourlyRate"),
            new("UK_OVERTIME_CALC", "UK Overtime", country, currency, "UK_OVERTIME",
                """{"kind":"binary","operator":"*","left":{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Attendance.OvertimeHours"},"right":{"kind":"variable","name":"Salary.HourlyRate"}},"right":{"kind":"variable","name":"Config.OvertimeMultiplier"}}""",
                "Attendance.OvertimeHours * Salary.HourlyRate * Config.OvertimeMultiplier"),
            new("UK_BONUS_CALC", "UK Bonus", country, currency, "UK_BONUS",
                """{"kind":"variable","name":"Input.ApprovedBonus"}""",
                "Input.ApprovedBonus"),
            new("UK_HOLIDAY_PAY", "UK Holiday Pay", country, currency, "UK_HOLIDAY_PAY",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Leave.HolidayHours"},"right":{"kind":"variable","name":"Salary.HourlyRate"}}""",
                "Leave.HolidayHours * Salary.HourlyRate"),
            new("UK_PAYE", "UK PAYE (adapter)", country, currency, "UK_PAYE",
                """{"kind":"variable","name":"Statutory.PAYE-GB"}""",
                "Statutory.PAYE-GB"),
            new("UK_EMPLOYEE_NI", "UK Employee NI (adapter)", country, currency, "UK_EE_NI",
                """{"kind":"variable","name":"Statutory.NI-EE-GB"}""",
                "Statutory.NI-EE-GB"),
            new("UK_EMPLOYER_NI", "UK Employer NI (adapter)", country, currency, "UK_ER_NI",
                """{"kind":"variable","name":"Statutory.NI-ER-GB"}""",
                "Statutory.NI-ER-GB"),
            new("UK_PENSION_EE", "UK Employee Pension %", country, currency, "UK_PENSION_EE",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Salary.Gross"},"right":{"kind":"variable","name":"Config.EmployeePensionRate"}}""",
                "Salary.Gross * Config.EmployeePensionRate"),
            new("UK_PENSION_ER", "UK Employer Pension %", country, currency, "UK_PENSION_ER",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Salary.Gross"},"right":{"kind":"variable","name":"Config.EmployerPensionRate"}}""",
                "Salary.Gross * Config.EmployerPensionRate"),
            new("UK_STUDENT_LOAN", "UK Student Loan (adapter)", country, currency, "UK_STUDENT_LOAN",
                """{"kind":"variable","name":"Statutory.STUDENT-LOAN-GB"}""",
                "Statutory.STUDENT-LOAN-GB"),
        };

        var statutory = new List<DemoStatutoryDef>
        {
            new("PAYE-GB", "UK PAYE Income Tax", "PAYE", country, null, null, null, null,
                draftStatutory + " Adapter uses demo monthly bands."),
            new("NI-EE-GB", "UK Employee National Insurance", "NI", country, 8m, null, null, null, draftStatutory),
            new("NI-ER-GB", "UK Employer National Insurance", "NI", country, null, 13.8m, null, null, draftStatutory),
            new("PENSION-GB", "UK Workplace Pension", "Pension", country, 5m, 3m, null, null, draftStatutory),
            new("STUDENT-LOAN-GB", "UK Student Loan", "StudentLoan", country, 9m, null, null, null, draftStatutory),
        };

        var policies = new List<DemoPolicyDef>
        {
            new("POL-PAY-GB", "UK Standard Payroll Policy (Monthly)", country, "Monthly",
                "DRAFT — supports Weekly/Fortnightly/Four-weekly/Monthly. Covers PAYE, NI, pension, student loan, holiday pay, OT, bonus, approval & lock. Not certified."),
            new("POL-PAY-GB-WEEKLY", "UK Weekly Payroll Policy", country, "Weekly",
                "DRAFT — weekly frequency variant."),
            new("POL-PAY-GB-FORTNIGHTLY", "UK Fortnightly Payroll Policy", country, "Fortnightly",
                "DRAFT — fortnightly frequency variant."),
            new("POL-PAY-GB-FOURWEEKLY", "UK Four-weekly Payroll Policy", country, "FourWeekly",
                "DRAFT — four-weekly frequency variant."),
        };

        var structures = new List<DemoStructureDef>
        {
            UkStructure("UK-JUNIOR", "UK Junior", 25000m),
            UkStructure("UK-STAFF", "UK Staff", 32000m),
            UkStructure("UK-SENIOR", "UK Senior", 45000m),
            UkStructure("UK-LEAD", "UK Lead", 60000m),
            UkStructure("UK-MANAGER", "UK Manager", 80000m),
        };

        return new DemoPackageDefinition(
            "UK_STANDARD_DEMO",
            "2026.1",
            "UK Standard Demo",
            country,
            currency,
            "United Kingdom (GB) Draft demo catalog for Global Payroll workspace. Statutory rates not hardcoded — adapter-driven. Uses canonical country code GB.",
            components,
            formulas,
            statutory,
            policies,
            structures);

        DemoStructureDef UkStructure(string code, string name, decimal annual) =>
            new(code, name, country, "Annual", annual,
            [
                FixedLine("UK_BASIC", "Basic Salary", annual, 1),
                FixedLine("UK_ALLOWANCE", "Allowance", 0m, 2),
                FixedLine("UK_BONUS", "Bonus", 0m, 3),
                FixedLine("UK_HOLIDAY_PAY", "Holiday Pay", 0m, 4),
                StatutoryLine("UK_PAYE", "PAYE Income Tax", "PAYE-GB", 5),
                StatutoryLine("UK_EE_NI", "Employee National Insurance", "NI-EE-GB", 6),
                FixedLine("UK_PENSION_EE", "Employee Pension", 0m, 7),
                StatutoryLine("UK_ER_NI", "Employer National Insurance", "NI-ER-GB", 8),
                FixedLine("UK_PENSION_ER", "Employer Pension", 0m, 9),
                StatutoryLine("UK_STUDENT_LOAN", "Student Loan", "STUDENT-LOAN-GB", 10),
            ]);
    }

    static DemoPackageDefinition BuildSriLanka()
    {
        const string country = "LK";
        const string currency = "LKR";
        const string draftStatutory =
            "DRAFT — demo statutory rates for EPF/ETF/APIT only. Not IRD-certified. Do not publish as production-ready.";

        var components = new List<DemoComponentDef>
        {
            Comp("LK_BASIC", "Basic Salary", "Earnings", "Formula", "LK_BASIC_PCT", "MASTER", country),
            Comp("LK_ALLOWANCE", "Cost of Living Allowance", "Earnings", "Formula", "LK_COLA", "LK_BASIC", country),
            Comp("LK_BONUS", "Bonus", "Earnings", "FixedAmount", null, null, country),
            Comp("LK_OT", "Overtime", "Earnings", "Formula", "LK_OT", null, country),
            Comp("LK_EPF_EE", "EPF (Employee)", "Deduction", "Statutory", "LK_EPF_EE", null, country),
            Comp("LK_APIT", "APIT", "Deduction", "Statutory", "LK_APIT", null, country),
            Comp("LK_OTHER_DED", "Other Deductions", "Deduction", "Fixed", null, null, country),
            Comp("LK_EPF_ER", "EPF (Employer)", "Contribution", "Statutory", "LK_EPF_ER", null, country),
            Comp("LK_ETF_ER", "ETF (Employer)", "Contribution", "Statutory", "LK_ETF_ER", null, country),
        };

        var formulas = new List<DemoFormulaDef>
        {
            new("LK_BASIC_PCT", "Basic 60% of Master", country, currency, "LK_BASIC",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Salary.Base"},"right":{"kind":"literal","number":0.6}}""",
                "Salary.Base * 0.6"),
            new("LK_COLA", "COLA 20% of Basic", country, currency, "LK_ALLOWANCE",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Component.LK_BASIC"},"right":{"kind":"literal","number":0.2}}""",
                "Component.LK_BASIC * 0.2"),
            new("LK_OT", "Overtime", country, currency, "LK_OT",
                """{"kind":"binary","operator":"*","left":{"kind":"variable","name":"Attendance.OvertimeHours"},"right":{"kind":"variable","name":"Salary.HourlyRate"}}""",
                "Attendance.OvertimeHours * Salary.HourlyRate"),
            new("LK_EPF_EE", "EPF Employee (adapter)", country, currency, "LK_EPF_EE",
                """{"kind":"variable","name":"Statutory.EPF-LK"}""",
                "Statutory.EPF-LK"),
            new("LK_EPF_ER", "EPF Employer (adapter)", country, currency, "LK_EPF_ER",
                """{"kind":"variable","name":"Statutory.EPF-LK_ER"}""",
                "Statutory.EPF-LK_ER"),
            new("LK_ETF_ER", "ETF Employer (adapter)", country, currency, "LK_ETF_ER",
                """{"kind":"variable","name":"Statutory.ETF-LK"}""",
                "Statutory.ETF-LK"),
            new("LK_APIT", "APIT (adapter)", country, currency, "LK_APIT",
                """{"kind":"variable","name":"Statutory.APIT-LK"}""",
                "Statutory.APIT-LK"),
        };

        var statutory = new List<DemoStatutoryDef>
        {
            new("EPF-LK", "Employees Provident Fund", "EPF", country, 8m, 12m, null, null, draftStatutory),
            new("ETF-LK", "Employees Trust Fund", "ETF", country, null, 3m, null, null, draftStatutory),
            new("APIT-LK", "Advance Personal Income Tax", "APIT", country, null, null, null, null, draftStatutory),
        };

        var policies = new List<DemoPolicyDef>
        {
            new("POL-PAY-LK", "Sri Lanka Monthly Payroll Policy", country, "Monthly",
                "DRAFT — monthly payroll with EPF, ETF, APIT demo statutory."),
        };

        var structures = new List<DemoStructureDef>
        {
            LkStructure("LK-JUNIOR", "Junior", 75000m),
            LkStructure("LK-STAFF", "Staff", 120000m),
            LkStructure("LK-SENIOR", "Senior", 180000m),
            LkStructure("LK-LEAD", "Lead", 250000m),
        };

        return new DemoPackageDefinition(
            "LK_STANDARD_DEMO",
            "2026.1",
            "Sri Lanka Standard Demo",
            country,
            currency,
            "Sri Lanka demo catalog (EPF, ETF, APIT statutory adapters).",
            components,
            formulas,
            statutory,
            policies,
            structures);

        DemoStructureDef LkStructure(string code, string name, decimal gross) =>
            new(code, name, country, "Monthly", gross,
            [
                FixedLine("LK_BASIC", "Basic Salary", gross * 0.6m, 1),
                FixedLine("LK_ALLOWANCE", "Cost of Living Allowance", gross * 0.2m, 2),
                FixedLine("LK_BONUS", "Bonus", 0m, 3),
                StatutoryLine("LK_EPF_EE", "EPF (Employee)", "EPF-LK", 4),
                StatutoryLine("LK_APIT", "APIT", "APIT-LK", 5),
                StatutoryLine("LK_EPF_ER", "EPF (Employer)", "EPF-LK", 6),
                StatutoryLine("LK_ETF_ER", "ETF (Employer)", "ETF-LK", 7),
            ]);
    }

    static DemoComponentDef Comp(
        string code,
        string name,
        string category,
        string calculationType,
        string? formulaReference,
        string? calculationBase,
        string country) =>
        new(code, name, category, calculationType, formulaReference, calculationBase, country);

    static DemoStructureLineDef FixedLine(string code, string name, decimal amount, int order) =>
        new(code, name, "Fixed", amount, null, null, null, order);

    static DemoStructureLineDef StatutoryLine(string code, string name, string? ruleCode, int order) =>
        new(code, name, "Statutory", null, null, null, ruleCode, order);
}

public sealed record DemoPackageDefinition(
    string PackageCode,
    string PackageVersion,
    string Name,
    string CountryCode,
    string CurrencyCode,
    string Description,
    IReadOnlyList<DemoComponentDef> Components,
    IReadOnlyList<DemoFormulaDef> Formulas,
    IReadOnlyList<DemoStatutoryDef> StatutoryRules,
    IReadOnlyList<DemoPolicyDef> Policies,
    IReadOnlyList<DemoStructureDef> Structures);

public sealed record DemoComponentDef(
    string Code,
    string Name,
    string Category,
    string CalculationType,
    string? FormulaReference,
    string? CalculationBase,
    string CountryCode);

public sealed record DemoFormulaDef(
    string Code,
    string Name,
    string CountryCode,
    string CurrencyCode,
    string? MappedComponentCode,
    string AstJson,
    string ExpressionPreview);

public sealed record DemoStatutoryDef(
    string Code,
    string Name,
    string RuleType,
    string CountryCode,
    decimal? EmployeeRate,
    decimal? EmployerRate,
    decimal? WageCeiling,
    decimal? ContributionCeiling,
    string? Notes);

public sealed record DemoPolicyDef(
    string Code,
    string Name,
    string CountryCode,
    string PayrollFrequency,
    string? Notes);

public sealed record DemoStructureDef(
    string Code,
    string Name,
    string CountryCode,
    string SalaryBasis,
    decimal ReferenceGross,
    IReadOnlyList<DemoStructureLineDef> Lines);

public sealed record DemoStructureLineDef(
    string ComponentCode,
    string ComponentName,
    string LineType,
    decimal? FixedAmount,
    decimal? PercentOfBase,
    string? PercentBase,
    string? FormulaReference,
    int SortOrder);
