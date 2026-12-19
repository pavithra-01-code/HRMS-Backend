using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

/// <summary>
/// Seeds a user-friendly, role-based payroll catalog when a company has no components yet:
/// shared components + statutory rules + department-scoped salary structures
/// (Developer / Sales / Leadership / General Staff) + default payslip template.
/// </summary>
public static class AetramPayrollCatalog
{
    public static async Task EnsureAsync(HrmsDbContext db, long companyId, CancellationToken cancellationToken)
    {
        var hasComponents = await db.PayrollComponents.AnyAsync(
            row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        var hasStructures = await db.SalaryStructures.AnyAsync(
            row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken);
        if (hasComponents && hasStructures)
        {
            // Catalog already customized — fill TDS slabs + runtime employer/LOP codes (never overwrite).
            await EnsureTaxYearlyAsync(db, companyId, cancellationToken);
            await EnsureRuntimeComponentsAsync(db, companyId, cancellationToken);
            await EmployeeCategoryCatalog.EnsureLookupsAsync(db, companyId, cancellationToken);
            return;
        }

        if (hasComponents && !hasStructures)
        {
            // Complete a partial catalog (components exist, structures were never created).
            // Do not fail the whole payroll-setup list if structure seed hits a transient issue —
            // statutory rules / components must still be readable.
            try
            {
                await SeedStructuresAndTemplateAsync(db, companyId, cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.ChangeTracker.Clear();
            }
            await EnsureTaxYearlyAsync(db, companyId, cancellationToken);
            await EnsureRuntimeComponentsAsync(db, companyId, cancellationToken);
            await EmployeeCategoryCatalog.EnsureLookupsAsync(db, companyId, cancellationToken);
            return;
        }

        await EmployeeCategoryCatalog.EnsureLookupsAsync(db, companyId, cancellationToken);

        var now = DateTime.UtcNow;
        var from = new DateOnly(2025, 4, 1);

        // Idempotent seed: skip codes already present (handles races / partial catalogs).
        // AnyAsync above can be false under concurrency while another request already inserted BASIC.
        var takenComponentCodes = new HashSet<string>(
            await db.PayrollComponents.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted)
                .Select(row => row.Code)
                .ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);
        var takenRuleCodes = new HashSet<string>(
            await db.PayrollStatutoryRules.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted)
                .Select(row => row.RuleCode)
                .ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);

        var pendingAdds = false;
        foreach (var spec in SharedComponents)
        {
            if (takenComponentCodes.Contains(spec.Code)) continue;
            db.PayrollComponents.Add(new PayrollComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = spec.Code,
                Name = spec.Name,
                ComponentType = spec.ComponentType,
                FormulaType = spec.FormulaType,
                Percentage = spec.Percentage,
                PercentageOf = spec.PercentageOf,
                DefaultAmount = spec.Amount,
                IsProratable = spec.Proratable,
                IsPfEligible = spec.PfEligible,
                IsEsiEligible = spec.EsiEligible,
                IsTaxable = spec.Taxable,
                IncludeInGross = spec.ComponentType is "Earning" or "Reimbursement",
                Applicability = "All",
                DisplayOrder = spec.Order,
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = now
            });
            takenComponentCodes.Add(spec.Code);
            pendingAdds = true;
        }

        foreach (var rule in Statutes)
        {
            if (takenRuleCodes.Contains(rule.Code)) continue;
            var isPt = rule.Type.Equals("PT", StringComparison.OrdinalIgnoreCase);
            db.PayrollStatutoryRules.Add(new PayrollStatutoryRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                RuleCode = rule.Code,
                Name = rule.Name,
                RuleType = rule.Type,
                State = isPt ? "TN" : null,
                EmployeeRate = rule.Rate,
                EmployerRate = rule.EmployerRate,
                MaxSalary = rule.MaxSalary,
                FixedAmount = rule.FixedAmount,
                DeductionMonths = rule.DeductionMonths,
                BandsCsv = isPt ? PtPolicy.CompanyBandsCsv : rule.BandsCsv,
                ConditionsJson = isPt ? PtPolicy.DefaultHalfYearlyConditionsJson() : null,
                WageBaseType = isPt ? "PtEligible" : null,
                ConfigStatus = "Approved",
                SourceReference = "Role-based Aetram catalog — review before production use",
                Applicability = "All",
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = now
            });
            takenRuleCodes.Add(rule.Code);
            pendingAdds = true;
        }

        if (pendingAdds)
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Concurrent EnsureAsync won the race — clear tracked inserts and continue.
                db.ChangeTracker.Clear();
            }
        }

        try
        {
            await SeedStructuresAndTemplateAsync(db, companyId, cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }

        await EnsureTaxYearlyAsync(db, companyId, cancellationToken);
        await EnsureRuntimeComponentsAsync(db, companyId, cancellationToken);
    }

    /// <summary>
    /// Ensures payslip runtime codes (LOP + employer contributions) exist even when the company
    /// already has a customized component catalog. Missing codes are added; existing rows are left alone.
    /// </summary>
    public static async Task EnsureRuntimeComponentsAsync(HrmsDbContext db, long companyId, CancellationToken cancellationToken)
    {
        var existing = await db.PayrollComponents.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .Select(row => row.Code)
            .ToListAsync(cancellationToken);
        var taken = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
        var now = DateTime.UtcNow;
        var from = new DateOnly(2025, 4, 1);
        var added = false;
        foreach (var spec in RuntimeComponents)
        {
            if (taken.Contains(spec.Code)) continue;
            db.PayrollComponents.Add(new PayrollComponent
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    Code = spec.Code,
                    Name = spec.Name,
                    ComponentType = spec.ComponentType,
                    FormulaType = spec.FormulaType,
                    Percentage = spec.Percentage,
                    PercentageOf = spec.PercentageOf,
                    DefaultAmount = spec.Amount,
                    IsProratable = spec.Proratable,
                    IsPfEligible = spec.PfEligible,
                    IsEsiEligible = spec.EsiEligible,
                    IsTaxable = spec.Taxable,
                    IncludeInGross = spec.ComponentType is "Earning" or "Reimbursement",
                    Applicability = "All",
                    DisplayOrder = spec.Order,
                EffectiveFrom = from,
                    IsActive = true,
                CreatedDate = now
                });
            taken.Add(spec.Code);
                added = true;
        }

        if (!added) return;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Seeds TDS statutory rule + TaxSlab rows when missing. Never updates existing DB rows —
    /// HR edits slabs/rules in Payroll Configuration.
    /// </summary>
    public static async Task EnsureTaxYearlyAsync(HrmsDbContext db, long companyId, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var from = new DateOnly(2025, 4, 1);
        var hasTdsRule = await db.PayrollStatutoryRules.AnyAsync(
            row => row.CompanyId == companyId && !row.IsDeleted && row.RuleType == "TDS", cancellationToken);
        if (!hasTdsRule)
        {
            db.PayrollStatutoryRules.Add(new PayrollStatutoryRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                RuleCode = "TDS-IN",
                Name = "Tax Deducted at Source",
                RuleType = "TDS",
                BandsCsv = "0:400000:0|400001:800000:5|800001:1200000:10|1200001:1600000:15|1600001:2000000:20|2000001::30",
                TaxRegime = "New",
                FinancialYear = "2026-27",
                WageBaseType = "Taxable",
                ConfigStatus = "Approved",
                SourceReference = "DB sample TDS yearly — edit in Payroll Configuration",
                Applicability = "All",
                ConditionsJson = "{\"calculationMode\":\"Yearly\",\"useAnnualSlabs\":true,\"considerDeclarations\":true,\"healthEducationCess\":true,\"healthEducationCessPercent\":4,\"standardDeduction\":75000,\"applyRebate87A\":true}",
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = now
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        if (await db.TaxSlabs.AnyAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken))
            return;

        foreach (var fy in new[] { "2025-26", "2026-27" })
        {
            foreach (var regime in new[] { "New", "Old" })
            {
                foreach (var band in TaxYearBands(regime))
                {
                    db.TaxSlabs.Add(new TaxSlab
                    {
                        PublicId = Guid.NewGuid(),
                        CompanyId = companyId,
                        FinancialYear = fy,
                        RegimeType = regime,
                        SlabFrom = band.From,
                        SlabTo = band.To,
                        TaxRate = band.Rate,
                        IsActive = true,
                        CreatedDate = now
                    });
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    static (decimal From, decimal? To, decimal Rate)[] TaxYearBands(string regime) =>
        regime.Equals("Old", StringComparison.OrdinalIgnoreCase)
            ?
            [
                (0m, 250000m, 0m),
                (250001m, 500000m, 5m),
                (500001m, 1000000m, 20m),
                (1000001m, null, 30m),
            ]
            :
            [
                (0m, 400000m, 0m),
                (400001m, 800000m, 5m),
                (800001m, 1200000m, 10m),
                (1200001m, 1600000m, 15m),
                (1600001m, 2000000m, 20m),
                (2000001m, null, 30m),
            ];

    static async Task SeedStructuresAndTemplateAsync(
        HrmsDbContext db,
        long companyId,
        CancellationToken cancellationToken)
    {
        if (await db.SalaryStructures.AnyAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken))
            return;

        var now = DateTime.UtcNow;
        var from = new DateOnly(2025, 4, 1);
        var components = await db.PayrollComponents
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToDictionaryAsync(row => row.Code, row => row, StringComparer.OrdinalIgnoreCase, cancellationToken);

        // Ensure role-pack components exist even if an older catalog was only partially wiped.
        foreach (var spec in SharedComponents.Where(item => item.Code is "PERF" or "INCENTIVE" or "LTA" or "STAT_BONUS"))
        {
            if (components.ContainsKey(spec.Code)) continue;
            var row = new PayrollComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = spec.Code,
                Name = spec.Name,
                ComponentType = spec.ComponentType,
                FormulaType = spec.FormulaType,
                Percentage = spec.Percentage,
                PercentageOf = spec.PercentageOf,
                DefaultAmount = spec.Amount,
                IsProratable = spec.Proratable,
                IsPfEligible = spec.PfEligible,
                IsEsiEligible = spec.EsiEligible,
                IsTaxable = spec.Taxable,
                IncludeInGross = spec.ComponentType is "Earning" or "Reimbursement",
                Applicability = "All",
                DisplayOrder = spec.Order,
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = now
            };
            db.PayrollComponents.Add(row);
            components[spec.Code] = row;
        }
        await db.SaveChangesAsync(cancellationToken);

        var departments = await db.Departments.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive)
            .Select(row => new { row.Id, row.Name })
            .ToListAsync(cancellationToken);

        long? FindDept(params string[] needles) =>
            departments.FirstOrDefault(row => needles.Any(n =>
                row.Name.Contains(n, StringComparison.OrdinalIgnoreCase)))?.Id;

        var structures = new StructureSeed[]
        {
            new(
                "STR-GENERAL",
                "General Staff — Fixed CTC",
                "Fixed CTC",
                50000m,
                null,
                [
                    Link("BASIC"), Link("HRA", 20), Link("SPECIAL"), Link("OTHER_EARN"),
                    Link("PF"), Link("ESI"), Link("PT"), Link("TDS"), Link("OTHER_DED")
                ]),
            new(
                "STR-DEVELOPER",
                "Developer / Engineering — Performance linked",
                "Performance linked",
                75000m,
                FindDept("Software Development", "Development and Services", "Software Developer"),
                [
                    Link("BASIC", 40), Link("HRA", 20), Link("PERF", 15), Link("SPECIAL"), Link("OTHER_EARN"),
                    Link("PF"), Link("ESI"), Link("PT"), Link("VPF"), Link("TDS"), Link("OTHER_DED")
                ]),
            new(
                "STR-SALES",
                "Sales — Incentive linked",
                "Incentive linked",
                60000m,
                FindDept("Sales"),
                [
                    Link("BASIC", 40), Link("HRA", 20), Link("INCENTIVE"), Link("SPECIAL"), Link("OTHER_EARN"),
                    Link("PF"), Link("ESI"), Link("PT"), Link("TDS"), Link("OTHER_DED")
                ]),
            new(
                "STR-LEADERSHIP",
                "Leadership / Architect — CTC breakup",
                "Leadership CTC",
                128200m,
                FindDept("Information Technology"),
                [
                    Link("BASIC", 50), Link("HRA", 25), Link("LTA"), Link("SPECIAL"), Link("OTHER_EARN"),
                    Link("PF"), Link("ESI"), Link("PT"), Link("VPF"), Link("TDS"), Link("OTHER_DED")
                ]),
            new(
                "STR-HR",
                "HR & People Ops — Fixed CTC",
                "Fixed CTC",
                45000m,
                FindDept("Human Resources"),
                [
                    Link("BASIC", 45), Link("HRA", 20), Link("SPECIAL"), Link("OTHER_EARN"),
                    Link("PF"), Link("ESI"), Link("PT"), Link("TDS"), Link("OTHER_DED")
                ]),
            new(
                "STR-JUNIOR",
                "Junior / ESI-eligible — Fixed pack",
                "Junior / ESI pack",
                15888m,
                FindDept("Information Technology", "Software Development"),
                [
                    Fixed("BASIC", 14200m), Fixed("HRA", 505m), Fixed("STAT_BONUS", 1183m),
                    Link("SPECIAL"), Link("OTHER_EARN"),
                    Link("PF"), Link("ESI"), Link("PT"), Link("VPF"), Link("TDS"), Link("OTHER_DED")
                ]),
            // New roles (Intern, Delivery Head, etc.) are created in the UI → DB.
            // Do NOT add packs here — EnsureAsync only seeds when a company has zero structures.
        };

        foreach (var structure in structures)
        {
            var row = new SalaryStructure
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = structure.Code,
                Name = structure.Name,
                CurrencyCode = "INR",
                ScopeType = "Company",
                GrossSalary = structure.Gross,
                PayStyle = structure.PayStyle,
                DepartmentId = structure.DepartmentId,
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = now
            };
            db.SalaryStructures.Add(row);
            await db.SaveChangesAsync(cancellationToken);

            var display = 0;
            foreach (var link in structure.Links)
            {
                if (!components.TryGetValue(link.Code, out var component)) continue;
                db.SalaryStructureComponents.Add(new SalaryStructureComponent
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    SalaryStructureId = row.Id,
                    PayrollComponentId = component.Id,
                    OverrideFormulaType = link.FormulaOverride,
                    OverrideAmount = link.AmountOverride,
                    OverridePercentage = link.PercentOverride,
                    OverridePercentageOf = link.PercentOverride is null ? null : "MASTER",
                    DisplayOrder = ++display,
                    IsActive = true,
                    CreatedDate = now
                });
            }
        }

            var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(row => row.Id == companyId, cancellationToken);
            var address = string.Join(", ", new[]
            {
                company?.AddressLine1, company?.AddressLine2, company?.City, company?.State, company?.PostalCode
            }.Where(part => !string.IsNullOrWhiteSpace(part)));
            var look = PayslipAppearance.Parse(
                null,
                company?.LegalName ?? company?.Name ?? "Company",
                address,
                company?.Phone ?? "",
            "IN",
            company?.CurrencyCode ?? "INR",
            "en-IN");
        look = look with
        {
            Footer = "This is a computer-generated payslip. No signature is required.",
            DocumentTitle = "Salary Slip for the Month of {Month}",
            Sections = new PayslipSectionFlags(
                ShowMasterSalaryColumn: true,
                ShowAttendanceBlock: true,
                ShowLopRow: true,
                ShowEmployerContributions: false,
                ShowRuleVersions: false,
                ShowAmountInWords: true,
                ShowBankDetails: true,
                ShowSignatureBlock: false)
        };
        var headerJson = PayslipAppearance.Serialize(look);
        const string passwordType = "Pan";

        if (!await db.PayslipTemplates.AnyAsync(row => row.CompanyId == companyId && !row.IsDeleted, cancellationToken))
        {
            db.PayslipTemplates.Add(new PayslipTemplate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = "DEFAULT",
                Name = "Classic",
                Description = "Original bordered office salary slip (default).",
                LayoutStyle = PayslipLayoutStyles.Classic,
                PasswordType = passwordType,
                HeaderJson = headerJson,
                IsDefault = true,
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = now
            });
        }
        else
        {
            // Keep existing DEFAULT as Classic without changing IsDefault.
            var legacy = await db.PayslipTemplates
                .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.Code == "DEFAULT" && !row.IsDeleted, cancellationToken);
            if (legacy is not null)
            {
                if (string.IsNullOrWhiteSpace(legacy.LayoutStyle))
                    legacy.LayoutStyle = PayslipLayoutStyles.Classic;
                if (string.Equals(legacy.Name, "Default payslip", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(legacy.Name, "Friendly default payslip", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(legacy.Name, "Friendly default payslip (Classic)", StringComparison.OrdinalIgnoreCase))
                {
                    legacy.Name = "Classic";
                }
                if (string.IsNullOrWhiteSpace(legacy.Description)
                    || legacy.Description.Contains("Friendly", StringComparison.OrdinalIgnoreCase))
                {
                    legacy.Description = "Original bordered office salary slip (default).";
                }
            }
        }

        if (!await db.PayslipTemplates.AnyAsync(
                row => row.CompanyId == companyId && row.Code == "PRO_BLACK_GOLD" && !row.IsDeleted,
                cancellationToken))
        {
            var defaultHeader = await db.PayslipTemplates.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted)
                .OrderByDescending(row => row.IsDefault)
                .Select(row => row.HeaderJson)
                .FirstOrDefaultAsync(cancellationToken);
            db.PayslipTemplates.Add(new PayslipTemplate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = "PRO_BLACK_GOLD",
                Name = "Professional Black & Gold",
                Description = "Neat black-and-gold A4 layout with side-by-side earnings and deductions.",
                LayoutStyle = PayslipLayoutStyles.ProfessionalBlackGold,
                PasswordType = passwordType,
                HeaderJson = defaultHeader ?? headerJson,
                IsDefault = false,
                EffectiveFrom = from,
                IsActive = true,
                CreatedDate = now
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    static StructureLink Link(string code, decimal? percentOverride = null) => new(code, percentOverride);
    static StructureLink Fixed(string code, decimal amount) => new(code, null, amount, "FixedAmount");

    static readonly ComponentSeed[] SharedComponents =
    [
        new("BASIC", "Basic Salary", "Earning", "PercentOf", 50, "MASTER", null, true, true, true, true, 1),
        new("HRA", "House Rent Allowance", "Earning", "PercentOf", 25, "MASTER", null, true, false, true, true, 2),
        new("LTA", "Leave Travel Allowance", "Earning", "FixedAmount", null, null, 5340m, true, false, false, true, 3),
        new("PERF", "Performance Incentive", "Earning", "PercentOf", 15, "MASTER", null, true, false, false, true, 4),
        new("INCENTIVE", "Sales Incentive", "Earning", "FixedAmount", null, null, 5000m, true, false, false, true, 5),
        new("STAT_BONUS", "Statutory Bonus", "Earning", "FixedAmount", null, null, 1183m, true, false, true, true, 6),
        new("SPECIAL", "Special Allowance", "Earning", "Balance", null, null, null, true, false, true, true, 7),
        new("OTHER_EARN", "Other Allowance", "Earning", "FixedAmount", null, null, 0, true, false, false, true, 8),
        new("PF", "Provident Fund", "Deduction", "Statutory", 12, null, null, false, true, false, false, 9),
        new("ESI", "Employee State Insurance", "Deduction", "Statutory", 0.75m, null, null, false, false, false, false, 10),
        new("PT", "Professional Tax", "Deduction", "Statutory", null, null, null, false, false, false, false, 11),
        new("VPF", "Voluntary Provident Fund", "Deduction", "FixedAmount", null, null, 0, false, false, false, false, 12),
        new("TDS", "Tax Deducted at Source", "Deduction", "Statutory", null, null, 0, false, false, false, false, 13),
        new("OTHER_DED", "Other Deductions", "Deduction", "FixedAmount", null, null, 0, false, false, false, false, 14),
    ];

    /// <summary>Codes written by salary calc that are not always part of a salary structure.</summary>
    static readonly ComponentSeed[] RuntimeComponents =
    [
        new("LOP", "Loss of Pay", "Deduction", "FixedAmount", null, null, 0, false, false, false, false, 850),
        // Stage 6 — post-tax company loan EMI (Other Deductions). Seeded only when missing; never auto-activates recovery.
        new("LOAN_EMI", "Company Loan EMI", "Deduction", "FixedAmount", null, null, 0, false, false, false, false, 860),
        new("EMP_PF", "Employer Provident Fund", "Employer", "FixedAmount", null, null, 0, false, false, false, false, 899),
        new("EMP_EPF", "Employer EPF", "Employer", "FixedAmount", null, null, 0, false, false, false, false, 900),
        new("EMP_EPS", "Employer EPS", "Employer", "FixedAmount", null, null, 0, false, false, false, false, 901),
        new("EMP_ESI", "Employer ESI", "Employer", "FixedAmount", null, null, 0, false, false, false, false, 902),
        new("EMP_LWF", "Employer LWF", "Employer", "FixedAmount", null, null, 0, false, false, false, false, 903),
    ];

    static readonly StatuteSeed[] Statutes =
    [
        new("PF-IN", "Employee Provident Fund", "PF", 0.12m, 0.12m, 15000m, null, null, null),
        new("ESI-IN", "Employee State Insurance", "ESI", 0.0075m, 0.0325m, 21000m, null, null, null),
        new("PT-TN", "Professional Tax", "PT", null, null, null, 208m, null, null),
    ];

    sealed record ComponentSeed(
        string Code, string Name, string ComponentType, string FormulaType,
        decimal? Percentage, string? PercentageOf, decimal? Amount,
        bool Proratable, bool PfEligible, bool EsiEligible, bool Taxable, int Order);

    sealed record StatuteSeed(
        string Code, string Name, string Type, decimal? Rate, decimal? EmployerRate,
        decimal? MaxSalary, decimal? FixedAmount, string? DeductionMonths, string? BandsCsv);

    sealed record StructureLink(
        string Code,
        decimal? PercentOverride = null,
        decimal? AmountOverride = null,
        string? FormulaOverride = null);

    sealed record StructureSeed(
        string Code, string Name, string PayStyle, decimal Gross, long? DepartmentId, StructureLink[] Links);
}
