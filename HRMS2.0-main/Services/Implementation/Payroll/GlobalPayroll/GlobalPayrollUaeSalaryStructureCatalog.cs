#nullable enable
namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Canonical seven UAE (AE / AED) Global Payroll salary structures with exact component,
/// formula, and statutory mappings. Seeded idempotently in Draft without overwriting published structures.
/// </summary>
public static class GlobalPayrollUaeSalaryStructureCatalog
{
    public const string CountryCode = "AE";
    public const string CurrencyCode = "AED";

    public sealed record UaeStructureLineSpec(
        string ComponentCode,
        string ComponentName,
        string Category,
        string LineType,
        string? FormulaReference,
        bool IsMandatory,
        int SortOrder);

    public sealed record UaeSalaryStructureSpec(
        string Code,
        string Name,
        string EmployeeCategory,
        IReadOnlyList<string> EligibleCategories,
        string SalaryBasis,
        string Description,
        IReadOnlyList<UaeStructureLineSpec> Lines);

    static UaeStructureLineSpec Line(
        string code,
        string name,
        string category,
        string lineType,
        string? formulaRef,
        bool mandatory,
        int order) =>
        new(code, name, category, lineType, formulaRef, mandatory, order);

    public static readonly IReadOnlyList<UaeSalaryStructureSpec> Structures =
    [
        // 1. AE-STD — UAE Standard Salary Structure (General Employees)
        new(
            Code: "AE-STD",
            Name: "UAE Standard Salary Structure",
            EmployeeCategory: "General Employees",
            EligibleCategories: ["General Employees", "Regular", "Confirmed"],
            SalaryBasis: "Monthly",
            Description: "Standard UAE monthly salary structure for general employees with fixed earnings (BASIC/HOUSING/TRANSPORT/OTHER balance), approved variable/reimbursement/OT/leave, deductions, statutory, and employer liabilities.",
            Lines:
            [
                Line("BASIC", "Basic Salary", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_BASIC_PCT", true, 10),
                Line("HOUSING", "Housing Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_HOUSING_PCT", true, 20),
                Line("TRANSPORT", "Transport Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "TRANSPORT", false, 30),
                Line("OTHER", "Other Fixed Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_OTHER_BALANCE", true, 40),
                Line("VARIABLE_PAY", "Variable Pay", GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings, "Formula", "UAE_VARIABLE_PAY", false, 50),
                Line("TRAVEL_REIMBURSEMENT", "Travel Reimbursement", GlobalPayrollUaeComponentCatalog.CategoryReimbursements, "Formula", "UAE_TRAVEL_REIMBURSEMENT", false, 60),
                Line("OVERTIME", "Overtime", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_OVERTIME", false, 70),
                Line("LEAVE_ENCASHMENT", "Leave Encashment", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_LEAVE_ENCASHMENT", false, 80),
                Line("LOAN_EMI", "Loan EMI", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOAN_EMI", false, 90),
                Line("LOP", "Loss of Pay (LOP)", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOP", false, 100),
                Line("GPSSA", "GPSSA Pension (Employee)", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GPSSA", false, 110),
                Line("GCC_SOCIAL_INSURANCE", "GCC Social Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GCC-SOCIAL", false, 120),
                Line("ILOE", "ILOE Unemployment Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-ILOE", false, 130),
                Line("EMPLOYER_PENSION", "Employer Pension Contribution", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EMPLOYER-PENSION", false, 140),
                Line("EOSB_GRATUITY", "End of Service Gratuity (EOSB)", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EOSB", false, 150),
            ]),

        // 2. AE-MGMT — UAE Management Salary Structure (Managers and Senior Leadership)
        new(
            Code: "AE-MGMT",
            Name: "UAE Management Salary Structure",
            EmployeeCategory: "Managers and Senior Leadership",
            EligibleCategories: ["Managers and Senior Leadership", "Management", "Executive"],
            SalaryBasis: "Monthly",
            Description: "UAE management and senior leadership salary structure including fixed earnings, variable pay, travel reimbursement, health co-pay, statutory, and employer liabilities.",
            Lines:
            [
                Line("BASIC", "Basic Salary", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_BASIC_PCT", true, 10),
                Line("HOUSING", "Housing Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_HOUSING_PCT", true, 20),
                Line("TRANSPORT", "Transport Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "TRANSPORT", false, 30),
                Line("OTHER", "Other Fixed Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_OTHER_BALANCE", true, 40),
                Line("VARIABLE_PAY", "Variable Pay", GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings, "Formula", "UAE_VARIABLE_PAY", false, 50),
                Line("TRAVEL_REIMBURSEMENT", "Travel Reimbursement", GlobalPayrollUaeComponentCatalog.CategoryReimbursements, "Formula", "UAE_TRAVEL_REIMBURSEMENT", false, 60),
                Line("OVERTIME", "Overtime", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_OVERTIME", false, 70),
                Line("LEAVE_ENCASHMENT", "Leave Encashment", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_LEAVE_ENCASHMENT", false, 80),
                Line("LOAN_EMI", "Loan EMI", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOAN_EMI", false, 90),
                Line("HEALTH_COPAY", "Health Insurance Co-Pay", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_HEALTH_COPAY", false, 100),
                Line("LOP", "Loss of Pay (LOP)", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOP", false, 110),
                Line("GPSSA", "GPSSA Pension (Employee)", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GPSSA", false, 120),
                Line("GCC_SOCIAL_INSURANCE", "GCC Social Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GCC-SOCIAL", false, 130),
                Line("ILOE", "ILOE Unemployment Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-ILOE", false, 140),
                Line("EMPLOYER_PENSION", "Employer Pension Contribution", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EMPLOYER-PENSION", false, 150),
                Line("EOSB_GRATUITY", "End of Service Gratuity (EOSB)", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EOSB", false, 160),
            ]),

        // 3. AE-PRO — UAE Professional Salary Structure (Technical and Professional Employees)
        new(
            Code: "AE-PRO",
            Name: "UAE Professional Salary Structure",
            EmployeeCategory: "Technical and Professional Employees",
            EligibleCategories: ["Technical and Professional Employees", "Professional", "Engineering", "HR", "Finance"],
            SalaryBasis: "Monthly",
            Description: "UAE technical and professional salary structure for developers, engineers, HR, and finance specialists.",
            Lines:
            [
                Line("BASIC", "Basic Salary", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_BASIC_PCT", true, 10),
                Line("HOUSING", "Housing Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_HOUSING_PCT", true, 20),
                Line("TRANSPORT", "Transport Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "TRANSPORT", false, 30),
                Line("OTHER", "Other Fixed Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_OTHER_BALANCE", true, 40),
                Line("VARIABLE_PAY", "Variable Pay", GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings, "Formula", "UAE_VARIABLE_PAY", false, 50),
                Line("TRAVEL_REIMBURSEMENT", "Travel Reimbursement", GlobalPayrollUaeComponentCatalog.CategoryReimbursements, "Formula", "UAE_TRAVEL_REIMBURSEMENT", false, 60),
                Line("OVERTIME", "Overtime", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_OVERTIME", false, 70),
                Line("LEAVE_ENCASHMENT", "Leave Encashment", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_LEAVE_ENCASHMENT", false, 80),
                Line("LOAN_EMI", "Loan EMI", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOAN_EMI", false, 90),
                Line("LOP", "Loss of Pay (LOP)", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOP", false, 100),
                Line("HEALTH_COPAY", "Health Insurance Co-Pay", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_HEALTH_COPAY", false, 110),
                Line("GPSSA", "GPSSA Pension (Employee)", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GPSSA", false, 120),
                Line("GCC_SOCIAL_INSURANCE", "GCC Social Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GCC-SOCIAL", false, 130),
                Line("ILOE", "ILOE Unemployment Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-ILOE", false, 140),
                Line("EMPLOYER_PENSION", "Employer Pension Contribution", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EMPLOYER-PENSION", false, 150),
                Line("EOSB_GRATUITY", "End of Service Gratuity (EOSB)", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EOSB", false, 160),
            ]),

        // 4. AE-SALES — UAE Sales Salary Structure (Sales and Business Development)
        new(
            Code: "AE-SALES",
            Name: "UAE Sales Salary Structure",
            EmployeeCategory: "Sales and Business Development",
            EligibleCategories: ["Sales and Business Development", "Sales", "Business Development"],
            SalaryBasis: "Monthly",
            Description: "UAE sales and business development salary structure with fixed earnings plus approved sales incentive commission and variable pay.",
            Lines:
            [
                Line("BASIC", "Basic Salary", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_BASIC_PCT", true, 10),
                Line("HOUSING", "Housing Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_HOUSING_PCT", true, 20),
                Line("TRANSPORT", "Transport Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "TRANSPORT", false, 30),
                Line("OTHER", "Other Fixed Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_OTHER_BALANCE", true, 40),
                Line("SALES_INCENTIVE", "Sales Incentive", GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings, "Formula", "UAE_SALES_INCENTIVE", false, 50),
                Line("VARIABLE_PAY", "Variable Pay", GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings, "Formula", "UAE_VARIABLE_PAY", false, 60),
                Line("TRAVEL_REIMBURSEMENT", "Travel Reimbursement", GlobalPayrollUaeComponentCatalog.CategoryReimbursements, "Formula", "UAE_TRAVEL_REIMBURSEMENT", false, 70),
                Line("OVERTIME", "Overtime", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_OVERTIME", false, 80),
                Line("LEAVE_ENCASHMENT", "Leave Encashment", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_LEAVE_ENCASHMENT", false, 90),
                Line("LOAN_EMI", "Loan EMI", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOAN_EMI", false, 100),
                Line("LOP", "Loss of Pay (LOP)", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOP", false, 110),
                Line("GPSSA", "GPSSA Pension (Employee)", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GPSSA", false, 120),
                Line("GCC_SOCIAL_INSURANCE", "GCC Social Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GCC-SOCIAL", false, 130),
                Line("ILOE", "ILOE Unemployment Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-ILOE", false, 140),
                Line("EMPLOYER_PENSION", "Employer Pension Contribution", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EMPLOYER-PENSION", false, 150),
                Line("EOSB_GRATUITY", "End of Service Gratuity (EOSB)", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EOSB", false, 160),
            ]),

        // 5. AE-HOURLY — UAE Hourly/Wage-Based Salary Structure (Hourly-Paid Employees)
        new(
            Code: "AE-HOURLY",
            Name: "UAE Hourly/Wage-Based Salary Structure",
            EmployeeCategory: "Hourly-Paid Employees",
            EligibleCategories: ["Hourly-Paid Employees", "Hourly", "Wage-Based"],
            SalaryBasis: "Hourly",
            Description: "UAE hourly wage salary structure calculated from approved working hours and effective-dated hourly rate (UAE_HOURLY_BASIC) with overtime, LOP, and eligibility-driven statutory/employer liabilities.",
            Lines:
            [
                Line("BASIC", "Basic Salary", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_HOURLY_BASIC", true, 10),
                Line("OTHER", "Other Fixed Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_OTHER_BALANCE", false, 20),
                Line("TRAVEL_REIMBURSEMENT", "Travel Reimbursement", GlobalPayrollUaeComponentCatalog.CategoryReimbursements, "Formula", "UAE_TRAVEL_REIMBURSEMENT", false, 30),
                Line("OVERTIME", "Overtime", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_OVERTIME", false, 40),
                Line("LOAN_EMI", "Loan EMI", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOAN_EMI", false, 50),
                Line("LOP", "Loss of Pay (LOP)", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOP", false, 60),
                Line("GPSSA", "GPSSA Pension (Employee)", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GPSSA", false, 70),
                Line("GCC_SOCIAL_INSURANCE", "GCC Social Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GCC-SOCIAL", false, 80),
                Line("ILOE", "ILOE Unemployment Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-ILOE", false, 90),
                Line("EMPLOYER_PENSION", "Employer Pension Contribution", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EMPLOYER-PENSION", false, 100),
                Line("EOSB_GRATUITY", "End of Service Gratuity (EOSB)", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EOSB", false, 110),
            ]),

        // 6. AE-PART — UAE Part-Time Salary Structure (Part-Time Employees)
        new(
            Code: "AE-PART",
            Name: "UAE Part-Time Salary Structure",
            EmployeeCategory: "Part-Time Employees",
            EligibleCategories: ["Part-Time Employees", "Part-Time"],
            SalaryBasis: "PartTime",
            Description: "UAE part-time salary structure supporting effective-dated working hours and prorated or agreed part-time salary (UAE_PARTTIME_BASIC), without assuming statutory exemptions.",
            Lines:
            [
                Line("BASIC", "Basic Salary", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_PARTTIME_BASIC", true, 10),
                Line("TRANSPORT", "Transport Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "TRANSPORT", false, 20),
                Line("OTHER", "Other Fixed Allowance", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_OTHER_BALANCE", false, 30),
                Line("VARIABLE_PAY", "Variable Pay", GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings, "Formula", "UAE_VARIABLE_PAY", false, 40),
                Line("TRAVEL_REIMBURSEMENT", "Travel Reimbursement", GlobalPayrollUaeComponentCatalog.CategoryReimbursements, "Formula", "UAE_TRAVEL_REIMBURSEMENT", false, 50),
                Line("OVERTIME", "Overtime", GlobalPayrollUaeComponentCatalog.CategoryAdditionalEarnings, "Formula", "UAE_OVERTIME", false, 60),
                Line("LOP", "Loss of Pay (LOP)", GlobalPayrollUaeComponentCatalog.CategoryEmployeeDeductions, "Formula", "UAE_LOP", false, 70),
                Line("GPSSA", "GPSSA Pension (Employee)", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GPSSA", false, 80),
                Line("GCC_SOCIAL_INSURANCE", "GCC Social Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-GCC-SOCIAL", false, 90),
                Line("ILOE", "ILOE Unemployment Insurance", GlobalPayrollUaeComponentCatalog.CategoryStatutory, "Statutory", "UAE-ILOE", false, 100),
                Line("EMPLOYER_PENSION", "Employer Pension Contribution", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EMPLOYER-PENSION", false, 110),
                Line("EOSB_GRATUITY", "End of Service Gratuity (EOSB)", GlobalPayrollUaeComponentCatalog.CategoryEmployerLiabilities, "Statutory", "UAE-EOSB", false, 120),
            ]),

        // 7. AE-INTERN — UAE Intern Salary Structure (Interns and Trainees)
        new(
            Code: "AE-INTERN",
            Name: "UAE Intern Salary Structure",
            EmployeeCategory: "Interns and Trainees",
            EligibleCategories: ["Interns and Trainees", "Intern", "Trainee"],
            SalaryBasis: "Monthly",
            Description: "UAE internship stipend salary structure using existing BASIC component (UAE_INTERN_STIPEND) plus optional variable pay and travel reimbursement. Statutory/EOSB components are omitted by default and applied only per explicit employee classification.",
            Lines:
            [
                Line("BASIC", "Basic Salary (Internship Stipend)", GlobalPayrollUaeComponentCatalog.CategoryFixedEarnings, "Formula", "UAE_INTERN_STIPEND", true, 10),
                Line("VARIABLE_PAY", "Variable Pay", GlobalPayrollUaeComponentCatalog.CategoryVariableEarnings, "Formula", "UAE_VARIABLE_PAY", false, 20),
                Line("TRAVEL_REIMBURSEMENT", "Travel Reimbursement", GlobalPayrollUaeComponentCatalog.CategoryReimbursements, "Formula", "UAE_TRAVEL_REIMBURSEMENT", false, 30),
            ]),
    ];
}
