#nullable enable
using System.Text.Json;
using ClosedXML.Excel;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.FormulaEngine;
using Hrms.Services.Implementation.Payroll.GlobalPayroll.Statutory;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

public interface IGlobalPayrollEmployeePayrollSetupService
{
    Task<GlobalPayrollEmployeePayrollSetupSummaryDto> GetSummaryAsync(
        Guid? legalEntityId,
        Guid? organizationId,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollEmployeePayrollSetupListItemDto>> ListAsync(
        Guid? legalEntityId,
        Guid? organizationId,
        string? search,
        string? status,
        CancellationToken ct);

    Task<GlobalPayrollEmployeePayrollSetupDetailDto> GetAsync(Guid id, CancellationToken ct);

    Task<GlobalPayrollEmployeePayrollSetupDetailDto> SaveAsync(
        SaveGlobalPayrollEmployeePayrollSetupDto dto,
        CancellationToken ct);

    Task<BulkAssignEmployeePayrollSetupResultDto> BulkAssignAsync(
        BulkAssignEmployeePayrollSetupDto dto,
        CancellationToken ct);

    Task<GlobalPayrollEmployeePayrollSetupDetailDto> ReviseAsync(
        Guid id,
        ReviseEmployeePayrollSetupDto dto,
        CancellationToken ct);

    Task<GlobalPayrollPayrollReadinessDto> ValidateEligibilityAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollEmployeeOptionDto>> ListEligibleEmployeesAsync(
        string? search,
        Guid? legalEntityId,
        Guid? organizationId,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto>> GetFieldSchemaAsync(
        string countryCode,
        Guid? configurationProfileId,
        CancellationToken ct);

    Task<GlobalPayrollResolvedProfileBindingsDto> ResolveConfigurationProfileAsync(
        Guid configurationProfileId,
        CancellationToken ct);

    Task<byte[]> DownloadImportTemplateAsync(
        string countryCode,
        Guid? configurationProfileId,
        CancellationToken ct);

    Task<GlobalPayrollEmployeeImportBatchDto> PreviewImportAsync(
        Stream fileStream,
        string fileName,
        Guid organizationId,
        Guid legalEntityId,
        Guid? configurationProfileId,
        string countryCode,
        CancellationToken ct);

    Task<GlobalPayrollEmployeeImportBatchDto> ConfirmImportAsync(
        ConfirmEmployeePayrollImportDto dto,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollEmployeeImportBatchDto>> ListImportHistoryAsync(
        CancellationToken ct);

    Task<byte[]> DownloadImportErrorsAsync(Guid batchId, CancellationToken ct);

    Task<GlobalPayrollEmployeeSalaryPreviewDto> PreviewSalaryAsync(
        PreviewGlobalPayrollEmployeeSalaryDto dto,
        CancellationToken ct);
}

public sealed class GlobalPayrollEmployeePayrollSetupService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    IGlobalPayrollPaymentProtector paymentProtector,
    GlobalPayrollStatutoryAdapterResolver adapters,
    IConfiguration? configuration = null,
    IHostEnvironment? environment = null) : IGlobalPayrollEmployeePayrollSetupService
{
    /// <summary>
    /// Employees that may be assigned to a payroll setup. System admins may pick employees of any
    /// company in the session company's organization group; everyone else stays in the session company.
    /// Never "every company": a saved setup must stay resolvable by
    /// <see cref="GlobalPayrollTenantQuery.GroupEmployees"/> (list, detail, readiness, payroll run).
    /// </summary>
    IQueryable<Employee> AssignableEmployees() =>
        currentUser.IsSystemAdmin
            ? GlobalPayrollTenantQuery.GroupEmployees(db, scope)
            : GlobalPayrollTenantQuery.Employees(db, scope);

    /// <summary>
    /// Test-only: when <c>GlobalPayroll:SkipRequiredEmployeeFieldsOnSave</c> is true AND the host runs in
    /// Development, a salary setup can be saved without the required payment / statutory fields.
    /// Never honoured outside Development.
    /// </summary>
    bool SkipRequiredEmployeeFields =>
        environment?.IsDevelopment() == true
        && configuration?.GetValue<bool>("GlobalPayroll:SkipRequiredEmployeeFieldsOnSave") == true;

    static readonly HashSet<string> PayFrequencies = new(StringComparer.OrdinalIgnoreCase)
    {
        "Monthly", "BiWeekly", "Biweekly", "Weekly", "SemiMonthly", "Semimonthly",
        "FourWeekly", "Custom",
    };

    static readonly HashSet<string> OverrideTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Amount", "Percentage", "Formula", "Disabled",
    };

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    public async Task<GlobalPayrollEmployeeSalaryPreviewDto> PreviewSalaryAsync(
        PreviewGlobalPayrollEmployeeSalaryDto dto,
        CancellationToken ct)
    {
        var structure = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
            .AsNoTracking()
            .Include(s => s.Versions)
                .ThenInclude(v => v.Lines)
            .FirstOrDefaultAsync(s => s.PublicId == dto.SalaryStructureId, ct)
            ?? throw new KeyNotFoundException("Salary structure not found.");

        var countryCode = string.IsNullOrWhiteSpace(dto.CountryCode)
            ? structure.CountryCode
            : dto.CountryCode.Trim().ToUpperInvariant();
        var currencyCode = countryCode switch
        {
            "AE" => "AED",
            "GB" => "GBP",
            "US" => "USD",
            "SG" => "SGD",
            "SA" => "SAR",
            _ => "INR",
        };

        var gross = Math.Max(0, dto.GrossSalary);
        var overrides = new Dictionary<string, decimal>(
            dto.Overrides ?? new Dictionary<string, decimal>(),
            StringComparer.OrdinalIgnoreCase);

        // Merge persisted LOAN_EMI (and other) overrides from the employee's payroll setup so
        // Process Recovery mappings appear in Salary Components even when the structure has no line.
        if (dto.EmployeeId is Guid previewEmployeeId && previewEmployeeId != Guid.Empty)
        {
            var empInternalId = await db.Employees.AsNoTracking().IgnoreQueryFilters()
                .Where(e => e.PublicId == previewEmployeeId && !e.IsDeleted)
                .Select(e => (long?)e.Id)
                .FirstOrDefaultAsync(ct);
            if (empInternalId is long eid && eid > 0)
            {
                var profileCandidates = await db.GpEmployeePayrollProfiles.AsNoTracking().IgnoreQueryFilters()
                    .Where(p => p.EmployeeId == eid
                        && !p.IsDeleted
                        && p.Status != "Superseded"
                        && p.Status != "Inactive")
                    .Select(p => new { p.Id, p.Status, p.EffectiveFrom })
                    .ToListAsync(ct);
                var profileId = profileCandidates
                    .OrderByDescending(p => p.Status is "Active" or "Published")
                    .ThenByDescending(p => p.EffectiveFrom)
                    .ThenByDescending(p => p.Id)
                    .Select(p => (long?)p.Id)
                    .FirstOrDefault();

                if (profileId is long pid)
                {
                    var persisted = await db.GpEmployeePayrollComponentOverrides.AsNoTracking().IgnoreQueryFilters()
                        .Where(o => o.ProfileId == pid
                            && !o.IsDeleted
                            && o.Status == "Active"
                            && o.OverrideType == "Amount"
                            && o.OverrideValue != null)
                        .Select(o => new { o.ComponentCode, o.OverrideValue })
                        .ToListAsync(ct);
                    foreach (var row in persisted)
                    {
                        var code = (row.ComponentCode ?? "").Trim().ToUpperInvariant();
                        if (code.Length == 0 || row.OverrideValue is null) continue;
                        // Request overrides win; otherwise seed from Process Recovery / setup saves.
                        if (!overrides.ContainsKey(code))
                            overrides[code] = row.OverrideValue.Value;
                    }
                }
            }
        }

        var version = structure.Versions
            .FirstOrDefault(v => v.Id == structure.CurrentVersionId)
            ?? structure.Versions.OrderByDescending(v => v.Id).FirstOrDefault();
        var rawLines = (version?.Lines ?? new List<GpSalaryStructureLine>())
            .Where(l => !l.IsDeleted)
            .OrderBy(l => l.SortOrder)
            .ToList();

        // If the current version has no lines (draft gap / bad CurrentVersionId), fall back to
        // the newest version that actually has component lines so the salary breakdown can render.
        if (rawLines.Count == 0)
        {
            version = structure.Versions
                .OrderByDescending(v => v.Id)
                .FirstOrDefault(v => v.Lines.Any(l => !l.IsDeleted));
            rawLines = (version?.Lines ?? new List<GpSalaryStructureLine>())
                .Where(l => !l.IsDeleted)
                .OrderBy(l => l.SortOrder)
                .ToList();
        }

        if (rawLines.Count == 0 || gross <= 0)
        {
            return new GlobalPayrollEmployeeSalaryPreviewDto(
                currencyCode, gross, 0, 0, 0, true, Array.Empty<GlobalPayrollEmployeeSalaryPreviewLineDto>());
        }

        var activeRules = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .Include(r => r.Versions)
            .Where(r => r.CountryCode == countryCode
                && r.Status != "Inactive"
                && r.Status != "Archived")
            .ToListAsync(ct);

        var adapter = adapters.Resolve(countryCode);

        var componentCodes = rawLines
            .Select(l => (l.ComponentCode ?? "").Trim().ToUpperInvariant())
            .Where(c => c.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Resolve Formula Builder formulas by structure line FormulaReference and by mapped/component refs.
        var formulaRefHints = rawLines
            .Select(l => (l.FormulaReference ?? "").Trim().ToUpperInvariant())
            .Where(c => c.Length > 0)
            .ToList();

        var components = await GlobalPayrollTenantQuery.PayrollComponents(db, scope)
            .AsNoTracking()
            .Include(c => c.CurrentVersion)
            .Where(c => componentCodes.Contains(c.Code))
            .ToListAsync(ct);

        var componentFormulaRef = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var component in components)
        {
            var refCode = (component.CurrentVersion?.FormulaReference ?? "").Trim().ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(refCode))
                componentFormulaRef[component.Code] = refCode;
        }

        formulaRefHints.AddRange(componentFormulaRef.Values);

        var formulaModels = await GlobalPayrollTenantQuery.Formulas(db, scope)
            .AsNoTracking()
            .Include(f => f.CurrentVersion)
            .Where(f =>
                formulaRefHints.Contains(f.Code)
                || (f.MappedComponentCode != null && componentCodes.Contains(f.MappedComponentCode))
                || f.CountryCode == countryCode)
            .ToListAsync(ct);

        static bool AstReferencesGross(string? ast) =>
            !string.IsNullOrWhiteSpace(ast)
            && (ast.Contains("MonthlyGross", StringComparison.OrdinalIgnoreCase)
                || ast.Contains("GrossSalary", StringComparison.OrdinalIgnoreCase)
                || ast.Contains("Salary.Gross", StringComparison.OrdinalIgnoreCase)
                || ast.Contains("\"name\":\"Gross\"", StringComparison.OrdinalIgnoreCase));

        // Circular: Basic formula that multiplies Salary.Basic before Basic exists (always → 0).
        static bool IsCircularBasicFormula(string? ast) =>
            !string.IsNullOrWhiteSpace(ast)
            && !AstReferencesGross(ast)
            && (ast.Contains("Salary.Basic", StringComparison.OrdinalIgnoreCase)
                || ast.Contains("\"name\":\"Basic\"", StringComparison.OrdinalIgnoreCase)
                || ast.Contains("\"name\":\"BASIC\"", StringComparison.OrdinalIgnoreCase));

        static int FormulaStatusRank(string? status)
        {
            var s = (status ?? "").Trim().ToLowerInvariant();
            if (s is "published" or "active") return 2;
            if (s == "draft") return 1;
            return 0;
        }

        var formulaAstByCode = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var formulaStatusByCode = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var formulaCodeByComponent = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var formula in formulaModels)
        {
            var ast = formula.CurrentVersion?.AstJson;
            if (string.IsNullOrWhiteSpace(ast)) continue;
            formulaAstByCode[formula.Code] = ast;
            formulaStatusByCode[formula.Code] = formula.Status ?? "";
            if (!string.IsNullOrWhiteSpace(formula.MappedComponentCode))
            {
                var mappedComp = formula.MappedComponentCode.Trim();
                var isBasicMapped = mappedComp.Equals("BASIC", StringComparison.OrdinalIgnoreCase)
                    || mappedComp.Equals("BASIC_SALARY", StringComparison.OrdinalIgnoreCase);

                if (!formulaCodeByComponent.TryGetValue(mappedComp, out var existing))
                {
                    // Never bind a circular Basic→Salary.Basic formula as the default for BASIC*.
                    if (!(isBasicMapped && IsCircularBasicFormula(ast)))
                        formulaCodeByComponent[mappedComp] = formula.Code;
                    continue;
                }

                var existingAst = formulaAstByCode.GetValueOrDefault(existing);
                var existingRank = FormulaStatusRank(formulaStatusByCode.GetValueOrDefault(existing));
                var nextRank = FormulaStatusRank(formula.Status);
                var existingCircular = isBasicMapped && IsCircularBasicFormula(existingAst);
                var nextCircular = isBasicMapped && IsCircularBasicFormula(ast);
                var existingGross = AstReferencesGross(existingAst);
                var nextGross = AstReferencesGross(ast);

                // Prefer gross-based Basic formulas over circular Salary.Basic ones; then status.
                if (nextCircular && !existingCircular) continue;
                if (!nextCircular && existingCircular)
                {
                    formulaCodeByComponent[mappedComp] = formula.Code;
                    continue;
                }
                if (isBasicMapped && nextGross && !existingGross)
                {
                    formulaCodeByComponent[mappedComp] = formula.Code;
                    continue;
                }
                if (nextRank > existingRank && !(nextCircular && existingGross))
                    formulaCodeByComponent[mappedComp] = formula.Code;
            }
        }

        foreach (var (compCode, refCode) in componentFormulaRef)
        {
            if (!formulaAstByCode.ContainsKey(refCode)) continue;
            if (IsCircularBasicFormula(formulaAstByCode[refCode])
                && (compCode.Equals("BASIC", StringComparison.OrdinalIgnoreCase)
                    || compCode.Equals("BASIC_SALARY", StringComparison.OrdinalIgnoreCase)))
                continue;
            if (!formulaCodeByComponent.ContainsKey(compCode))
                formulaCodeByComponent[compCode] = refCode;
        }

        string? ResolveFormulaCode(GpSalaryStructureLine line)
        {
            var code = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
            var fromLine = (line.FormulaReference ?? "").Trim().ToUpperInvariant();

            bool Usable(string? formulaCode) =>
                !string.IsNullOrWhiteSpace(formulaCode)
                && formulaAstByCode.ContainsKey(formulaCode)
                && !(code is "BASIC" or "BASIC_SALARY" && IsCircularBasicFormula(formulaAstByCode[formulaCode]));

            // BASIC must use a gross-based formula (e.g. UAE_BASIC_PCT). A Published
            // BASIC_SALARY_CALC of (Salary.Basic * 0.5) is circular and always yields 0.
            if (code is "BASIC_SALARY" or "BASIC")
            {
                if (Usable(fromLine) && AstReferencesGross(formulaAstByCode[fromLine]))
                    return fromLine;

                foreach (var candidate in new[] { "UAE_BASIC_PCT", "BASIC_PCT" })
                {
                    if (Usable(candidate)) return candidate;
                }

                foreach (var key in new[] { "BASIC", "BASIC_SALARY" })
                {
                    if (formulaCodeByComponent.TryGetValue(key, out var mapped) && Usable(mapped))
                        return mapped;
                }

                // Last resort: any gross-based formula mapped/named for basic.
                foreach (var (formulaCode, ast) in formulaAstByCode)
                {
                    if (AstReferencesGross(ast)
                        && (formulaCode.Contains("BASIC", StringComparison.OrdinalIgnoreCase)
                            || formulaStatusByCode.ContainsKey(formulaCode)))
                    {
                        if (Usable(formulaCode) && formulaCode.Contains("BASIC", StringComparison.OrdinalIgnoreCase))
                            return formulaCode;
                    }
                }
            }

            if (Usable(fromLine))
                return fromLine;

            if (formulaCodeByComponent.TryGetValue(code, out var mappedCode) && Usable(mappedCode))
                return mappedCode;

            if (code is "HOUSING" or "HOUSING_ALLOW")
            {
                foreach (var candidate in new[] { "UAE_HOUSING_PCT", "HOUSING", "AE_HOUSING_PCT" })
                {
                    if (Usable(candidate)) return candidate;
                }
            }

            if (code is "TRANSPORT" or "TRANSPORT_ALLOW")
            {
                foreach (var candidate in new[] { "TRANSPORT", "UAE_TRANSPORT_FIXED", "UAE_TRANSPORT" })
                {
                    if (Usable(candidate)) return candidate;
                }
            }

            if (code.Contains("OTHER", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var candidate in new[] { "UAE_OTHER_BALANCE", "OTHER", "OTHER_ALLOW" })
                {
                    if (Usable(candidate)) return candidate;
                }
            }

            return null;
        }

        static bool IsEmployerLiability(GpSalaryStructureLine line)
        {
            var lt = (line.LineType ?? "").Trim();
            var code = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
            return lt.Equals("EmployerContribution", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("Employer Liabilities", StringComparison.OrdinalIgnoreCase)
                || code is "EMPLOYER_PENSION" or "EOSB_GRATUITY";
        }

        var componentByCode = components
            .GroupBy(c => c.Code, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        // Earning vs deduction: the component's configured category wins; line type and
        // well-known statutory / recovery codes and names are used when it is not categorised.
        bool IsDeductionLine(GpSalaryStructureLine line)
        {
            componentByCode.TryGetValue(line.ComponentCode ?? "", out var component);
            var category = (component?.Category ?? "").Trim();
            if (category.Contains("Deduction", StringComparison.OrdinalIgnoreCase)
                || category.Equals("Statutory", StringComparison.OrdinalIgnoreCase)
                || category.Contains("Tax", StringComparison.OrdinalIgnoreCase))
                return true;

            var lt = (line.LineType ?? "").Trim();
            var codeUpper = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
            var nameUpper = (line.ComponentName ?? component?.Name ?? "").Trim().ToUpperInvariant();
            string[] statutoryTokens = ["TDS", "VPF", "PF", "EPF", "ESI", "ESIC", "PT", "LWF"];
            var codeTokens = codeUpper.Split(['-', '_', ' ', '.'], StringSplitOptions.RemoveEmptyEntries);
            return lt.Equals("Statutory", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("Deduction", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("Employee Deductions", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("PreTax", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("PostTax", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("Tax", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("IncomeTax", StringComparison.OrdinalIgnoreCase)
                || lt.Equals("VoluntaryDeduction", StringComparison.OrdinalIgnoreCase)
                || codeTokens.Any(t => statutoryTokens.Contains(t))
                || codeUpper is "VPF" or "LOP" or "LOAN_EMI" or "LOAN_RECOVERY" or "LOAN" or "FINE" or "DAMAGE_RECOVERY"
                    or "SALARY_ADVANCE" or "SALARY_WITHHELD" or "NOTICE_PERIOD_RECOVERY"
                    or "HEALTH_COPAY" or "ILOE" or "GPSSA" or "GCC_SOCIAL_INSURANCE"
                || codeUpper.StartsWith("OTHER_DED", StringComparison.OrdinalIgnoreCase)
                || codeUpper.Contains("GPSSA", StringComparison.OrdinalIgnoreCase)
                || codeUpper.Contains("ILOE", StringComparison.OrdinalIgnoreCase)
                || codeUpper.Contains("LOAN", StringComparison.OrdinalIgnoreCase)
                || codeUpper.Contains("RECOVERY", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("DEDUCTION", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("GPSSA", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("LOSS OF PAY", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("LOAN RECOVERY", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("LOAN EMI", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("TDS", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("INCOME TAX", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("TAX DEDUCTED", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("PROFESSIONAL TAX", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("PROVIDENT FUND", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("EMPLOYEE STATE INSURANCE", StringComparison.OrdinalIgnoreCase)
                || nameUpper.Contains("LABOUR WELFARE", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsBalanceEarning(string code) =>
            code.Equals("OTHER", StringComparison.OrdinalIgnoreCase)
            || code.Equals("OTHER_ALLOW", StringComparison.OrdinalIgnoreCase)
            || code.Contains("SPECIAL", StringComparison.OrdinalIgnoreCase);

        static bool IsBasicCode(string code, string? name) =>
            code is "BASIC" or "BASIC_SALARY"
            || string.Equals(name, "Basic", StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, "Basic Salary", StringComparison.OrdinalIgnoreCase);

        var earningLines = new List<GpSalaryStructureLine>();
        var deductionLines = new List<GpSalaryStructureLine>();
        foreach (var line in rawLines)
        {
            if (IsEmployerLiability(line)) continue;
            if (IsDeductionLine(line)) deductionLines.Add(line);
            else earningLines.Add(line);
        }

        // Seed formula context (same variables Formula Builder Test & Preview uses).
        var transportSeed = earningLines.FirstOrDefault(l =>
            (l.ComponentCode ?? "").Equals("TRANSPORT", StringComparison.OrdinalIgnoreCase)
            || (l.ComponentCode ?? "").Equals("TRANSPORT_ALLOW", StringComparison.OrdinalIgnoreCase));
        var transportFixedSeed = transportSeed?.FixedAmount ?? 0m;

        var evalContext = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["GrossSalary"] = gross,
            ["MonthlyGross"] = gross,
            ["MonthlySalary"] = gross,
            ["Salary.Gross"] = gross,
            ["Salary.MonthlyGross"] = gross,
            ["Salary.MonthlySalary"] = gross,
            // Aliases offered by the Formula Builder variable picker; in the salary preview
            // they all mean the employee's monthly gross.
            ["Salary.Base"] = gross,
            ["Salary.CTC"] = gross,
            ["Salary.LastMonthlyWage"] = gross,
            ["Salary.ContributionAccountSalary"] = gross,
            ["Salary.Basic"] = 0m,
            ["Salary.Housing"] = 0m,
            ["Salary.TransportAllowance"] = transportFixedSeed,
            ["Basic"] = 0m,
            ["BASIC"] = 0m,
            ["HOUSING"] = 0m,
            ["TRANSPORT"] = transportFixedSeed,
            ["Component.BASIC"] = 0m,
            ["Component.HOUSING"] = 0m,
            ["Component.TRANSPORT"] = transportFixedSeed,
            ["Config.BasicPercentage"] = 50m,
            ["Config.HousingPercentage"] = 25m,
            ["Config.PayrollDivisor"] = 30m,
        };

        // A formula may reference a component this structure does not contain
        // (e.g. SPECIAL = Gross - (BASIC + HRA + LTA) on a structure without LTA).
        // Treat such components as 0 instead of failing the whole formula.
        foreach (var ast in formulaAstByCode.Values)
        {
            foreach (System.Text.RegularExpressions.Match m in ComponentVariableRegex.Matches(ast))
            {
                var varName = m.Groups[1].Value;
                evalContext.TryAdd(varName, 0m);
                evalContext.TryAdd(varName["Component.".Length..], 0m);
            }
        }

        // Evaluate non-balance earnings first so OTHER residual / UAE_OTHER_BALANCE sees BASIC/HOUSING/TRANSPORT.
        var orderedEarnings = earningLines
            .Select((line, index) => (line, index))
            .OrderBy(x => IsBalanceEarning((x.line.ComponentCode ?? "").Trim()) ? 1 : 0)
            .ThenBy(x => x.index)
            .Select(x => x.line)
            .ToList();

        decimal basicAmount = 0m;

        void Publish(string code, string? name, decimal amount)
        {
            evalContext[code] = amount;
            evalContext[$"Component.{code}"] = amount;
            evalContext[$"Salary.{code}"] = amount;
            if (IsBasicCode(code, name))
            {
                basicAmount = amount;
                evalContext["Basic"] = amount;
                evalContext["BASIC"] = amount;
                evalContext["Salary.Basic"] = amount;
                evalContext["Component.BASIC"] = amount;
                evalContext["Component.BASIC_SALARY"] = amount;
            }
            else if (code.Contains("HOUSING", StringComparison.OrdinalIgnoreCase))
            {
                evalContext["HOUSING"] = amount;
                evalContext["Salary.Housing"] = amount;
                evalContext["Component.HOUSING"] = amount;
            }
            else if (code.Contains("TRANSPORT", StringComparison.OrdinalIgnoreCase))
            {
                evalContext["TRANSPORT"] = amount;
                evalContext["Salary.TransportAllowance"] = amount;
                evalContext["Component.TRANSPORT"] = amount;
            }
        }

        bool TryEvaluate(string astJson, out decimal value)
        {
            value = 0m;
            try
            {
                var node = FormulaNode.Deserialize(astJson);
                var eval = GlobalPayrollFormulaEvaluator.Evaluate(node, evalContext);
                if (eval.Success && eval.Value is FormulaValue fv)
                {
                    value = Math.Round(Math.Max(0m, fv.AsDecimal()), 2, MidpointRounding.AwayFromZero);
                    return true;
                }
            }
            catch
            {
                // caller falls back
            }
            return false;
        }

        // Resolves one non-balance, non-overridden earning line against the current context.
        (decimal Amount, string? Note) ResolveEarning(GpSalaryStructureLine line, string code, string name)
        {
            var formulaCode = ResolveFormulaCode(line);
            var lineType = (line.LineType ?? "").Trim();

            // Prefer Formula Builder when a formula is linked (even if structure line is still "Fixed").
            if (!string.IsNullOrWhiteSpace(formulaCode)
                && formulaAstByCode.TryGetValue(formulaCode, out var astJson)
                && TryEvaluate(astJson, out var formulaAmount))
            {
                // If Basic still resolved via a bad/circular formula → 0, force a gross-based value.
                if (formulaAmount <= 0 && IsBasicCode(code, name))
                {
                    if (formulaAstByCode.TryGetValue("UAE_BASIC_PCT", out var basicPctAst)
                        && TryEvaluate(basicPctAst, out var pctAmount))
                        return (pctAmount, "Formula UAE_BASIC_PCT (fallback)");

                    var basicPct = evalContext.GetValueOrDefault("Config.BasicPercentage");
                    var fallback = Math.Round(gross * (basicPct / 100m), 2, MidpointRounding.AwayFromZero);
                    if (fallback <= 0) fallback = Math.Round(gross * 0.5m, 2, MidpointRounding.AwayFromZero);
                    return (fallback, $"Formula {formulaCode} gave 0; used % of Gross");
                }
                return (formulaAmount, $"Formula {formulaCode}");
            }

            var fallbackReason = !string.IsNullOrWhiteSpace(formulaCode)
                ? $"Formula {formulaCode} could not be evaluated"
                : !string.IsNullOrWhiteSpace(line.FormulaReference)
                    ? $"Formula {line.FormulaReference.Trim()} not found or not active for this country"
                    : null;
            string WithReason(string source) =>
                fallbackReason is null ? source : $"{fallbackReason}; used {source}";

            if (IsBasicCode(code, name)
                && formulaAstByCode.TryGetValue("UAE_BASIC_PCT", out var fallbackBasicAst)
                && TryEvaluate(fallbackBasicAst, out var fallbackBasic))
                return (fallbackBasic, WithReason("formula UAE_BASIC_PCT"));

            if (line.PercentOfBase.HasValue && line.PercentOfBase.Value > 0)
            {
                var pct = line.PercentOfBase.Value;
                var baseType = (line.PercentBase ?? "Gross").Trim();
                // Basic may not be known yet in the first pass; a later pass picks it up.
                if (baseType.Equals("Basic", StringComparison.OrdinalIgnoreCase) && basicAmount > 0)
                    return (Math.Round(basicAmount * pct / 100m, 2), WithReason($"{pct:0.##}% of Basic"));
                return (Math.Round(gross * pct / 100m, 2), WithReason($"{pct:0.##}% of Gross"));
            }

            if (line.FixedAmount.HasValue && line.FixedAmount.Value > 0)
                // True fixed amount from structure / formula-builder fixed config mirrored on the line.
                return (line.FixedAmount.Value, WithReason("fixed amount"));

            if (string.Equals(lineType, "Percent", StringComparison.OrdinalIgnoreCase)
                && line.PercentOfBase.HasValue)
                return (Math.Round(gross * (line.PercentOfBase.Value / 100m), 2), WithReason("% of Gross"));

            if (IsBasicCode(code, name))
                return (Math.Round(gross * 0.5m, 2, MidpointRounding.AwayFromZero), WithReason("50% of Gross"));

            return (0m, fallbackReason);
        }

        var earningRows = orderedEarnings.Select(line =>
        {
            var code = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
            var hasOverride = overrides.TryGetValue(line.ComponentCode ?? "", out var ov)
                || overrides.TryGetValue(code, out ov);
            return (Line: line, Code: code, Name: line.ComponentName ?? line.ComponentCode ?? code,
                IsBalance: IsBalanceEarning(code), IsManual: hasOverride, ManualAmount: hasOverride ? Math.Max(0m, ov) : 0m);
        }).ToList();

        var amounts = new decimal[earningRows.Count];
        var notes = new string?[earningRows.Count];

        // Publish manual overrides (and deferred balance lines as 0) first so formulas can reference them.
        for (var i = 0; i < earningRows.Count; i++)
        {
            var row = earningRows[i];
            if (row.IsManual)
            {
                amounts[i] = row.ManualAmount;
                notes[i] = "Manually adjusted amount";
            }
            Publish(row.Code, row.Name, amounts[i]);
        }

        // Evaluate in several passes so a formula may depend on any other component,
        // regardless of its sort order in the structure (e.g. HRA = 50% of BASIC listed first).
        const int maxPasses = 6;
        for (var pass = 0; pass < maxPasses; pass++)
        {
            var changed = false;
            for (var i = 0; i < earningRows.Count; i++)
            {
                var row = earningRows[i];
                if (row.IsManual || row.IsBalance) continue;
                var (amount, note) = ResolveEarning(row.Line, row.Code, row.Name);
                if (pass == 0 || amount != amounts[i]) changed = true;
                amounts[i] = amount;
                notes[i] = note;
                Publish(row.Code, row.Name, amount);
            }
            if (!changed) break;
        }

        var resolvedEarnings = new List<(string Code, string Name, decimal Amount, bool IsManual, bool IsBalance, string? Note)>();
        for (var i = 0; i < earningRows.Count; i++)
        {
            var row = earningRows[i];
            resolvedEarnings.Add((row.Code, row.Name, amounts[i], row.IsManual, row.IsBalance, notes[i]));
        }

        // Apply OTHER / special allowance as residual so earnings match gross when configured.
        var nonBalanceSum = resolvedEarnings.Where(e => !e.IsBalance).Sum(e => e.Amount);
        var residual = Math.Round(gross - nonBalanceSum, 2);
        for (var i = 0; i < resolvedEarnings.Count; i++)
        {
            var item = resolvedEarnings[i];
            if (!item.IsBalance || item.IsManual) continue;

            var line = earningRows[i].Line;
            var formulaCode = ResolveFormulaCode(line);
            decimal balanceAmount = Math.Max(0m, residual);
            var balanceNote = "Balancing amount (gross minus other earnings)";

            if (!string.IsNullOrWhiteSpace(formulaCode)
                && formulaAstByCode.TryGetValue(formulaCode, out var balanceAst)
                && TryEvaluate(balanceAst, out var formulaBalance))
            {
                balanceAmount = formulaBalance;
                balanceNote = $"Formula {formulaCode}";
            }

            resolvedEarnings[i] = (item.Code, item.Name, balanceAmount, item.IsManual, item.IsBalance, balanceNote);
            Publish(item.Code, item.Name, balanceAmount);
            residual = Math.Round(residual - balanceAmount, 2);
        }

        // If a residual remains, let an un-overridden balancing component absorb it so Total Earnings
        // stays aligned with Gross. A negative residual can only be absorbed by a line that has enough
        // to give back; otherwise a zero-amount line would be picked, clamped at 0, and earnings would
        // silently stay above gross.
        var sumEarnings = resolvedEarnings.Sum(e => e.Amount);
        residual = Math.Round(gross - sumEarnings, 2);
        if (Math.Abs(residual) > 0.01m)
        {
            static int BalancerRank(string code, bool isBalance) =>
                isBalance || code.Contains("SPECIAL", StringComparison.OrdinalIgnoreCase) ? 0
                : code.Contains("OTHER", StringComparison.OrdinalIgnoreCase) ? 1
                : code.Contains("ALLOW", StringComparison.OrdinalIgnoreCase) ? 2
                : int.MaxValue;

            var idx = resolvedEarnings
                .Select((e, i) => (e, i))
                .Where(x => !x.e.IsManual
                    && BalancerRank(x.e.Code, x.e.IsBalance) != int.MaxValue
                    && (residual > 0 || x.e.Amount + residual >= 0))
                .OrderBy(x => BalancerRank(x.e.Code, x.e.IsBalance))
                .Select(x => x.i)
                .DefaultIfEmpty(-1)
                .First();
            if (idx >= 0)
            {
                var item = resolvedEarnings[idx];
                var adjusted = Math.Round(Math.Max(0m, item.Amount + residual), 2);
                var balanceNote = item.Amount == 0
                    ? "Balancing amount (gross minus other earnings)"
                    : $"{item.Note ?? "Calculated"}; adjusted by {residual:0.##} to match gross";
                resolvedEarnings[idx] = (item.Code, item.Name, adjusted, item.IsManual, item.IsBalance, balanceNote);
                sumEarnings = resolvedEarnings.Sum(e => e.Amount);
            }
        }

        var basicRow = resolvedEarnings.FirstOrDefault(e => IsBasicCode(e.Code, e.Name));
        if (!string.IsNullOrWhiteSpace(basicRow.Code))
            basicAmount = basicRow.Amount;

        var hraAmount = resolvedEarnings
            .Where(e => e.Code.Contains("HRA", StringComparison.OrdinalIgnoreCase)
                || e.Code.Contains("HOUSING", StringComparison.OrdinalIgnoreCase))
            .Sum(e => e.Amount);
        var specialAmount = resolvedEarnings
            .Where(e => e.Code.Contains("SPECIAL", StringComparison.OrdinalIgnoreCase)
                || e.Code.Contains("OTHER", StringComparison.OrdinalIgnoreCase))
            .Sum(e => e.Amount);

        var resultLines = new List<GlobalPayrollEmployeeSalaryPreviewLineDto>();
        foreach (var e in resolvedEarnings)
        {
            resultLines.Add(new GlobalPayrollEmployeeSalaryPreviewLineDto(
                e.Code, e.Name, "Earning", e.Amount, e.IsManual, e.Note));
        }

        sumEarnings = resolvedEarnings.Sum(e => e.Amount);

        // Scheduled company-loan EMI for this employee (due on/before end of current UTC month).
        // Never fail the whole salary breakdown if loan lookup errors — preview must still render structure lines.
        var scheduledLoanEmi = 0m;
        if (dto.EmployeeId is Guid employeePublicId && employeePublicId != Guid.Empty)
        {
            try
            {
                var employeeId = await db.Employees.AsNoTracking().IgnoreQueryFilters()
                    .Where(e => e.PublicId == employeePublicId && !e.IsDeleted)
                    .Select(e => (long?)e.Id)
                    .FirstOrDefaultAsync(ct);
                if (employeeId is long empId && empId > 0)
                {
                    var periodEnd = new DateOnly(DateTime.UtcNow.Year, DateTime.UtcNow.Month,
                        DateTime.DaysInMonth(DateTime.UtcNow.Year, DateTime.UtcNow.Month));
                    var dueAmounts = await (
                        from sched in db.LoanRepaymentSchedules.AsNoTracking().IgnoreQueryFilters()
                        join plan in db.LoanRepaymentPlans.AsNoTracking().IgnoreQueryFilters() on sched.LoanRepaymentPlanId equals plan.Id
                        join loan in db.Loans.AsNoTracking().IgnoreQueryFilters() on plan.LoanId equals loan.Id
                        where !sched.IsDeleted && !plan.IsDeleted && !loan.IsDeleted
                              && loan.EmployeeId == empId
                              && loan.OutstandingBalance > 0.01m
                              && (loan.Status == "Disbursed"
                                  || loan.Status == "PartiallyRepaid"
                                  || loan.Status == "Active"
                                  || loan.Status == "Awaiting Disbursement"
                                  || loan.Status == "Approved"
                                  || loan.Status == "DisbursementPending"
                                  || loan.Status == "Finance Approved")
                              && plan.Status == "Active"
                              && sched.Status != "Paid"
                              && sched.DueDate <= periodEnd
                        select sched.TotalDue - sched.PrincipalRecovered - sched.InterestRecovered
                    ).ToListAsync(ct);
                    scheduledLoanEmi = Math.Round(
                        dueAmounts.Where(a => a > 0m).Sum(),
                        2,
                        MidpointRounding.AwayFromZero);
                }
            }
            catch
            {
                scheduledLoanEmi = 0m;
            }
        }

        var loanEmiApplied = false;
        foreach (var line in deductionLines)
        {
            var hasOverride = overrides.TryGetValue(line.ComponentCode, out var ov)
                || overrides.TryGetValue((line.ComponentCode ?? "").Trim().ToUpperInvariant(), out ov);
            if (hasOverride)
            {
                resultLines.Add(new GlobalPayrollEmployeeSalaryPreviewLineDto(
                    line.ComponentCode, line.ComponentName ?? line.ComponentCode, "Deduction", Math.Max(0, ov), true));
                continue;
            }

            var formulaCode = ResolveFormulaCode(line);
            decimal amount = 0;
            string? note = null;
            var codeUpper = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
            var isLoanRecoveryLine = codeUpper is "LOAN_RECOVERY" or "LOAN_EMI" or "LOAN"
                || codeUpper.Contains("LOAN", StringComparison.Ordinal);

            if (!string.IsNullOrWhiteSpace(formulaCode)
                && formulaAstByCode.TryGetValue(formulaCode, out var dedAst))
            {
                try
                {
                    var node = FormulaNode.Deserialize(dedAst);
                    var eval = GlobalPayrollFormulaEvaluator.Evaluate(node, evalContext);
                    if (eval.Success && eval.Value is FormulaValue fv)
                    {
                        amount = Math.Round(Math.Max(0m, fv.AsDecimal()), 2, MidpointRounding.AwayFromZero);
                        note = $"Evaluated via formula {formulaCode}";
                    }
                }
                catch
                {
                    // fall through to statutory / fixed
                }
            }

            if (amount == 0 && string.IsNullOrWhiteSpace(note))
            {
                var rule = MatchStatutoryRule(line, activeRules);
                var ruleVer = rule is null
                    ? null
                    : rule.Versions.FirstOrDefault(v => v.Id == rule.CurrentVersionId)
                      ?? rule.Versions.OrderByDescending(v => v.Id).FirstOrDefault();
                if (rule is not null && ruleVer is not null)
                {
                    var sim = adapter.Simulate(new SimulateStatutoryRuleDto
                    {
                        CountryCode = countryCode,
                        RuleCode = rule.Code,
                        GrossWage = sumEarnings > 0 ? sumEarnings : gross,
                        BasicWage = basicAmount > 0 ? basicAmount : null,
                        HraAmount = hraAmount > 0 ? hraAmount : null,
                        SpecialAllowanceAmount = specialAmount > 0 ? specialAmount : null,
                        EmployeeRate = ruleVer.EmployeeRate,
                        EmployerRate = ruleVer.EmployerRate,
                        WageCeiling = ruleVer.WageCeiling,
                        ContributionCeiling = ruleVer.ContributionCeiling,
                        RatesJson = ruleVer.RatesJson,
                        SlabsJson = ruleVer.SlabsJson,
                    });
                    amount = sim.EmployeeContribution;
                    note = sim.Notes.Count > 0 ? string.Join("; ", sim.Notes) : null;
                }
                else if (line.PercentOfBase.HasValue && line.PercentOfBase.Value > 0)
                {
                    amount = Math.Round((sumEarnings > 0 ? sumEarnings : gross) * line.PercentOfBase.Value / 100m, 2);
                }
                else if (line.FixedAmount.HasValue && line.FixedAmount.Value > 0)
                {
                    amount = line.FixedAmount.Value;
                }
            }

            if (amount == 0 && isLoanRecoveryLine && scheduledLoanEmi > 0 && !loanEmiApplied)
            {
                amount = scheduledLoanEmi;
                note = "Scheduled company loan EMI due this payroll period";
                loanEmiApplied = true;
            }

            resultLines.Add(new GlobalPayrollEmployeeSalaryPreviewLineDto(
                line.ComponentCode, line.ComponentName ?? line.ComponentCode, "Deduction", amount, false, note));
        }

        // If structure has no loan line, inject Company Loan EMI from override and/or schedule
        // so Process Recovery mappings appear in Employee Payroll Setup regardless of structure.
        var hasLoanLine = resultLines.Any(l =>
            string.Equals(l.Code, "LOAN_EMI", StringComparison.OrdinalIgnoreCase)
            || string.Equals(l.Code, "LOAN_RECOVERY", StringComparison.OrdinalIgnoreCase));
        if (!hasLoanLine)
        {
            decimal injected = 0m;
            var fromOverride = overrides.TryGetValue("LOAN_EMI", out var ovEmi)
                || overrides.TryGetValue("LOAN_RECOVERY", out ovEmi);
            if (fromOverride && ovEmi > 0m)
                injected = ovEmi;
            else if (scheduledLoanEmi > 0m)
                injected = scheduledLoanEmi;

            if (injected > 0m)
            {
                resultLines.Add(new GlobalPayrollEmployeeSalaryPreviewLineDto(
                    "LOAN_EMI",
                    "Company Loan EMI",
                    "Deduction",
                    injected,
                    fromOverride,
                    fromOverride
                        ? "Mapped from payroll recovery process"
                        : "Scheduled company loan EMI due this payroll period"));
                loanEmiApplied = true;
            }
        }

        var totalEarnings = Math.Round(resultLines.Where(l => l.ComponentType == "Earning").Sum(l => l.Amount), 2);
        var totalDeductions = Math.Round(resultLines.Where(l => l.ComponentType == "Deduction").Sum(l => l.Amount), 2);
        var netPay = Math.Round(totalEarnings - totalDeductions, 2);
        var earningsMatchGross = Math.Abs(totalEarnings - gross) <= 1m;

        return new GlobalPayrollEmployeeSalaryPreviewDto(
            currencyCode, gross, totalEarnings, totalDeductions, netPay, earningsMatchGross, resultLines);
    }

    static readonly System.Text.RegularExpressions.Regex ComponentVariableRegex = new(
        "\"name\"\\s*:\\s*\"(Component\\.[A-Za-z0-9_\\-]+)\"",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    static GpStatutoryRule? MatchStatutoryRule(
        GpSalaryStructureLine line,
        IReadOnlyList<GpStatutoryRule> rules)
    {
        var code = (line.ComponentCode ?? "").Trim().ToUpperInvariant();
        var name = (line.ComponentName ?? "").Trim().ToUpperInvariant();

        var exact = rules.FirstOrDefault(r => r.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (exact is not null) return exact;

        // Voluntary contributions (VPF etc.) are employee elections, not the statutory rule they
        // resemble by name: "VPF" contains "PF" but must not be charged at the Employee PF rate.
        if (code.StartsWith("VPF", StringComparison.Ordinal) || name.Contains("VOLUNTARY"))
            return null;

        var byFormulaRef = rules.FirstOrDefault(r =>
            !string.IsNullOrWhiteSpace(line.FormulaReference)
            && r.Code.Equals(line.FormulaReference.Trim(), StringComparison.OrdinalIgnoreCase));
        if (byFormulaRef is not null) return byFormulaRef;

        var isPf = code.Contains("PF") || name.Contains("PROVIDENT");
        var isEsi = code.Contains("ESI") || name.Contains("ESI");
        var isPt = code == "PT" || code.StartsWith("PT_") || code.StartsWith("PT-") || name.Contains("PROFESSIONAL TAX");
        var isTds = code.Contains("TDS") || name.Contains("TAX DEDUCTED") || name.Contains("INCOME TAX");
        var isGpssa = code.Contains("GPSSA") || name.Contains("GPSSA") || name.Contains("SOCIAL SECURITY");
        var isIloe = code.Contains("ILOE") || name.Contains("ILOE") || name.Contains("UNEMPLOYMENT");
        var isGcc = code.Contains("GCC") || name.Contains("GCC SOCIAL");

        if (isPf)
            return rules.FirstOrDefault(r => r.Code.Contains("PF", StringComparison.OrdinalIgnoreCase)
                || r.Name.Contains("Provident", StringComparison.OrdinalIgnoreCase));
        if (isEsi)
            return rules.FirstOrDefault(r => r.Code.Contains("ESI", StringComparison.OrdinalIgnoreCase));
        if (isPt)
            return rules.FirstOrDefault(r => r.Code.StartsWith("PT", StringComparison.OrdinalIgnoreCase)
                || r.Name.Contains("Professional Tax", StringComparison.OrdinalIgnoreCase));
        if (isTds)
            return rules.FirstOrDefault(r => r.Code.Contains("TDS", StringComparison.OrdinalIgnoreCase)
                || r.RuleType.Equals("IncomeTax", StringComparison.OrdinalIgnoreCase)
                || r.Name.Contains("TDS", StringComparison.OrdinalIgnoreCase));
        if (isGpssa)
            return rules.FirstOrDefault(r =>
                r.Code.Contains("GPSSA", StringComparison.OrdinalIgnoreCase)
                || r.RuleType.Equals("GPSSA", StringComparison.OrdinalIgnoreCase)
                || r.Name.Contains("GPSSA", StringComparison.OrdinalIgnoreCase));
        if (isIloe)
            return rules.FirstOrDefault(r =>
                r.Code.Contains("ILOE", StringComparison.OrdinalIgnoreCase)
                || r.RuleType.Equals("ILOE", StringComparison.OrdinalIgnoreCase));
        if (isGcc)
            return rules.FirstOrDefault(r =>
                r.Code.Contains("GCC", StringComparison.OrdinalIgnoreCase)
                || r.RuleType.Contains("GCC", StringComparison.OrdinalIgnoreCase));

        // Linked component on RatesJson (e.g. "linkedComponent":"GPSSA")
        return rules.FirstOrDefault(r =>
        {
            var ver = r.Versions.FirstOrDefault(v => v.Id == r.CurrentVersionId)
                ?? r.Versions.OrderByDescending(v => v.Id).FirstOrDefault();
            var rates = ver?.RatesJson;
            if (string.IsNullOrWhiteSpace(rates)) return false;
            return rates.Contains($"\"linkedComponent\":\"{code}\"", StringComparison.OrdinalIgnoreCase)
                || rates.Contains($"\"linkedComponent\": \"{code}\"", StringComparison.OrdinalIgnoreCase);
        });
    }

    public async Task<GlobalPayrollEmployeePayrollSetupSummaryDto> GetSummaryAsync(
        Guid? legalEntityId,
        Guid? organizationId,
        CancellationToken ct)
    {
        var totalEmployees = await GlobalPayrollTenantQuery.Employees(db, scope)
            .AsNoTracking()
            .Where(e => !e.IsDeleted && e.IsActive)
            .CountAsync(ct);

        var query = QueryProfiles()
            .AsNoTracking()
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .Where(p => p.Status != "Superseded" && p.Status != "Inactive");

        if (legalEntityId is Guid leId && leId != Guid.Empty)
            query = query.Where(p => p.LegalEntity.PublicId == leId);
        if (organizationId is Guid orgId && orgId != Guid.Empty)
            query = query.Where(p => p.Organization.PublicId == orgId);

        var activeSetups = await query.ToListAsync(ct);

        var configuredEmployeeIds = activeSetups
            .Where(p => string.Equals(p.ReadinessStatus, "Ready", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.EmployeeId)
            .Distinct()
            .Count();

        var invalidCount = activeSetups.Count(p =>
            string.Equals(p.ReadinessStatus, "Blocked", StringComparison.OrdinalIgnoreCase));

        var assignedEmployeeIds = activeSetups.Select(p => p.EmployeeId).Distinct().Count();
        var incompleteSetups = activeSetups.Count(p =>
            string.Equals(p.ReadinessStatus, "Incomplete", StringComparison.OrdinalIgnoreCase));
        var unassignedEmployees = Math.Max(0, totalEmployees - assignedEmployeeIds);
        var pendingCount = unassignedEmployees + incompleteSetups;

        var missingSalaryCount = unassignedEmployees + activeSetups.Count(p => p.BaseSalary <= 0m);

        var missingStatutoryCount = activeSetups.Count(p =>
            !string.IsNullOrWhiteSpace(p.ReadinessDetailsJson)
            && p.ReadinessDetailsJson.Contains("statutory", StringComparison.OrdinalIgnoreCase));

        // Check whether scoped Legal Entities have an active Time Masters mapping.
        var leQuery = GlobalPayrollTenantQuery.LegalEntitiesForSession(db, scope, currentUser).AsNoTracking();
        if (legalEntityId is Guid filterLe && filterLe != Guid.Empty)
        {
            await GlobalPayrollTenantQuery.RequireLegalEntityAsync(db, scope, currentUser, filterLe, ct);
            leQuery = leQuery.Where(le => le.PublicId == filterLe);
        }
        else if (organizationId is Guid filterOrg && filterOrg != Guid.Empty)
            leQuery = leQuery.Where(le => le.Organization.PublicId == filterOrg);

        var leIds = await leQuery.Select(le => le.Id).ToListAsync(ct);
        var mappedLeIds = leIds.Count == 0
            ? new HashSet<long>()
            : (await GlobalPayrollTenantQuery.TimeMastersMappings(db, scope)
                .AsNoTracking()
                .Where(m => leIds.Contains(m.LegalEntityId)
                    && (m.Status == "Active" || m.Status == "Published"))
                .Select(m => m.LegalEntityId)
                .Distinct()
                .ToListAsync(ct)).ToHashSet();

        var attendanceIssuesCount = leIds.Count(id => !mappedLeIds.Contains(id));

        return new GlobalPayrollEmployeePayrollSetupSummaryDto(
            TotalEmployees: totalEmployees,
            ConfiguredCount: configuredEmployeeIds,
            PendingCount: pendingCount,
            InvalidCount: invalidCount,
            MissingSalaryCount: missingSalaryCount,
            MissingStatutoryCount: missingStatutoryCount,
            AttendanceIssuesCount: attendanceIssuesCount);
    }

    public async Task<IReadOnlyList<GlobalPayrollEmployeePayrollSetupListItemDto>> ListAsync(
        Guid? legalEntityId,
        Guid? organizationId,
        string? search,
        string? status,
        CancellationToken ct)
    {
        var query = QueryProfiles()
            .AsNoTracking()
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .Include(p => p.ConfigurationProfile)
            .AsQueryable();

        if (legalEntityId is Guid leId && leId != Guid.Empty)
        {
            var le = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(db, scope, currentUser, leId, ct);
            query = query.Where(p => p.LegalEntityId == le.Id);
        }

        if (organizationId is Guid orgId && orgId != Guid.Empty)
            query = query.Where(p => p.Organization.PublicId == orgId);

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(p => p.Status == status.Trim() || p.ReadinessStatus == status.Trim());

        var rows = await query.OrderByDescending(p => p.ModifiedDate ?? p.CreatedDate).ToListAsync(ct);

        var employeeIds = rows.Select(r => r.EmployeeId).Distinct().ToList();
        var employees = await GlobalPayrollTenantQuery.GroupEmployees(db, scope)
            .AsNoTracking()
            .Where(e => employeeIds.Contains(e.Id))
            .ToDictionaryAsync(e => e.Id, ct);

        var structureIds = rows.Where(r => r.SalaryStructureId != null).Select(r => r.SalaryStructureId!.Value).Distinct().ToList();
        var structures = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
            .AsNoTracking()
            .Where(s => structureIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, ct);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            rows = rows.Where(p =>
            {
                employees.TryGetValue(p.EmployeeId, out var emp);
                var name = emp is null ? "" : $"{emp.FirstName} {emp.LastName}";
                return p.EmployeeCode.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || name.Contains(term, StringComparison.OrdinalIgnoreCase)
                    || (p.PayrollGroup?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false);
            }).ToList();
        }

        return rows.Select(p =>
        {
            employees.TryGetValue(p.EmployeeId, out var emp);
            Guid? structurePublicId = null;
            if (p.SalaryStructureId is long sid && structures.TryGetValue(sid, out var st))
                structurePublicId = st.PublicId;

            return new GlobalPayrollEmployeePayrollSetupListItemDto(
                p.PublicId,
                p.EmployeePublicId,
                p.EmployeeCode,
                emp is null ? p.EmployeeCode : $"{emp.FirstName} {emp.LastName}".Trim(),
                p.Organization.PublicId,
                p.Organization.Name,
                p.LegalEntity.PublicId,
                p.LegalEntity.Name,
                p.CountryCode,
                p.Jurisdiction,
                p.CurrencyCode,
                p.PayrollGroup,
                p.PayFrequency,
                structurePublicId,
                p.BaseSalary,
                p.EmploymentType,
                p.EmployeeCategory,
                p.EffectiveFrom,
                p.EffectiveTo,
                p.Status,
                p.ConfigurationProfile?.PublicId,
                p.ConfigurationProfileVersionLabel,
                p.ReadinessStatus,
                p.ModifiedDate ?? p.CreatedDate,
                HasCategoryMappingWarning: HasCategoryMappingWarning(p, structures));
        }).ToList();
    }

    public async Task<GlobalPayrollEmployeePayrollSetupDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var profile = await LoadProfileAsync(id, ct);
        return await MapDetailAsync(profile, ct);
    }

    public async Task<GlobalPayrollEmployeePayrollSetupDetailDto> SaveAsync(
        SaveGlobalPayrollEmployeePayrollSetupDto dto,
        CancellationToken ct)
    {
        var (organization, legalEntity) = await ResolveOrgAndLeAsync(dto.OrganizationId, dto.LegalEntityId, ct);
        var employee = await ResolveOrCreateEmployeeAsync(dto, legalEntity, ct);
        // Selecting Legal Entity on payroll setup must rebind the employee's home LE (GIE),
        // otherwise the picker keeps showing the old company (e.g. Infotech vs Trades).
        await EnsureHomeLegalEntityBindingAsync(employee, legalEntity, ct);
        await ApplyEmployeeDepartmentAsync(employee, dto.DepartmentId, ct);
        ApplyEmployeeName(employee, dto.EmployeeName);
        ValidateCommon(dto.PayFrequency, dto.CurrencyCode, dto.CountryCode, dto.BaseSalary);

        var configProfile = await ResolvePublishedConfigurationProfileAsync(
            dto.ConfigurationProfileId, organization.Id, legalEntity.Id, dto.CountryCode, ct);
        var salaryStructure = await ResolveSalaryStructureAsync(
            dto.SalaryStructureId, dto.CountryCode, dto.CurrencyCode, configProfile, ct);

        var schema = ResolveFieldSchema(configProfile, dto.CountryCode);
        if (SkipRequiredEmployeeFields)
            schema = schema.Select(f => f with { Required = false }).ToList();
        var fieldValues = GlobalPayrollEmployeePayrollReadiness.ParseFieldValues(dto.FieldValuesJson);
        // Salary setup UI collects structure/gross first. Missing payment / AE statutory fields
        // must not block save — readiness marks Incomplete/Blocked until those are completed.
        var fieldErrors = GlobalPayrollEmployeeFieldSchemaCatalog.ValidateFieldValues(
            schema, fieldValues, enforceRequired: false);
        if (fieldErrors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", fieldErrors));

        ValidateCategoryStructureAssignment(
            salaryStructure,
            dto.EmployeeCategory,
            dto.AllowCategoryStructureOverride,
            dto.CategoryStructureOverrideReason);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        GpEmployeePayrollProfile profile;
        if (dto.Id is Guid publicId && publicId != Guid.Empty)
        {
            profile = await LoadProfileAsync(publicId, ct);
            if (profile.EmployeeId != employee.Id)
                throw new InvalidOperationException(
                    "Cannot change the employee on an existing payroll setup. Create a new profile or revise.");

            var editEffectiveFrom = dto.EffectiveFrom ?? profile.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var editEffectiveTo = dto.EffectiveTo;
            var editOverlap = await QueryProfiles().AnyAsync(
                p => p.Id != profile.Id
                     && p.EmployeeId == employee.Id
                     && p.LegalEntityId == legalEntity.Id
                     && p.Status != "Superseded"
                     && p.Status != "Inactive"
                     && (p.EffectiveTo == null || p.EffectiveTo >= editEffectiveFrom)
                     && (editEffectiveTo == null || p.EffectiveFrom == null || p.EffectiveFrom <= editEffectiveTo),
                ct);
            if (editOverlap)
                throw new InvalidOperationException(
                    "Effective date range overlaps an existing active payroll setup for this employee and legal entity.");

            ApplyFields(profile, dto, organization, legalEntity, employee, configProfile, salaryStructure);
            profile.ModifiedDate = DateTime.UtcNow;
            profile.ModifiedBy = scope.UserId;
            await ReplaceOverridesAsync(profile, dto.ComponentOverrides, ct);
            await RefreshReadinessAsync(profile, configProfile, salaryStructure, ct);
            await WriteActivityAsync(profile.Id, "Updated",
                $"Payroll setup for {employee.EmployeeCode} updated.", ct);
            await WriteCategoryOverrideActivityIfNeededAsync(profile, dto, salaryStructure, ct);
        }
        else
        {
            var overlap = await QueryProfiles().AnyAsync(
                p => p.EmployeeId == employee.Id
                     && p.LegalEntityId == legalEntity.Id
                     && p.Status != "Superseded"
                     && p.Status != "Inactive"
                     && (p.EffectiveTo == null || p.EffectiveTo >= (dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow))),
                ct);
            if (overlap)
                throw new InvalidOperationException(
                    "An active/open payroll setup already exists for this employee and legal entity. Use Revise instead.");

            profile = new GpEmployeePayrollProfile
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            ApplyFields(profile, dto, organization, legalEntity, employee, configProfile, salaryStructure);
            db.GpEmployeePayrollProfiles.Add(profile);
            await db.SaveChangesAsync(ct);
            await ReplaceOverridesAsync(profile, dto.ComponentOverrides, ct);
            await RefreshReadinessAsync(profile, configProfile, salaryStructure, ct);
            await WriteActivityAsync(profile.Id, "Created",
                $"Payroll setup for {employee.EmployeeCode} created.", ct);
            await WriteCategoryOverrideActivityIfNeededAsync(profile, dto, salaryStructure, ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(profile.PublicId, ct);
    }

    public async Task<BulkAssignEmployeePayrollSetupResultDto> BulkAssignAsync(
        BulkAssignEmployeePayrollSetupDto dto,
        CancellationToken ct)
    {
        if (dto.EmployeeIds is null || dto.EmployeeIds.Count == 0)
            throw new InvalidOperationException("At least one employee is required for bulk assign.");
        if (dto.ConfigurationProfileId is null || dto.ConfigurationProfileId == Guid.Empty)
            throw new InvalidOperationException(
                "A Published Configuration Profile is required for bulk assignment.");
        if (dto.EffectiveFrom is null)
            throw new InvalidOperationException("EffectiveFrom is required for bulk assignment.");

        var (organization, legalEntity) = await ResolveOrgAndLeAsync(dto.OrganizationId, dto.LegalEntityId, ct);
        ValidateCommon(dto.PayFrequency, dto.CurrencyCode, dto.CountryCode, dto.BaseSalary);
        var configProfile = await ResolvePublishedConfigurationProfileAsync(
            dto.ConfigurationProfileId, organization.Id, legalEntity.Id, dto.CountryCode, ct)
            ?? throw new InvalidOperationException("Published Configuration Profile is required.");
        var salaryStructure = await ResolveSalaryStructureAsync(
            dto.SalaryStructureId, dto.CountryCode, dto.CurrencyCode, configProfile, ct);
        if (salaryStructure is null)
            throw new InvalidOperationException("Salary Structure is required for bulk assignment.");

        var distinctIds = dto.EmployeeIds.Where(id => id != Guid.Empty).Distinct().ToList();
        var employees = await AssignableEmployees()
            .Where(e => distinctIds.Contains(e.PublicId))
            .ToListAsync(ct);

        if (employees.Count != distinctIds.Count)
            throw new InvalidOperationException(
                "One or more employees were not found in this company. Cross-company assignment is not allowed.");

        var created = new List<Guid>();
        var skipped = 0;
        var warnings = new List<string>();
        var incompatible = new List<string>();
        var failures = new List<string>();
        var effectiveFrom = dto.EffectiveFrom.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var employee in employees)
        {
            var softWarnings = BuildEmployeeEligibilityWarnings(employee, legalEntity.CountryCode, dto.CountryCode);
            if (softWarnings.Any(w => w.Contains("termination", StringComparison.OrdinalIgnoreCase)))
            {
                skipped++;
                incompatible.Add($"{employee.EmployeeCode}: terminated — not eligible.");
                continue;
            }

            warnings.AddRange(softWarnings.Select(w => $"{employee.EmployeeCode}: {w}"));

            var exists = await QueryProfiles().AnyAsync(
                p => p.EmployeeId == employee.Id
                     && p.LegalEntityId == legalEntity.Id
                     && p.EffectiveTo == null
                     && p.Status != "Superseded",
                ct);
            if (exists)
            {
                skipped++;
                incompatible.Add(
                    $"{employee.EmployeeCode}: open setup already exists — not overwritten. Use Revise.");
                continue;
            }

            try
            {
                await EnsureHomeLegalEntityBindingAsync(employee, legalEntity, ct);
                var profile = new GpEmployeePayrollProfile
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = scope.CompanyId,
                    CreatedDate = DateTime.UtcNow,
                    CreatedBy = scope.UserId,
                };
                ApplyFields(
                    profile,
                    new SaveGlobalPayrollEmployeePayrollSetupDto
                    {
                        EmployeeId = employee.PublicId,
                        OrganizationId = organization.PublicId,
                        LegalEntityId = legalEntity.PublicId,
                        ConfigurationProfileId = configProfile.PublicId,
                        CountryCode = dto.CountryCode,
                        Jurisdiction = dto.Jurisdiction,
                        CurrencyCode = dto.CurrencyCode,
                        PayrollGroup = dto.PayrollGroup,
                        PayFrequency = dto.PayFrequency,
                        SalaryStructureId = salaryStructure.PublicId,
                        BaseSalary = dto.BaseSalary,
                        TaxProfileJson = dto.TaxProfileJson,
                        EmploymentType = string.IsNullOrWhiteSpace(dto.EmploymentType)
                            ? employee.EmploymentType
                            : dto.EmploymentType,
                        EffectiveFrom = dto.EffectiveFrom,
                        EffectiveTo = dto.EffectiveTo,
                        Status = string.IsNullOrWhiteSpace(dto.Status) ? "Active" : dto.Status,
                    },
                    organization,
                    legalEntity,
                    employee,
                    configProfile,
                    salaryStructure);
                db.GpEmployeePayrollProfiles.Add(profile);
                await db.SaveChangesAsync(ct);
                await RefreshReadinessAsync(profile, configProfile, salaryStructure, ct);
                await WriteActivityAsync(
                    profile.Id,
                    "BulkAssigned",
                    $"Bulk-assigned payroll setup for {employee.EmployeeCode} (profile {configProfile.VersionLabel}).",
                    ct);
                created.Add(profile.PublicId);
            }
            catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
            {
                skipped++;
                failures.Add($"{employee.EmployeeCode}: {ex.Message}");
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new BulkAssignEmployeePayrollSetupResultDto(
            created.Count,
            skipped,
            created,
            warnings.Concat(incompatible).Concat(failures).Distinct().ToList(),
            EligibleCount: employees.Count - incompatible.Count,
            IncompatibleEmployees: incompatible,
            Failures: failures);
    }

    public async Task<GlobalPayrollEmployeePayrollSetupDetailDto> ReviseAsync(
        Guid id,
        ReviseEmployeePayrollSetupDto dto,
        CancellationToken ct)
    {
        var source = await LoadProfileAsync(id, ct);
        if (dto.EffectiveFrom == default)
            throw new InvalidOperationException("EffectiveFrom is required for revise.");

        if (source.EffectiveFrom is DateOnly priorFrom && dto.EffectiveFrom <= priorFrom)
            throw new InvalidOperationException("Revised EffectiveFrom must be after the current EffectiveFrom.");

        var configProfile = await ResolvePublishedConfigurationProfileAsync(
            dto.ConfigurationProfileId ?? source.ConfigurationProfile?.PublicId,
            source.OrganizationId,
            source.LegalEntityId,
            source.CountryCode,
            ct,
            organizationIsInternalId: true,
            legalEntityIsInternalId: true);
        var salaryStructure = await ResolveSalaryStructureAsync(
            dto.SalaryStructureId,
            source.CountryCode,
            source.CurrencyCode,
            configProfile,
            ct);
        if (salaryStructure is null && source.SalaryStructureId is long sid)
        {
            salaryStructure = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .FirstOrDefaultAsync(s => s.Id == sid, ct);
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        source.EffectiveTo = dto.EffectiveFrom.AddDays(-1);
        source.ModifiedDate = DateTime.UtcNow;
        source.ModifiedBy = scope.UserId;
        if (string.Equals(source.Status, "Active", StringComparison.OrdinalIgnoreCase))
            source.Status = "Superseded";

        await WriteActivityAsync(
            source.Id,
            "Superseded",
            $"Profile closed as of {source.EffectiveTo:yyyy-MM-dd} for revision.",
            ct);

        var employee = await GlobalPayrollTenantQuery.GroupEmployees(db, scope)
            .FirstOrDefaultAsync(e => e.Id == source.EmployeeId, ct)
            ?? throw new KeyNotFoundException("Employee linked to this setup was not found in this company.");

        var revised = new GpEmployeePayrollProfile
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            EmployeeId = source.EmployeeId,
            EmployeePublicId = source.EmployeePublicId,
            EmployeeCode = source.EmployeeCode,
            OrganizationId = source.OrganizationId,
            LegalEntityId = source.LegalEntityId,
            CountryCode = source.CountryCode,
            Jurisdiction = dto.Jurisdiction ?? source.Jurisdiction,
            CurrencyCode = source.CurrencyCode,
            PayrollGroup = dto.PayrollGroup ?? source.PayrollGroup,
            PayFrequency = string.IsNullOrWhiteSpace(dto.PayFrequency) ? source.PayFrequency : dto.PayFrequency.Trim(),
            SalaryStructureId = salaryStructure?.Id ?? source.SalaryStructureId,
            BaseSalary = dto.BaseSalary ?? source.BaseSalary,
            SalaryRevisionReason = string.IsNullOrWhiteSpace(dto.SalaryRevisionReason)
                ? null
                : dto.SalaryRevisionReason.Trim(),
            ConfigurationProfileId = configProfile?.Id ?? source.ConfigurationProfileId,
            ConfigurationProfileVersionLabel = configProfile?.VersionLabel ?? source.ConfigurationProfileVersionLabel,
            ProfileEffectiveFrom = dto.EffectiveFrom,
            ProfileEffectiveTo = dto.EffectiveTo,
            TaxProfileJson = dto.TaxProfileJson ?? source.TaxProfileJson,
            FieldValuesJson = dto.FieldValuesJson ?? source.FieldValuesJson,
            StatutoryAssignmentsJson = dto.StatutoryAssignments is { Count: > 0 }
                ? JsonSerializer.Serialize(dto.StatutoryAssignments, JsonOptions)
                : source.StatutoryAssignmentsJson,
            PaymentDetailsJson = GlobalPayrollPaymentDetailsSecurity.MergeAndSerialize(
                source.PaymentDetailsJson, dto.PaymentDetails, paymentProtector) ?? source.PaymentDetailsJson,
            EmploymentType = string.IsNullOrWhiteSpace(dto.EmploymentType)
                ? source.EmploymentType
                : dto.EmploymentType.Trim(),
            EffectiveFrom = dto.EffectiveFrom,
            EffectiveTo = dto.EffectiveTo,
            Status = string.IsNullOrWhiteSpace(dto.Status) ? "Active" : dto.Status.Trim(),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };

        if (!PayFrequencies.Contains(revised.PayFrequency))
            throw new InvalidOperationException($"Unsupported pay frequency '{revised.PayFrequency}'.");

        db.GpEmployeePayrollProfiles.Add(revised);
        await db.SaveChangesAsync(ct);

        var overrideDtos = dto.ComponentOverrides
            ?? source.ComponentOverrides
                .Where(o => !o.IsDeleted)
                .Select(o => new SaveEmployeePayrollComponentOverrideDto
                {
                    ComponentCode = o.ComponentCode,
                    ComponentName = o.ComponentName,
                    OverrideType = o.OverrideType,
                    OverrideValue = o.OverrideValue,
                    FormulaExpression = o.FormulaExpression,
                    Notes = o.Notes,
                    EffectiveFrom = dto.EffectiveFrom,
                    EffectiveTo = dto.EffectiveTo,
                    Status = o.Status,
                })
                .ToList();

        await ReplaceOverridesAsync(revised, overrideDtos, ct);
        await RefreshReadinessAsync(revised, configProfile, salaryStructure, ct);
        await WriteActivityAsync(
            revised.Id,
            "Revised",
            $"Revised from prior setup {source.PublicId} for {employee.EmployeeCode}.",
            ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(revised.PublicId, ct);
    }

    public async Task<GlobalPayrollPayrollReadinessDto> ValidateEligibilityAsync(Guid id, CancellationToken ct)
    {
        var profile = await LoadProfileAsync(id, ct);
        var detail = await MapDetailAsync(profile, ct);
        profile.ReadinessStatus = detail.Readiness.Status;
        profile.ReadinessDetailsJson = JsonSerializer.Serialize(detail.Readiness, JsonOptions);
        profile.ModifiedDate = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return detail.Readiness;
    }

    bool IsSuperAdminScope() =>
        scope.IsSystemAdmin
        || scope.Roles.Any(r =>
            string.Equals(r, "SuperAdmin", StringComparison.OrdinalIgnoreCase)
            || string.Equals(r, "Super Admin", StringComparison.OrdinalIgnoreCase));

    public async Task<IReadOnlyList<GlobalPayrollEmployeeOptionDto>> ListEligibleEmployeesAsync(
        string? search,
        Guid? legalEntityId,
        Guid? organizationId,
        CancellationToken ct)
    {
        // When a workspace Legal Entity is selected, scope to that LE's country peers
        // under the same GP organization (e.g. UAE pack → Finserv/Bullion/Trades/ABS),
        // never the unscoped cross-company employee dump Super Admin used to get.
        long companyId = scope.CompanyId;
        HashSet<long>? peerLeIds = null;
        Dictionary<long, string> leDisplayById = new();

        if (legalEntityId is Guid lePublic && lePublic != Guid.Empty)
        {
            var selectedLe = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
                db, scope, currentUser, lePublic, ct);
            companyId = selectedLe.CompanyId;

            var peerLes = await db.GpLegalEntities.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(le => !le.IsDeleted
                    && le.CompanyId == selectedLe.CompanyId
                    && le.OrganizationId == selectedLe.OrganizationId
                    && le.CountryCode == selectedLe.CountryCode)
                .Select(le => new { le.Id, le.Code, le.Name })
                .ToListAsync(ct);

            peerLeIds = peerLes.Select(x => x.Id).ToHashSet();
            foreach (var le in peerLes)
                leDisplayById[le.Id] = DisplayPayrollCompanyName(le.Code, le.Name);
        }
        else if (organizationId is Guid orgPublic && orgPublic != Guid.Empty)
        {
            var org = await GlobalPayrollTenantQuery.Organizations(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.PublicId == orgPublic, ct)
                ?? throw new KeyNotFoundException("Organization was not found.");
            companyId = org.CompanyId;
        }

        IQueryable<Employee> baseQuery = db.Employees.IgnoreQueryFilters().AsNoTracking()
            .Where(e => !e.IsDeleted && e.CompanyId == companyId);

        if (!currentUser.IsSystemAdmin)
            baseQuery = SessionEmployeeQuery.ForSession(baseQuery, db, currentUser, companyId);

        Dictionary<long, long> employeeToLeId = new();
        if (peerLeIds is { Count: > 0 })
        {
            var gieLinks = await db.GlobalIdentityEmployees.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(l => !l.IsDeleted
                    && l.LinkStatus == "Verified"
                    && l.CompanyId == companyId
                    && l.LegalEntityId != null
                    && peerLeIds.Contains(l.LegalEntityId.Value))
                .Select(l => new { l.EmployeeId, LegalEntityId = l.LegalEntityId!.Value })
                .ToListAsync(ct);

            var profileLinks = await GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
                .AsNoTracking()
                .Where(p => peerLeIds.Contains(p.LegalEntityId) && p.CompanyId == companyId)
                .Select(p => new { p.EmployeeId, p.LegalEntityId })
                .ToListAsync(ct);

            foreach (var link in gieLinks)
                employeeToLeId.TryAdd(link.EmployeeId, link.LegalEntityId);
            foreach (var link in profileLinks)
                employeeToLeId.TryAdd(link.EmployeeId, link.LegalEntityId);

            var allowedIds = employeeToLeId.Keys.ToHashSet();
            baseQuery = baseQuery.Where(e => allowedIds.Contains(e.Id));
        }
        else if (legalEntityId is Guid)
        {
            // LE was requested but no peer LEs resolved — return empty rather than India leakage.
            return [];
        }

        var query = baseQuery
            .Include(e => e.Company)
            .Include(e => e.Department)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e =>
                e.EmployeeCode.Contains(term)
                || e.FirstName.Contains(term)
                || e.LastName.Contains(term)
                || (e.Company != null && e.Company.Name.Contains(term))
                || (e.Department != null && e.Department.Name.Contains(term)));
        }

        var rows = await query
            .OrderBy(e => e.EmployeeCode)
            .ToListAsync(ct);

        return rows.Select(e =>
        {
            string? companyName = e.Company?.Name;
            if (employeeToLeId.TryGetValue(e.Id, out var leId)
                && leDisplayById.TryGetValue(leId, out var leName))
                companyName = leName;

            return new GlobalPayrollEmployeeOptionDto(
                e.PublicId,
                e.EmployeeCode,
                $"{e.FirstName} {e.LastName}".Trim(),
                e.EmploymentType,
                e.EmploymentStatus,
                companyName,
                e.Department?.Name,
                e.Department?.PublicId);
        }).ToList();
    }

    static string DisplayPayrollCompanyName(string code, string name) =>
        string.Equals(code, "AETRAM-AE", StringComparison.OrdinalIgnoreCase)
            ? "Aetram Business Solutions"
            : name;

    async Task ApplyEmployeeDepartmentAsync(Employee employee, Guid? departmentPublicId, CancellationToken ct)
    {
        if (departmentPublicId is not Guid deptId || deptId == Guid.Empty)
            return;

        var department = await db.Departments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.PublicId == deptId && !d.IsDeleted && d.CompanyId == employee.CompanyId, ct)
            ?? throw new InvalidOperationException("Department was not found for this employee company.");

        if (employee.DepartmentId == department.Id)
            return;

        employee.DepartmentId = department.Id;
        employee.ModifiedDate = DateTime.UtcNow;
        employee.ModifiedBy = scope.UserId;
    }

    static void ApplyEmployeeName(Employee employee, string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return;

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = parts.Length == 0 ? "Employee" : parts[0];
        var last = parts.Length <= 1 ? first : string.Join(' ', parts.Skip(1));
        if (string.Equals(employee.FirstName, first, StringComparison.Ordinal)
            && string.Equals(employee.LastName, last, StringComparison.Ordinal))
            return;

        employee.FirstName = first;
        employee.LastName = last;
        employee.ModifiedDate = DateTime.UtcNow;
    }

    /// <summary>
    /// Rebinds the employee's home legal entity (GlobalIdentityEmployee + UserEntityAccess)
    /// to the LE selected on payroll setup so directory/picker labels match the assignment.
    /// </summary>
    async Task EnsureHomeLegalEntityBindingAsync(
        Employee employee,
        GpLegalEntity legalEntity,
        CancellationToken ct)
    {
        if (employee.CompanyId != legalEntity.CompanyId)
        {
            employee.CompanyId = legalEntity.CompanyId;
            employee.ModifiedDate = DateTime.UtcNow;
            employee.ModifiedBy = scope.UserId;
        }

        var links = await db.GlobalIdentityEmployees.IgnoreQueryFilters()
            .Where(g => g.EmployeeId == employee.Id)
            .ToListAsync(ct);

        if (links.Count == 0)
        {
            // Provision a GIE when the employee has a linked user/global identity.
            var user = await db.Users.IgnoreQueryFilters()
                .FirstOrDefaultAsync(u => u.EmployeeId == employee.Id && !u.IsDeleted, ct);
            if (user is not null)
            {
                var giId = await db.GlobalIdentityUsers.IgnoreQueryFilters()
                    .Where(giu => giu.UserId == user.Id && !giu.IsDeleted)
                    .Select(giu => (long?)giu.GlobalIdentityId)
                    .FirstOrDefaultAsync(ct);
                if (giId is long globalIdentityId)
                {
                    db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
                    {
                        PublicId = Guid.NewGuid(),
                        GlobalIdentityId = globalIdentityId,
                        EmployeeId = employee.Id,
                        CompanyId = legalEntity.CompanyId,
                        LegalEntityId = legalEntity.Id,
                        CountryCode = legalEntity.CountryCode,
                        LinkStatus = "Verified",
                        LinkedAt = DateTime.UtcNow,
                        LinkedBy = scope.UserId,
                    });
                    await EnsureUserEntityAccessForLegalEntityAsync(
                        user.Id, globalIdentityId, legalEntity, ct);
                }
            }

            return;
        }

        foreach (var link in links)
        {
            link.LegalEntityId = legalEntity.Id;
            link.CompanyId = legalEntity.CompanyId;
            link.CountryCode = legalEntity.CountryCode;
            link.LinkStatus = "Verified";
            link.IsDeleted = false;
            if (link.LinkedAt == default)
                link.LinkedAt = DateTime.UtcNow;

            var userIds = await db.Users.IgnoreQueryFilters()
                .Where(u => u.EmployeeId == employee.Id && !u.IsDeleted)
                .Select(u => u.Id)
                .ToListAsync(ct);
            foreach (var userId in userIds)
            {
                await EnsureUserEntityAccessForLegalEntityAsync(
                    userId, link.GlobalIdentityId, legalEntity, ct);
            }
        }
    }

    async Task EnsureUserEntityAccessForLegalEntityAsync(
        long userId,
        long globalIdentityId,
        GpLegalEntity legalEntity,
        CancellationToken ct)
    {
        var access = await db.UserEntityAccesses.IgnoreQueryFilters()
            .FirstOrDefaultAsync(a => a.UserId == userId && a.LegalEntityId == legalEntity.Id, ct);
        if (access is null)
        {
            db.UserEntityAccesses.Add(new UserEntityAccess
            {
                PublicId = Guid.NewGuid(),
                GlobalIdentityId = globalIdentityId,
                UserId = userId,
                CompanyId = legalEntity.CompanyId,
                LegalEntityId = legalEntity.Id,
                IsActive = true,
                LinkStatus = "Verified",
                GrantedAt = DateTime.UtcNow,
                GrantedBy = scope.UserId,
                GrantReason = "Payroll setup legal entity assignment",
            });
            return;
        }

        access.GlobalIdentityId = globalIdentityId;
        access.CompanyId = legalEntity.CompanyId;
        access.IsActive = true;
        access.IsDeleted = false;
        access.LinkStatus = "Verified";
        access.RevokedAt = null;
        access.GrantedAt = DateTime.UtcNow;
        access.GrantReason = "Payroll setup legal entity assignment";
    }

    async Task<Employee> ResolveOrCreateEmployeeAsync(
        SaveGlobalPayrollEmployeePayrollSetupDto dto,
        GpLegalEntity legalEntity,
        CancellationToken ct)
    {
        if (dto.EmployeeId is Guid existingId && existingId != Guid.Empty)
            return await ResolveEmployeeAsync(existingId, ct);

        if (!dto.CreateEmployee || string.IsNullOrWhiteSpace(dto.EmployeeName))
            throw new InvalidOperationException("Employee is required. Choose an employee or Other with a typed name.");

        var parts = dto.EmployeeName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = parts.Length == 0 ? "Employee" : parts[0];
        var last = parts.Length <= 1 ? first : string.Join(' ', parts.Skip(1));
        var code = await NextOtherEmployeeCodeAsync(legalEntity.CompanyId, ct);

        long? departmentId = null;
        if (dto.DepartmentId is Guid deptPublic && deptPublic != Guid.Empty)
        {
            departmentId = await db.Departments.IgnoreQueryFilters()
                .Where(d => d.PublicId == deptPublic && !d.IsDeleted && d.CompanyId == legalEntity.CompanyId)
                .Select(d => (long?)d.Id)
                .FirstOrDefaultAsync(ct);
        }

        var employee = new Employee
        {
            PublicId = Guid.NewGuid(),
            CompanyId = legalEntity.CompanyId,
            EmployeeCode = code,
            FirstName = first,
            LastName = last,
            DepartmentId = departmentId,
            JoinDate = DateOnly.FromDateTime(DateTime.UtcNow),
            EmploymentType = string.IsNullOrWhiteSpace(dto.EmploymentType) ? "FullTime" : dto.EmploymentType,
            EmploymentStatus = "Active",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.Employees.Add(employee);
        await db.SaveChangesAsync(ct);

        var email = $"{code.ToLowerInvariant()}@uae.aetram.local";
        var identity = await db.GlobalIdentities.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.NormalizedEmail == email.ToUpperInvariant() && !g.IsDeleted, ct);
        if (identity is null)
        {
            identity = new GlobalIdentity
            {
                PublicId = Guid.NewGuid(),
                Email = email,
                NormalizedEmail = email.ToUpperInvariant(),
                EmailVerified = false,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
            };
            db.GlobalIdentities.Add(identity);
            await db.SaveChangesAsync(ct);
        }

        db.GlobalIdentityEmployees.Add(new GlobalIdentityEmployee
        {
            PublicId = Guid.NewGuid(),
            GlobalIdentityId = identity.Id,
            EmployeeId = employee.Id,
            CompanyId = legalEntity.CompanyId,
            LegalEntityId = legalEntity.Id,
            CountryCode = legalEntity.CountryCode,
            LinkStatus = "Verified",
            LinkedAt = DateTime.UtcNow,
            LinkedBy = scope.UserId,
        });
        await db.SaveChangesAsync(ct);
        return employee;
    }

    async Task<string> NextOtherEmployeeCodeAsync(long companyId, CancellationToken ct)
    {
        var prefix = "UAE-OTHER-";
        var existing = await db.Employees.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.CompanyId == companyId && !e.IsDeleted && e.EmployeeCode.StartsWith(prefix))
            .Select(e => e.EmployeeCode)
            .ToListAsync(ct);
        var max = 0;
        foreach (var code in existing)
        {
            var tail = code.Length > prefix.Length ? code[prefix.Length..] : "";
            if (int.TryParse(tail, out var n) && n > max)
                max = n;
        }
        return $"{prefix}{(max + 1):D3}";
    }

    public async Task<IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto>> GetFieldSchemaAsync(
        string countryCode,
        Guid? configurationProfileId,
        CancellationToken ct)
    {
        var effectiveCountry = LegalEntityScope.ResolveListCountryCode(currentUser, countryCode)
            ?? (string.IsNullOrWhiteSpace(countryCode) ? "IN" : countryCode.Trim().ToUpperInvariant());
        LegalEntityScope.EnsureCountryInSession(currentUser, effectiveCountry);
        countryCode = effectiveCountry;

        if (configurationProfileId is Guid profileId && profileId != Guid.Empty)
        {
            var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Include(p => p.CountryPackVersion)
                .Include(p => p.CountryPack)
                .FirstOrDefaultAsync(p => p.PublicId == profileId, ct);
            if (profile?.CountryPackVersion is not null)
            {
                return GlobalPayrollEmployeeFieldSchemaCatalog.ParseOrDefault(
                    profile.CountryPackVersion.EmployeeFieldSchemaJson,
                    profile.CountryPack?.CountryCode ?? countryCode);
            }
        }

        return GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry(countryCode);
    }

    public async Task<GlobalPayrollResolvedProfileBindingsDto> ResolveConfigurationProfileAsync(
        Guid configurationProfileId,
        CancellationToken ct)
    {
        var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .AsNoTracking()
            .Include(p => p.CountryPack)
            .Include(p => p.CountryPackVersion)
            .Include(p => p.ConfigurationTemplate)
            .Include(p => p.ConfigurationTemplateVersion)!
                .ThenInclude(v => v!.Components)
            .Include(p => p.ConfigurationTemplateVersion)!
                .ThenInclude(v => v!.FormulaMappings)
            .Include(p => p.ConfigurationTemplateVersion)!
                .ThenInclude(v => v!.PolicyMappings)
            .Include(p => p.ConfigurationTemplateVersion)!
                .ThenInclude(v => v!.SalaryStructures)
            .Include(p => p.LegalEntity)
            .FirstOrDefaultAsync(p => p.PublicId == configurationProfileId, ct)
            ?? throw new KeyNotFoundException("Configuration profile was not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "configuration profile");

        if (!string.Equals(profile.Status, "Published", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(profile.Status, "Active", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Only Published (or Active) configuration profiles can be assigned for payroll.");

        return await BuildResolvedBindingsAsync(profile, ct);
    }

    public async Task<byte[]> DownloadImportTemplateAsync(
        string countryCode,
        Guid? configurationProfileId,
        CancellationToken ct)
    {
        var fields = await GetFieldSchemaAsync(countryCode, configurationProfileId, ct);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Import");
        var headers = new List<string>
        {
            "EmployeeCode", "BaseSalary", "CurrencyCode", "PayFrequency",
            "SalaryStructureCode", "EffectiveFrom", "EmploymentType", "PayrollGroup",
            "PaymentMethod", "BankName", "AccountReference", "RoutingCode", "Iban",
        };
        headers.AddRange(fields.Where(f => !f.Key.StartsWith("payment.", StringComparison.OrdinalIgnoreCase))
            .Select(f => f.Key));
        for (var i = 0; i < headers.Count; i++)
            sheet.Cell(1, i + 1).Value = headers[i];
        sheet.Cell(2, 1).Value = "E001";
        sheet.Cell(2, 2).Value = 50000;
        sheet.Cell(2, 3).Value = countryCode.ToUpperInvariant() switch
        {
            "US" => "USD",
            "AE" => "AED",
            "GB" or "UK" => "GBP",
            _ => "INR",
        };
        sheet.Cell(2, 4).Value = "Monthly";
        sheet.Cell(2, 6).Value = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd");
        sheet.Cell(2, 9).Value = "BankTransfer";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<GlobalPayrollEmployeeImportBatchDto> PreviewImportAsync(
        Stream fileStream,
        string fileName,
        Guid organizationId,
        Guid legalEntityId,
        Guid? configurationProfileId,
        string countryCode,
        CancellationToken ct)
    {
        var (organization, legalEntity) = await ResolveOrgAndLeAsync(organizationId, legalEntityId, ct);
        var configProfile = await ResolvePublishedConfigurationProfileAsync(
            configurationProfileId, organization.Id, legalEntity.Id, countryCode, ct);
        var fieldSchema = await GetFieldSchemaAsync(countryCode, configurationProfileId, ct);

        using var workbook = new XLWorkbook(fileStream);
        var sheet = workbook.Worksheets.First();
        var headerRow = sheet.Row(1);
        var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var col = 1; col <= headerRow.LastCellUsed()?.Address.ColumnNumber; col++)
        {
            var name = headerRow.Cell(col).GetString().Trim();
            if (!string.IsNullOrWhiteSpace(name))
                headers[name] = col;
        }

        if (!headers.ContainsKey("EmployeeCode"))
            throw new InvalidOperationException("Import template must include EmployeeCode column.");

        var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<GlobalPayrollEmployeeImportPreviewRowDto>();
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= lastRow; r++)
        {
            var errors = new List<string>();
            var warnings = new List<string>();
            string? Get(string key) =>
                headers.TryGetValue(key, out var c) ? sheet.Cell(r, c).GetString().Trim() : null;

            if (sheet.Row(r).IsEmpty()) continue;

            var code = Get("EmployeeCode");
            Employee? emp = null;
            if (string.IsNullOrWhiteSpace(code))
            {
                errors.Add("EmployeeCode is required.");
            }
            else if (!seenCodes.Add(code))
            {
                errors.Add($"Duplicate EmployeeCode '{code}' in this file.");
            }
            else
            {
                emp = await AssignableEmployees()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(e => e.EmployeeCode == code, ct);
                if (emp is null)
                    errors.Add($"Employee '{code}' not found in this company.");
                else
                {
                    var exists = await QueryProfiles().AnyAsync(
                        p => p.EmployeeId == emp.Id
                             && p.LegalEntityId == legalEntity.Id
                             && p.EffectiveTo == null
                             && p.Status != "Superseded",
                        ct);
                    if (exists)
                        errors.Add(
                            $"Open payroll setup already exists for '{code}'. Use Revise — import will not overwrite.");
                }
            }

            var salaryText = Get("BaseSalary");
            decimal? salary = null;
            if (!decimal.TryParse(salaryText, out var parsedSalary) || parsedSalary < 0)
                errors.Add("BaseSalary must be a non-negative number.");
            else
                salary = parsedSalary;

            var currency = Get("CurrencyCode") ?? legalEntity.CurrencyCode;
            var frequency = Get("PayFrequency") ?? "Monthly";
            if (!PayFrequencies.Contains(frequency))
                errors.Add($"Unsupported pay frequency '{frequency}'.");

            Guid? structureId = null;
            var structureCode = Get("SalaryStructureCode");
            if (!string.IsNullOrWhiteSpace(structureCode))
            {
                var structure = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Code == structureCode, ct);
                if (structure is null)
                    errors.Add($"Salary structure '{structureCode}' not found.");
                else if (!string.Equals(structure.CountryCode, countryCode, StringComparison.OrdinalIgnoreCase))
                    errors.Add($"Salary structure '{structureCode}' country mismatch.");
                else
                    structureId = structure.PublicId;
            }
            else
            {
                errors.Add("SalaryStructureCode is required.");
            }

            DateOnly? effectiveFrom = null;
            var effectiveText = Get("EffectiveFrom");
            if (string.IsNullOrWhiteSpace(effectiveText)
                || !DateOnly.TryParse(effectiveText, out var eff))
                errors.Add("EffectiveFrom must be a valid date (yyyy-MM-dd).");
            else
                effectiveFrom = eff;

            var fieldValues = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in fieldSchema.Where(f =>
                         !f.Key.StartsWith("payment.", StringComparison.OrdinalIgnoreCase)))
            {
                fieldValues[field.Key] = Get(field.Key);
            }

            errors.AddRange(
                GlobalPayrollEmployeeFieldSchemaCatalog.ValidateFieldValues(fieldSchema, fieldValues));

            var paymentMethod = Get("PaymentMethod") ?? Get("payment.method");
            var bankName = Get("BankName") ?? Get("payment.bankName");
            var account = Get("AccountReference") ?? Get("payment.accountReference");
            var routing = Get("RoutingCode") ?? Get("payment.routingCode");
            var iban = Get("Iban") ?? Get("payment.iban");
            if (string.IsNullOrWhiteSpace(paymentMethod))
                errors.Add("PaymentMethod is required.");
            if (string.IsNullOrWhiteSpace(account) && string.IsNullOrWhiteSpace(iban))
                errors.Add("AccountReference or Iban is required.");

            string? paymentJson = null;
            if (errors.Count == 0)
            {
                paymentJson = GlobalPayrollPaymentDetailsSecurity.MergeAndSerialize(
                    null,
                    new SaveGlobalPayrollPaymentDetailsDto
                    {
                        PaymentMethod = paymentMethod,
                        BankName = bankName,
                        AccountReference = account,
                        RoutingCode = routing,
                        Iban = iban,
                        CurrencyCode = currency,
                        EffectiveFrom = effectiveFrom,
                        KeepExistingSensitive = false,
                    },
                    paymentProtector);
            }

            var statutory = GlobalPayrollEmployeeFieldSchemaCatalog
                .StatutoryFieldsForCountry(countryCode)
                .Select(s => new SaveGlobalPayrollStatutoryAssignmentDto
                {
                    RuleCode = s.RuleCode,
                    Eligible = s.DefaultEligible,
                    Enrolled = false,
                    Exempt = s.DefaultExempt,
                    EffectiveFrom = effectiveFrom,
                })
                .ToList();

            GlobalPayrollEmployeeImportRowValuesDto? values = null;
            if (errors.Count == 0)
            {
                values = new GlobalPayrollEmployeeImportRowValuesDto
                {
                    EmployeeCode = code,
                    BaseSalary = salary,
                    CurrencyCode = currency?.ToUpperInvariant(),
                    PayFrequency = frequency,
                    SalaryStructureCode = structureCode,
                    SalaryStructureId = structureId,
                    EffectiveFrom = effectiveFrom,
                    EmploymentType = Get("EmploymentType") ?? emp?.EmploymentType ?? "Permanent",
                    PayrollGroup = Get("PayrollGroup"),
                    FieldValues = fieldValues,
                    StatutoryAssignments = statutory,
                    PaymentDetailsJson = paymentJson,
                };
            }

            rows.Add(new GlobalPayrollEmployeeImportPreviewRowDto(
                r,
                code,
                errors.Count == 0 ? "Valid" : "Error",
                errors,
                warnings,
                values));
        }

        var batch = new GpEmployeePayrollImportBatch
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            OrganizationId = organization.Id,
            LegalEntityId = legalEntity.Id,
            ConfigurationProfileId = configProfile?.Id,
            CountryCode = countryCode.Trim().ToUpperInvariant(),
            FileName = string.IsNullOrWhiteSpace(fileName) ? "import.xlsx" : Path.GetFileName(fileName),
            Status = "Preview",
            TotalRows = rows.Count,
            ValidRows = rows.Count(r => r.Status == "Valid"),
            ErrorRows = rows.Count(r => r.Status == "Error"),
            ResultsJson = JsonSerializer.Serialize(rows, JsonOptions),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = scope.UserId,
        };
        db.GpEmployeePayrollImportBatches.Add(batch);
        await db.SaveChangesAsync(ct);
        return MapImportBatch(batch, rows, configProfile?.PublicId);
    }

    public async Task<GlobalPayrollEmployeeImportBatchDto> ConfirmImportAsync(
        ConfirmEmployeePayrollImportDto dto,
        CancellationToken ct)
    {
        var batch = await db.GpEmployeePayrollImportBatches
            .FirstOrDefaultAsync(b => b.PublicId == dto.BatchId && !b.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Import batch was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(batch.CompanyId, scope, "import batch");

        // Idempotent: re-confirming an already confirmed batch returns current history.
        if (string.Equals(batch.Status, "Confirmed", StringComparison.OrdinalIgnoreCase))
        {
            var existing = JsonSerializer.Deserialize<List<GlobalPayrollEmployeeImportPreviewRowDto>>(
                               batch.ResultsJson ?? "[]", JsonOptions)
                           ?? [];
            return MapImportBatch(batch, existing, await ResolveBatchProfilePublicIdAsync(batch, ct));
        }

        if (!string.Equals(batch.Status, "Preview", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only preview batches can be confirmed.");

        var rows = JsonSerializer.Deserialize<List<GlobalPayrollEmployeeImportPreviewRowDto>>(
                       batch.ResultsJson ?? "[]", JsonOptions)
                   ?? [];
        if (rows.Any(r => r.Status == "Error"))
            throw new InvalidOperationException(
                "Cannot confirm import while row-level errors remain. Download errors, fix, and re-preview.");

        if (batch.OrganizationId is null || batch.LegalEntityId is null)
            throw new InvalidOperationException("Import batch is missing organization/legal entity.");

        var organization = await GlobalPayrollTenantQuery.Organizations(db, scope)
            .FirstAsync(o => o.Id == batch.OrganizationId, ct);
        var legalEntity = await GlobalPayrollTenantQuery.LegalEntities(db, scope)
            .FirstAsync(e => e.Id == batch.LegalEntityId, ct);
        var configProfile = batch.ConfigurationProfileId is long cpid
            ? await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .Include(p => p.CountryPack)
                .Include(p => p.CountryPackVersion)
                .Include(p => p.LegalEntity)
                .FirstOrDefaultAsync(p => p.Id == cpid, ct)
            : null;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var imported = 0;
        var updatedRows = new List<GlobalPayrollEmployeeImportPreviewRowDto>();

        foreach (var row in rows)
        {
            if (!string.Equals(row.Status, "Valid", StringComparison.OrdinalIgnoreCase)
                || row.Values is null
                || string.IsNullOrWhiteSpace(row.EmployeeCode))
            {
                updatedRows.Add(row);
                continue;
            }

            var values = row.Values;
            var employee = await AssignableEmployees()
                .FirstOrDefaultAsync(e => e.EmployeeCode == row.EmployeeCode, ct);
            if (employee is null)
            {
                updatedRows.Add(row with
                {
                    Status = "Error",
                    Errors = ["Employee no longer found at confirm time."],
                });
                continue;
            }

            var openExists = await QueryProfiles().AnyAsync(
                p => p.EmployeeId == employee.Id
                     && p.LegalEntityId == legalEntity.Id
                     && p.EffectiveTo == null
                     && p.Status != "Superseded",
                ct);
            if (openExists)
            {
                updatedRows.Add(row with
                {
                    Status = "Skipped",
                    Warnings = row.Warnings.Append(
                        "Open assignment exists — not overwritten. Use Revise.").ToList(),
                });
                continue;
            }

            long? structureInternalId = null;
            if (values.SalaryStructureId is Guid structurePublicId)
            {
                structureInternalId = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                    .Where(s => s.PublicId == structurePublicId)
                    .Select(s => (long?)s.Id)
                    .FirstOrDefaultAsync(ct);
            }
            else if (!string.IsNullOrWhiteSpace(values.SalaryStructureCode))
            {
                structureInternalId = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                    .Where(s => s.Code == values.SalaryStructureCode)
                    .Select(s => (long?)s.Id)
                    .FirstOrDefaultAsync(ct);
            }

            var profile = new GpEmployeePayrollProfile
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                EmployeeId = employee.Id,
                EmployeePublicId = employee.PublicId,
                EmployeeCode = employee.EmployeeCode,
                OrganizationId = organization.Id,
                LegalEntityId = legalEntity.Id,
                CountryCode = batch.CountryCode,
                CurrencyCode = (values.CurrencyCode ?? legalEntity.CurrencyCode).ToUpperInvariant(),
                PayFrequency = values.PayFrequency ?? "Monthly",
                PayrollGroup = values.PayrollGroup,
                SalaryStructureId = structureInternalId,
                BaseSalary = values.BaseSalary ?? 0,
                ConfigurationProfileId = configProfile?.Id,
                ConfigurationProfileVersionLabel = configProfile?.VersionLabel,
                ProfileEffectiveFrom = values.EffectiveFrom,
                ProfileEffectiveTo = null,
                FieldValuesJson = values.FieldValues.Count == 0
                    ? null
                    : JsonSerializer.Serialize(values.FieldValues, JsonOptions),
                StatutoryAssignmentsJson = values.StatutoryAssignments.Count == 0
                    ? null
                    : JsonSerializer.Serialize(values.StatutoryAssignments, JsonOptions),
                PaymentDetailsJson = values.PaymentDetailsJson,
                EmploymentType = values.EmploymentType ?? employee.EmploymentType,
                EffectiveFrom = values.EffectiveFrom,
                Status = "Active",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };

            db.GpEmployeePayrollProfiles.Add(profile);
            await db.SaveChangesAsync(ct);
            await RefreshReadinessAsync(profile, configProfile,
                structureInternalId is long sid
                    ? await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                        .FirstOrDefaultAsync(s => s.Id == sid, ct)
                    : null,
                ct);
            await WriteActivityAsync(profile.Id, "Imported",
                $"Imported from batch {batch.PublicId} with validated salary/fields/payment.", ct);
            imported++;

            // Strip encrypted payment blob from history row after successful apply
            // (setup already holds ciphertext; batch history must not retain secrets unnecessarily).
            var scrubbedValues = new GlobalPayrollEmployeeImportRowValuesDto
            {
                EmployeeCode = values.EmployeeCode,
                BaseSalary = values.BaseSalary,
                CurrencyCode = values.CurrencyCode,
                PayFrequency = values.PayFrequency,
                SalaryStructureCode = values.SalaryStructureCode,
                SalaryStructureId = values.SalaryStructureId,
                EffectiveFrom = values.EffectiveFrom,
                EmploymentType = values.EmploymentType,
                PayrollGroup = values.PayrollGroup,
                FieldValues = values.FieldValues,
                StatutoryAssignments = values.StatutoryAssignments,
                PaymentDetailsJson = null,
            };
            updatedRows.Add(row with
            {
                Status = "Imported",
                Values = scrubbedValues,
                CreatedSetupId = profile.PublicId,
            });
        }

        batch.Status = "Confirmed";
        batch.ImportedRows = imported;
        batch.ValidRows = updatedRows.Count(r => r.Status is "Valid" or "Imported");
        batch.ErrorRows = updatedRows.Count(r => r.Status == "Error");
        batch.ResultsJson = JsonSerializer.Serialize(updatedRows, JsonOptions);
        batch.ConfirmedDate = DateTime.UtcNow;
        batch.ConfirmedBy = scope.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapImportBatch(batch, updatedRows, configProfile?.PublicId);
    }

    public async Task<IReadOnlyList<GlobalPayrollEmployeeImportBatchDto>> ListImportHistoryAsync(
        CancellationToken ct)
    {
        var batchesQuery = db.GpEmployeePayrollImportBatches.AsNoTracking()
            .Where(b => b.CompanyId == scope.CompanyId && !b.IsDeleted);
        if (!currentUser.IsSystemAdmin)
        {
            var sessionLe = LegalEntityScope.SessionLegalEntityFilter(currentUser);
            batchesQuery = sessionLe is long leId
                ? batchesQuery.Where(b => b.LegalEntityId == null || b.LegalEntityId == leId)
                : batchesQuery.Where(_ => false);
        }
        var batches = await batchesQuery
            .OrderByDescending(b => b.CreatedDate)
            .Take(50)
            .ToListAsync(ct);

        var profileIds = batches
            .Where(b => b.ConfigurationProfileId is not null)
            .Select(b => b.ConfigurationProfileId!.Value)
            .Distinct()
            .ToList();
        var profileMap = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .AsNoTracking()
            .Where(p => profileIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.PublicId, ct);

        return batches.Select(b =>
        {
            var rows = JsonSerializer.Deserialize<List<GlobalPayrollEmployeeImportPreviewRowDto>>(
                           b.ResultsJson ?? "[]", JsonOptions)
                       ?? [];
            Guid? profilePublicId = b.ConfigurationProfileId is long id && profileMap.TryGetValue(id, out var pid)
                ? pid
                : null;
            return MapImportBatch(b, rows, profilePublicId);
        }).ToList();
    }

    public async Task<byte[]> DownloadImportErrorsAsync(Guid batchId, CancellationToken ct)
    {
        var batch = await db.GpEmployeePayrollImportBatches.AsNoTracking()
            .FirstOrDefaultAsync(b => b.PublicId == batchId && !b.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Import batch was not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(batch.CompanyId, scope, "import batch");

        var rows = (JsonSerializer.Deserialize<List<GlobalPayrollEmployeeImportPreviewRowDto>>(
                        batch.ResultsJson ?? "[]", JsonOptions) ?? [])
            .Where(r => r.Status == "Error")
            .ToList();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Errors");
        sheet.Cell(1, 1).Value = "RowNumber";
        sheet.Cell(1, 2).Value = "EmployeeCode";
        sheet.Cell(1, 3).Value = "Errors";
        var i = 2;
        foreach (var row in rows)
        {
            sheet.Cell(i, 1).Value = row.RowNumber;
            sheet.Cell(i, 2).Value = row.EmployeeCode;
            sheet.Cell(i, 3).Value = string.Join("; ", row.Errors);
            i++;
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    IQueryable<GpEmployeePayrollProfile> QueryProfiles() =>
        GlobalPayrollTenantQuery.ForSessionLegalEntity(
            GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope),
            currentUser,
            p => p.LegalEntityId);

    async Task<GpEmployeePayrollProfile> LoadProfileAsync(Guid id, CancellationToken ct)
    {
        var profile = await QueryProfiles()
            .Include(p => p.Organization)
            .Include(p => p.LegalEntity)
            .Include(p => p.ConfigurationProfile)!
                .ThenInclude(c => c!.CountryPack)
            .Include(p => p.ConfigurationProfile)!
                .ThenInclude(c => c!.CountryPackVersion)
            .Include(p => p.ConfigurationProfile)!
                .ThenInclude(c => c!.ConfigurationTemplate)
            .Include(p => p.ConfigurationProfile)!
                .ThenInclude(c => c!.ConfigurationTemplateVersion)
            .Include(p => p.ComponentOverrides.Where(o => !o.IsDeleted))
            .Include(p => p.Activities)
            .FirstOrDefaultAsync(p => p.PublicId == id, ct)
            ?? throw new KeyNotFoundException("Employee payroll setup not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "employee payroll setup");
        LegalEntityScope.EnsureAuthorized(currentUser, profile.CompanyId, profile.LegalEntityId);
        return profile;
    }

    async Task<(GpOrganization Organization, GpLegalEntity LegalEntity)> ResolveOrgAndLeAsync(
        Guid organizationId,
        Guid legalEntityId,
        CancellationToken ct)
    {
        var organization = await GlobalPayrollTenantQuery.Organizations(db, scope)
            .FirstOrDefaultAsync(o => o.PublicId == organizationId, ct)
            ?? throw new KeyNotFoundException("Organization not found.");
        var legalEntity = await GlobalPayrollTenantQuery.RequireLegalEntityAsync(
            db, scope, currentUser, legalEntityId, ct);

        if (legalEntity.OrganizationId != organization.Id)
            throw new InvalidOperationException("Legal entity does not belong to the selected organization.");

        return (organization, legalEntity);
    }

    async Task<Employee> ResolveEmployeeAsync(Guid employeePublicId, CancellationToken ct)
    {
        if (employeePublicId == Guid.Empty)
            throw new InvalidOperationException("Employee is required.");

        IQueryable<Employee> query;
        if (currentUser.IsSystemAdmin)
        {
            query = AssignableEmployees();
        }
        else
        {
            query = GlobalPayrollTenantQuery.Employees(db, scope);
            query = SessionEmployeeQuery.ForSession(query, db, currentUser, scope.CompanyId);
        }

        var employee = await query
            .FirstOrDefaultAsync(e => e.PublicId == employeePublicId, ct)
            ?? throw new KeyNotFoundException(
                "Employee not found in this company / legal entity. Cross-entity assignment is not allowed.");

        if (!currentUser.IsSystemAdmin)
            await SessionEmployeeQuery.EnsureEmployeeInSessionAsync(
                db, currentUser, scope.CompanyId, employee.Id, ct);

        return employee;
    }

    async Task<GpPayrollConfigurationProfile?> ResolvePublishedConfigurationProfileAsync(
        Guid? configurationProfilePublicId,
        long organizationId,
        long legalEntityId,
        string countryCode,
        CancellationToken ct,
        bool organizationIsInternalId = true,
        bool legalEntityIsInternalId = true)
    {
        _ = organizationIsInternalId;
        _ = legalEntityIsInternalId;
        if (configurationProfilePublicId is null || configurationProfilePublicId == Guid.Empty)
            return null;

        var profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .Include(p => p.CountryPack)
            .Include(p => p.CountryPackVersion)
            .Include(p => p.ConfigurationTemplate)
            .Include(p => p.ConfigurationTemplateVersion)
            .Include(p => p.LegalEntity)
            .FirstOrDefaultAsync(p => p.PublicId == configurationProfilePublicId, ct)
            ?? throw new KeyNotFoundException("Configuration profile was not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(profile.CompanyId, scope, "configuration profile");

        if (profile.OrganizationId != organizationId || profile.LegalEntityId != legalEntityId)
            throw new InvalidOperationException(
                "Configuration Profile must belong to the same Organization and Legal Entity as the employee assignment.");

        if (!string.Equals(profile.Status, "Published", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(profile.Status, "Active", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "Only Published configuration profiles can be assigned. Draft profiles are not allowed.");

        var packCountry = profile.CountryPack?.CountryCode ?? profile.LegalEntity.CountryCode;
        if (!string.Equals(packCountry, countryCode.Trim(), StringComparison.OrdinalIgnoreCase)
            && !string.Equals(profile.LegalEntity.CountryCode, countryCode.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Configuration Profile country '{packCountry}' is incompatible with employee/setup country '{countryCode}'.");

        return profile;
    }

    async Task<GpSalaryStructure?> ResolveSalaryStructureAsync(
        Guid? salaryStructurePublicId,
        string countryCode,
        string currencyCode,
        GpPayrollConfigurationProfile? configProfile,
        CancellationToken ct)
    {
        _ = currencyCode;
        if (salaryStructurePublicId is null || salaryStructurePublicId == Guid.Empty)
            return null;

        var structure = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
            .FirstOrDefaultAsync(s => s.PublicId == salaryStructurePublicId, ct)
            ?? throw new KeyNotFoundException("Salary structure was not found.");

        if (!string.Equals(structure.CountryCode, countryCode.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Salary structure country '{structure.CountryCode}' does not match setup country '{countryCode}'.");

        if (!string.Equals(structure.Status, "Published", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(structure.Status, "Active", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Salary structure must be Published or Active.");

        if (configProfile is not null)
        {
            var profileCountry = configProfile.CountryPack?.CountryCode
                ?? configProfile.LegalEntity?.CountryCode;
            if (!string.IsNullOrWhiteSpace(profileCountry)
                && !string.Equals(structure.CountryCode, profileCountry, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(
                    "Salary structure is not compatible with the selected Configuration Profile country.");
        }

        return structure;
    }

    static void ValidateCommon(string payFrequency, string currencyCode, string countryCode, decimal baseSalary)
    {
        if (string.IsNullOrWhiteSpace(countryCode) || countryCode.Trim().Length != 2)
            throw new InvalidOperationException("CountryCode must be a 2-letter ISO code.");
        if (string.IsNullOrWhiteSpace(currencyCode) || currencyCode.Trim().Length != 3)
            throw new InvalidOperationException("CurrencyCode must be a 3-letter ISO code.");
        if (!PayFrequencies.Contains(payFrequency.Trim()))
            throw new InvalidOperationException($"Unsupported pay frequency '{payFrequency}'.");
        if (baseSalary < 0)
            throw new InvalidOperationException("BaseSalary cannot be negative.");
    }

    static void ValidateCategoryStructureAssignment(
        GpSalaryStructure? salaryStructure,
        string? employeeCategory,
        bool allowOverride,
        string? overrideReason)
    {
        if (salaryStructure is null)
            return;

        var cats = GlobalPayrollEmployeeCategoryCatalog.Deserialize(
            salaryStructure.EligibleEmployeeCategoriesJson, salaryStructure.EmployeeCategory);
        if (cats.Count == 0)
            return; // legacy unmapped — readiness warning only

        if (GlobalPayrollEmployeeCategoryCatalog.IsStructureEligibleForCategory(
                cats, employeeCategory, out var reason))
            return;

        if (!allowOverride)
            throw new InvalidOperationException(reason + " Enable authorized override with a reason to continue.");

        if (string.IsNullOrWhiteSpace(overrideReason) || overrideReason.Trim().Length < 5)
            throw new InvalidOperationException(
                "Authorized category/structure override requires a reason (min 5 characters).");
    }

    static bool HasCategoryMappingWarning(
        GpEmployeePayrollProfile profile,
        IReadOnlyDictionary<long, GpSalaryStructure> structures)
    {
        if (profile.SalaryStructureId is not long sid || !structures.TryGetValue(sid, out var st))
            return string.IsNullOrWhiteSpace(profile.EmployeeCategory);

        var cats = GlobalPayrollEmployeeCategoryCatalog.Deserialize(
            st.EligibleEmployeeCategoriesJson, st.EmployeeCategory);
        if (cats.Count == 0)
            return true;
        if (string.IsNullOrWhiteSpace(profile.EmployeeCategory))
            return true;
        return !GlobalPayrollEmployeeCategoryCatalog.IsStructureEligibleForCategory(
            cats, profile.EmployeeCategory, out _)
            && string.IsNullOrWhiteSpace(profile.CategoryStructureOverrideReason);
    }

    static GlobalPayrollPayrollReadinessDto AppendReadinessWarning(
        GlobalPayrollPayrollReadinessDto readiness,
        string code,
        string message)
    {
        var issues = readiness.Issues.ToList();
        issues.Add(new GlobalPayrollReadinessIssueDto(code, "Warning", message, "salary"));
        var warnings = readiness.Warnings.Append(message).Distinct().ToList();
        return new GlobalPayrollPayrollReadinessDto(readiness.Status, issues, warnings, readiness.Blockers);
    }

    async Task WriteCategoryOverrideActivityIfNeededAsync(
        GpEmployeePayrollProfile profile,
        SaveGlobalPayrollEmployeePayrollSetupDto dto,
        GpSalaryStructure? salaryStructure,
        CancellationToken ct)
    {
        if (!dto.AllowCategoryStructureOverride
            || string.IsNullOrWhiteSpace(dto.CategoryStructureOverrideReason)
            || salaryStructure is null)
            return;

        await WriteActivityAsync(
            profile.Id,
            "CategoryStructureOverride",
            $"Override: category '{profile.EmployeeCategory}' → structure '{salaryStructure.Code}'. "
            + $"Reason: {dto.CategoryStructureOverrideReason.Trim()}",
            ct);
    }

    void ApplyFields(
        GpEmployeePayrollProfile profile,
        SaveGlobalPayrollEmployeePayrollSetupDto dto,
        GpOrganization organization,
        GpLegalEntity legalEntity,
        Employee employee,
        GpPayrollConfigurationProfile? configProfile,
        GpSalaryStructure? salaryStructure)
    {
        profile.EmployeeId = employee.Id;
        profile.EmployeePublicId = employee.PublicId;
        profile.EmployeeCode = employee.EmployeeCode;
        profile.OrganizationId = organization.Id;
        profile.LegalEntityId = legalEntity.Id;
        profile.CountryCode = dto.CountryCode.Trim().ToUpperInvariant();
        profile.Jurisdiction = string.IsNullOrWhiteSpace(dto.Jurisdiction) ? null : dto.Jurisdiction.Trim();
        profile.CurrencyCode = dto.CurrencyCode.Trim().ToUpperInvariant();
        profile.PayrollGroup = string.IsNullOrWhiteSpace(dto.PayrollGroup) ? null : dto.PayrollGroup.Trim();
        profile.PayFrequency = dto.PayFrequency.Trim();
        profile.SalaryStructureId = salaryStructure?.Id;
        profile.BaseSalary = dto.BaseSalary;
        profile.SalaryRevisionReason = string.IsNullOrWhiteSpace(dto.SalaryRevisionReason)
            ? profile.SalaryRevisionReason
            : dto.SalaryRevisionReason.Trim();
        profile.ConfigurationProfileId = configProfile?.Id;
        profile.ConfigurationProfileVersionLabel = configProfile?.VersionLabel;
        profile.ProfileEffectiveFrom = dto.ProfileEffectiveFrom ?? dto.EffectiveFrom;
        profile.ProfileEffectiveTo = dto.ProfileEffectiveTo ?? dto.EffectiveTo;
        profile.TaxProfileJson = NormalizeJson(dto.TaxProfileJson, "TaxProfileJson");
        profile.FieldValuesJson = NormalizeJson(dto.FieldValuesJson, "FieldValuesJson");
        profile.StatutoryAssignmentsJson = dto.StatutoryAssignments is { Count: > 0 }
            ? JsonSerializer.Serialize(dto.StatutoryAssignments, JsonOptions)
            : profile.StatutoryAssignmentsJson;
        profile.PaymentDetailsJson = GlobalPayrollPaymentDetailsSecurity.MergeAndSerialize(
            profile.PaymentDetailsJson, dto.PaymentDetails, paymentProtector);
        profile.EmploymentType = string.IsNullOrWhiteSpace(dto.EmploymentType)
            ? employee.EmploymentType
            : dto.EmploymentType.Trim();
        profile.EmployeeCategory = GlobalPayrollEmployeeCategoryCatalog.Normalize(dto.EmployeeCategory);
        profile.CategoryStructureOverrideReason = dto.AllowCategoryStructureOverride
            && !string.IsNullOrWhiteSpace(dto.CategoryStructureOverrideReason)
            ? dto.CategoryStructureOverrideReason.Trim()
            : null;
        profile.EffectiveFrom = dto.EffectiveFrom;
        profile.EffectiveTo = dto.EffectiveTo;
        profile.Status = string.IsNullOrWhiteSpace(dto.Status) ? "Draft" : dto.Status.Trim();
    }

    async Task RefreshReadinessAsync(
        GpEmployeePayrollProfile profile,
        GpPayrollConfigurationProfile? configProfile,
        GpSalaryStructure? salaryStructure,
        CancellationToken ct)
    {
        var schema = ResolveFieldSchema(configProfile, profile.CountryCode);
        var fieldValues = GlobalPayrollEmployeePayrollReadiness.ParseFieldValues(profile.FieldValuesJson);
        // Merge payment-* convenience from payment JSON into field validation context
        var payment = GlobalPayrollPaymentDetailsSecurity.ToPublicDto(profile.PaymentDetailsJson);
        if (payment?.PaymentMethod is not null) fieldValues["payment.method"] = payment.PaymentMethod;
        if (payment?.BankName is not null) fieldValues["payment.bankName"] = payment.BankName;
        if (payment?.HasSensitiveValues == true) fieldValues["payment.accountReference"] = "set";

        var statutory = DeserializeStatutory(profile.StatutoryAssignmentsJson);
        var compatible = salaryStructure is null
            || string.Equals(salaryStructure.CountryCode, profile.CountryCode, StringComparison.OrdinalIgnoreCase);
        var published = configProfile is not null
            && (string.Equals(configProfile.Status, "Published", StringComparison.OrdinalIgnoreCase)
                || string.Equals(configProfile.Status, "Active", StringComparison.OrdinalIgnoreCase));

        var readiness = GlobalPayrollEmployeePayrollReadiness.Evaluate(
            profile, configProfile, published, compatible, fieldValues, schema, statutory, payment);

        if (salaryStructure is not null)
        {
            var cats = GlobalPayrollEmployeeCategoryCatalog.Deserialize(
                salaryStructure.EligibleEmployeeCategoriesJson, salaryStructure.EmployeeCategory);
            if (cats.Count == 0)
            {
                readiness = AppendReadinessWarning(
                    readiness,
                    "STRUCTURE_CATEGORY_UNMAPPED",
                    "Salary structure has no eligible employee categories mapped.");
            }
            else if (string.IsNullOrWhiteSpace(profile.EmployeeCategory))
            {
                readiness = AppendReadinessWarning(
                    readiness,
                    "EMPLOYEE_CATEGORY_MISSING",
                    "Employee category is not set; structure eligibility cannot be verified.");
            }
            else if (!GlobalPayrollEmployeeCategoryCatalog.IsStructureEligibleForCategory(
                         cats, profile.EmployeeCategory, out var mismatchReason)
                     && string.IsNullOrWhiteSpace(profile.CategoryStructureOverrideReason))
            {
                readiness = AppendReadinessWarning(
                    readiness,
                    "STRUCTURE_CATEGORY_MISMATCH",
                    mismatchReason);
            }
        }

        profile.ReadinessStatus = readiness.Status;
        profile.ReadinessDetailsJson = JsonSerializer.Serialize(readiness, JsonOptions);
        await Task.CompletedTask;
    }

    async Task ReplaceOverridesAsync(
        GpEmployeePayrollProfile profile,
        List<SaveEmployeePayrollComponentOverrideDto> overrides,
        CancellationToken ct)
    {
        var existing = await GlobalPayrollTenantQuery.EmployeePayrollComponentOverrides(db, scope)
            .Where(o => o.ProfileId == profile.Id)
            .ToListAsync(ct);

        foreach (var row in existing)
        {
            row.IsDeleted = true;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = scope.UserId;
        }

        foreach (var item in overrides ?? [])
        {
            if (string.IsNullOrWhiteSpace(item.ComponentCode))
                continue;
            if (!OverrideTypes.Contains(item.OverrideType))
                throw new InvalidOperationException($"Unsupported override type '{item.OverrideType}'.");

            db.GpEmployeePayrollComponentOverrides.Add(new GpEmployeePayrollComponentOverride
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                ProfileId = profile.Id,
                ComponentCode = item.ComponentCode.Trim().ToUpperInvariant(),
                ComponentName = string.IsNullOrWhiteSpace(item.ComponentName) ? null : item.ComponentName.Trim(),
                OverrideType = item.OverrideType.Trim(),
                OverrideValue = item.OverrideValue,
                FormulaExpression = string.IsNullOrWhiteSpace(item.FormulaExpression)
                    ? null
                    : item.FormulaExpression.Trim(),
                Notes = string.IsNullOrWhiteSpace(item.Notes) ? null : item.Notes.Trim(),
                EffectiveFrom = item.EffectiveFrom ?? profile.EffectiveFrom,
                EffectiveTo = item.EffectiveTo ?? profile.EffectiveTo,
                Status = string.IsNullOrWhiteSpace(item.Status) ? "Active" : item.Status.Trim(),
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            });
        }
    }

    async Task WriteActivityAsync(long profileId, string action, string summary, CancellationToken ct)
    {
        db.GpEmployeePayrollProfileActivities.Add(new GpEmployeePayrollProfileActivity
        {
            PublicId = Guid.NewGuid(),
            CompanyId = scope.CompanyId,
            ProfileId = profileId,
            Action = action,
            Summary = summary.Length > 500 ? summary[..500] : summary,
            ActorUserId = scope.UserId,
            CreatedDate = DateTime.UtcNow,
        });
        await Task.CompletedTask;
    }

    static List<string> BuildEmployeeEligibilityWarnings(
        Employee employee,
        string legalEntityCountry,
        string profileCountry)
    {
        var warnings = new List<string>();
        if (!string.Equals(employee.EmploymentStatus, "Active", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(employee.EmploymentStatus, "Confirmed", StringComparison.OrdinalIgnoreCase))
            warnings.Add($"Employee status is '{employee.EmploymentStatus}'.");

        if (employee.TerminationDate is DateOnly term && term <= DateOnly.FromDateTime(DateTime.UtcNow))
            warnings.Add("Employee has a termination date on or before today.");

        if (!string.Equals(legalEntityCountry, profileCountry, StringComparison.OrdinalIgnoreCase))
            warnings.Add(
                $"Profile country '{profileCountry}' differs from legal entity country '{legalEntityCountry}'.");

        return warnings;
    }

    async Task<GlobalPayrollEmployeePayrollSetupDetailDto> MapDetailAsync(
        GpEmployeePayrollProfile profile,
        CancellationToken ct)
    {
        var employee = await GlobalPayrollTenantQuery.GroupEmployees(db, scope)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == profile.EmployeeId, ct);

        GpSalaryStructure? structure = null;
        if (profile.SalaryStructureId is long sid)
        {
            structure = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == sid, ct);
        }

        var configProfile = profile.ConfigurationProfile;
        var schema = ResolveFieldSchema(configProfile, profile.CountryCode);
        var fieldValues = GlobalPayrollEmployeePayrollReadiness.ParseFieldValues(profile.FieldValuesJson);
        var payment = GlobalPayrollPaymentDetailsSecurity.ToPublicDto(profile.PaymentDetailsJson);
        if (payment?.PaymentMethod is not null) fieldValues["payment.method"] = payment.PaymentMethod;
        if (payment?.BankName is not null) fieldValues["payment.bankName"] = payment.BankName;
        if (payment?.HasSensitiveValues == true) fieldValues["payment.accountReference"] = "set";

        var statutory = DeserializeStatutory(profile.StatutoryAssignmentsJson);
        var published = configProfile is not null
            && (string.Equals(configProfile.Status, "Published", StringComparison.OrdinalIgnoreCase)
                || string.Equals(configProfile.Status, "Active", StringComparison.OrdinalIgnoreCase));
        var compatible = structure is null
            || string.Equals(structure.CountryCode, profile.CountryCode, StringComparison.OrdinalIgnoreCase);

        var readiness = GlobalPayrollEmployeePayrollReadiness.Evaluate(
            profile, configProfile, published, compatible, fieldValues, schema, statutory, payment);

        GlobalPayrollResolvedProfileBindingsDto? resolved = null;
        if (configProfile is not null && published)
            resolved = await BuildResolvedBindingsAsync(configProfile, ct);

        var activities = profile.Activities
            .OrderByDescending(a => a.CreatedDate)
            .Take(50)
            .Select(a => new GlobalPayrollEmployeePayrollSetupActivityDto(
                a.PublicId, a.Action, a.Summary, a.CreatedDate, a.ActorUserId))
            .ToList();

        var overrides = profile.ComponentOverrides
            .Where(o => !o.IsDeleted)
            .OrderBy(o => o.ComponentCode)
            .Select(o => new GlobalPayrollEmployeePayrollComponentOverrideDto(
                o.PublicId,
                o.ComponentCode,
                o.ComponentName,
                o.OverrideType,
                o.OverrideValue,
                o.FormulaExpression,
                o.Notes,
                o.EffectiveFrom,
                o.EffectiveTo,
                o.Status))
            .ToList();

        var warnings = readiness.Warnings.Concat(readiness.Blockers).Distinct().ToList();

        return new GlobalPayrollEmployeePayrollSetupDetailDto(
            profile.PublicId,
            profile.EmployeePublicId,
            profile.EmployeeCode,
            employee is null ? profile.EmployeeCode : $"{employee.FirstName} {employee.LastName}".Trim(),
            profile.Organization.PublicId,
            profile.Organization.Name,
            profile.LegalEntity.PublicId,
            profile.LegalEntity.Name,
            profile.CountryCode,
            profile.Jurisdiction,
            profile.CurrencyCode,
            profile.PayrollGroup,
            profile.PayFrequency,
            structure?.PublicId,
            structure?.Code,
            structure?.Name,
            profile.BaseSalary,
            profile.SalaryRevisionReason,
            profile.TaxProfileJson,
            profile.FieldValuesJson,
            statutory,
            payment,
            profile.EmploymentType,
            profile.EmployeeCategory,
            profile.CategoryStructureOverrideReason,
            profile.EffectiveFrom,
            profile.EffectiveTo,
            profile.Status,
            configProfile?.PublicId,
            configProfile?.PublicId,
            profile.ConfigurationProfileVersionLabel,
            profile.ProfileEffectiveFrom,
            profile.ProfileEffectiveTo,
            readiness.Status,
            readiness,
            resolved,
            schema,
            profile.CreatedDate,
            profile.ModifiedDate ?? profile.CreatedDate,
            overrides,
            activities,
            warnings);
    }

    async Task<GlobalPayrollResolvedProfileBindingsDto> BuildResolvedBindingsAsync(
        GpPayrollConfigurationProfile profile,
        CancellationToken ct)
    {
        // Reload with template collections when missing
        if (profile.ConfigurationTemplateVersion?.Components is null
            || profile.CountryPack is null)
        {
            profile = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                .AsNoTracking()
                .Include(p => p.CountryPack)
                .Include(p => p.CountryPackVersion)
                .Include(p => p.ConfigurationTemplate)
                .Include(p => p.ConfigurationTemplateVersion)!
                    .ThenInclude(v => v!.Components)
                .Include(p => p.ConfigurationTemplateVersion)!
                    .ThenInclude(v => v!.FormulaMappings)
                .Include(p => p.ConfigurationTemplateVersion)!
                    .ThenInclude(v => v!.PolicyMappings)
                .Include(p => p.ConfigurationTemplateVersion)!
                    .ThenInclude(v => v!.SalaryStructures)
                .Include(p => p.LegalEntity)
                .FirstAsync(p => p.Id == profile.Id, ct);
        }

        var version = profile.ConfigurationTemplateVersion;
        var componentCodes = version?.Components?
            .Where(c => !c.IsDeleted)
            .Select(c => c.ComponentCode)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];
        var formulaCodes = version?.FormulaMappings?
            .Where(f => !f.IsDeleted)
            .Select(f => f.FormulaName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList() ?? [];

        Guid? policyPublicId = null;
        string? policyCode = null;
        string? policyVersionLabel = null;
        string? policyJson = null;
        var policyMap = version?.PolicyMappings?.FirstOrDefault(p => !p.IsDeleted);
        if (policyMap is not null && !string.IsNullOrWhiteSpace(policyMap.PolicyKey))
        {
            var policy = await GlobalPayrollTenantQuery.PayrollPolicies(db, scope)
                .AsNoTracking()
                .Include(p => p.CurrentVersion)
                .FirstOrDefaultAsync(p => p.Code == policyMap.PolicyKey
                    && p.CountryCode == profile.CountryPack.CountryCode, ct);
            if (policy is not null)
            {
                policyPublicId = policy.PublicId;
                policyCode = policy.Code;
                policyVersionLabel = policy.CurrentVersion?.VersionLabel;
                policyJson = policy.CurrentVersion?.PolicyJson;
            }
        }

        var structurePublicIds = new List<Guid>();
        if (version?.SalaryStructures is not null)
        {
            var codes = version.SalaryStructures.Where(s => !s.IsDeleted).Select(s => s.StructureCode).ToList();
            if (codes.Count > 0)
            {
                structurePublicIds = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                    .AsNoTracking()
                    .Where(s => codes.Contains(s.Code)
                        && s.CountryCode == profile.CountryPack.CountryCode)
                    .Select(s => s.PublicId)
                    .ToListAsync(ct);
            }
        }

        if (structurePublicIds.Count == 0)
        {
            structurePublicIds = await GlobalPayrollTenantQuery.SalaryStructures(db, scope)
                .AsNoTracking()
                .Where(s => s.CountryCode == profile.CountryPack.CountryCode
                    && (s.Status == "Published" || s.Status == "Active"))
                .Select(s => s.PublicId)
                .Take(50)
                .ToListAsync(ct);
        }

        var statutoryCodes = await GlobalPayrollTenantQuery.StatutoryRules(db, scope)
            .AsNoTracking()
            .Where(r => r.CountryCode == profile.CountryPack.CountryCode
                && (r.Status == "Published" || r.Status == "Active"))
            .Select(r => r.Code)
            .Take(100)
            .ToListAsync(ct);

        return new GlobalPayrollResolvedProfileBindingsDto(
            profile.PublicId,
            profile.VersionLabel,
            profile.CountryPack.PublicId,
            profile.CountryPack.Name,
            profile.CountryPack.CountryCode,
            profile.CountryPackVersion.PublicId,
            profile.CountryPackVersion.VersionLabel,
            profile.ConfigurationTemplate.PublicId,
            profile.ConfigurationTemplate.Name,
            profile.ConfigurationTemplateVersion.PublicId,
            profile.ConfigurationTemplateVersion.VersionLabel,
            profile.CurrencyCode,
            policyPublicId,
            policyCode,
            policyVersionLabel,
            policyJson,
            structurePublicIds,
            componentCodes,
            formulaCodes,
            statutoryCodes,
            PayslipTemplateNote: "Payslip template resolved from published profile / country pack bindings.",
            CalculationSettingsNote: "Calculation settings and cycle/cutoff come from the bound payroll policy version.");
    }

    static List<GlobalPayrollStatutoryAssignmentDto> DeserializeStatutory(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<GlobalPayrollStatutoryAssignmentDto>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    static IReadOnlyList<GlobalPayrollEmployeeFieldDefinitionDto> ResolveFieldSchema(
        GpPayrollConfigurationProfile? configProfile,
        string countryCode)
    {
        if (configProfile?.CountryPackVersion is not null)
        {
            return GlobalPayrollEmployeeFieldSchemaCatalog.ParseOrDefault(
                configProfile.CountryPackVersion.EmployeeFieldSchemaJson,
                configProfile.CountryPack?.CountryCode ?? countryCode);
        }

        return GlobalPayrollEmployeeFieldSchemaCatalog.ForCountry(countryCode);
    }

    async Task<Guid?> ResolveBatchProfilePublicIdAsync(
        GpEmployeePayrollImportBatch batch,
        CancellationToken ct)
    {
        if (batch.ConfigurationProfileId is not long id) return null;
        return await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
            .AsNoTracking()
            .Where(p => p.Id == id)
            .Select(p => (Guid?)p.PublicId)
            .FirstOrDefaultAsync(ct);
    }

    static GlobalPayrollEmployeeImportBatchDto MapImportBatch(
        GpEmployeePayrollImportBatch batch,
        IReadOnlyList<GlobalPayrollEmployeeImportPreviewRowDto> rows,
        Guid? configurationProfilePublicId = null)
    {
        // Never return payment ciphertext (or any Values blob) to API clients.
        var scrubbed = rows.Select(r => r with
        {
            Values = r.Values is null
                ? null
                : new GlobalPayrollEmployeeImportRowValuesDto
                {
                    EmployeeCode = r.Values.EmployeeCode,
                    BaseSalary = r.Values.BaseSalary,
                    CurrencyCode = r.Values.CurrencyCode,
                    PayFrequency = r.Values.PayFrequency,
                    SalaryStructureCode = r.Values.SalaryStructureCode,
                    SalaryStructureId = r.Values.SalaryStructureId,
                    EffectiveFrom = r.Values.EffectiveFrom,
                    EmploymentType = r.Values.EmploymentType,
                    PayrollGroup = r.Values.PayrollGroup,
                    FieldValues = r.Values.FieldValues,
                    StatutoryAssignments = r.Values.StatutoryAssignments,
                    PaymentDetailsJson = null,
                },
        }).ToList();

        return new(
            batch.PublicId,
            batch.FileName,
            batch.CountryCode,
            configurationProfilePublicId,
            batch.Status,
            batch.TotalRows,
            batch.ValidRows,
            batch.ErrorRows,
            batch.ImportedRows,
            batch.CreatedDate,
            batch.ConfirmedDate,
            scrubbed);
    }

    static string? NormalizeJson(string? json, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc.RootElement);
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"{fieldName} must be valid JSON.");
        }
    }
}
