using System.Globalization;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Payroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

public sealed class PayrollCalculationCoordinator(HrmsDbContext db, IFieldProtector protector)
{
    public async Task<PayLineResult> CalculateEmployeeAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken cancellationToken) =>
        await CalculateEmployeeAsync(companyId, employeeId, periodStart, periodEnd, attendanceOverride: null, cancellationToken);

    /// <summary>
    /// Same as monthly payroll calculation. Optional attendance override is used by F&amp;F (Phase 6C)
    /// so partial-period calcs never silently fall back to a full 30/30 default.
    /// Monthly <see cref="PeoplePayrollService"/> continues to call the 4-arg overload (no override).
    /// </summary>
    public async Task<PayLineResult> CalculateEmployeeAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        DateOnly periodEnd,
        AttendanceInput? attendanceOverride,
        CancellationToken cancellationToken)
    {
        var pack = await LoadAsync(companyId, employeeId, periodStart, periodEnd, cancellationToken);
        var tax = await LoadTaxContextAsync(companyId, employeeId, periodStart, cancellationToken);
        var lop = await LoadLopPolicyAsync(companyId, cancellationToken);
        var tds = await LoadTdsRuntimeAsync(companyId, employeeId, periodStart, pack.Statutes, cancellationToken);
        var pt = await LoadPtRuntimeAsync(companyId, employeeId, periodStart, pack.Statutes, cancellationToken);
        return SalaryCalculationEngine.Calculate(
            pack.Master,
            pack.Components,
            pack.Statutes,
            attendanceOverride ?? pack.Attendance,
            pack.Overrides,
            periodStart.Month,
            tax.ApprovedAnnualDeduction,
            tax.Regime,
            tax.Slabs,
            lop,
            tds,
            pt);
    }

    /// <summary>
    /// Rebuilds the employee TDS yearly account from salary, tax declaration, tax slabs, and the statutory rule.
    /// Amounts are not supplied by the caller.
    /// </summary>
    public async Task<TdsCalculationSnapshot?> RefreshEmployeeTdsAsync(
        long companyId,
        long employeeId,
        string financialYear,
        CancellationToken cancellationToken)
    {
        var fy = NormalizeFinancialYear(financialYear);
        var (fyStart, fyEnd) = FinancialYearBounds(fy);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var anchor = today < fyStart ? fyStart : today > fyEnd ? fyEnd : today;
        var periodStart = new DateOnly(anchor.Year, anchor.Month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var result = await CalculateEmployeeAsync(companyId, employeeId, periodStart, periodEnd, cancellationToken);
        if (result.Tds is null) return null;
        await UpsertProjectedTdsAsync(companyId, employeeId, fy, result.Tds, periodStart, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return result.Tds;
    }

    /// <summary>Exposes attendance inputs for a date window without calculating pay (F&amp;F validation).</summary>
    public async Task<(AttendanceInput Attendance, int RowCount)> GetAttendanceForPeriodAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken cancellationToken)
    {
        var rows = await db.Attendances.AsNoTracking()
            .CountAsync(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted
                && row.AttendanceDate >= periodStart && row.AttendanceDate <= periodEnd, cancellationToken);
        var attendance = await AttendanceAsync(companyId, employeeId, periodStart, periodEnd, cancellationToken);
        return (attendance, rows);
    }

    async Task<PayLineResult> RecalculateAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        DateOnly periodEnd,
        AttendanceInput? attendance,
        CancellationToken cancellationToken) =>
        await CalculateEmployeeAsync(companyId, employeeId, periodStart, periodEnd, attendance, cancellationToken);

    public async Task<AssignmentPreview> PreviewAssignmentAsync(
        long companyId,
        long employeeId,
        long structureId,
        decimal grossSalary,
        IReadOnlyDictionary<string, decimal>? overrides,
        DateOnly effectiveDate,
        CancellationToken cancellationToken)
    {
        if (grossSalary < 0) throw new InvalidOperationException("Gross salary cannot be negative.");
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var linked = await (
            from link in db.SalaryStructureComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on link.PayrollComponentId equals component.Id
            where link.CompanyId == companyId && component.CompanyId == companyId
                && link.SalaryStructureId == structureId && link.IsActive && !link.IsDeleted
                && component.IsActive && !component.IsDeleted
            select new { component, link }
        ).ToListAsync(cancellationToken);
        if (linked.Count == 0) throw new InvalidOperationException("This salary structure has no components.");

        // Filter by applicability (department / group / employee category) — same as monthly payroll.
        // Do not hard-fail when a structure includes category-specific components that skip this employee
        // (e.g. Sales Incentive limited to a custom category while the employee is Permanent).
        var catalog = linked.Select(row => new ComponentLink(row.component, row.link)).ToList();
        catalog = await ApplicableAsync(companyId, employeeId, structureId, catalog, cancellationToken);
        var specs = catalog.Select(row => new AssignmentComponent(row.Component.PublicId, ToSpec(row))).ToList();
        if (specs.Count == 0) throw new InvalidOperationException("No salary components apply to this employee.");

        if (grossSalary <= 0)
        {
            return new AssignmentPreview(false, 0, 0, 0, specs.Select(row => ToLine(row, 0)).ToList());
        }

        // Salary-setup preview must not hard-fail when Branch State / Work Location is missing;
        // payroll process/release still enforces jurisdiction strictly.
        var (statutes, statuteWarning) = await ApplicableStatutesAsync(
            companyId, employeeId, structureId, effectiveDate, effectiveDate, cancellationToken, strictJurisdiction: false);
        // Match payroll TDS path: FY slabs, declarations, and remaining-period projection
        // (preview previously omitted these and understated yearly TDS).
        var tax = await LoadTaxContextAsync(companyId, employeeId, effectiveDate, cancellationToken);
        var tds = await LoadTdsRuntimeAsync(companyId, employeeId, effectiveDate, statutes, cancellationToken);
        var result = CalculateAssignment(
            grossSalary, specs, statutes, overrides, effectiveDate.Month,
            tax.ApprovedAnnualDeduction, tax.Regime, tax.Slabs, tds);
        var amounts = result.Lines.ToDictionary(row => row.Code, row => row.Amount, StringComparer.OrdinalIgnoreCase);
        var lines = specs.Select(row => ToLine(row, amounts.GetValueOrDefault(row.Spec.Code))).ToList();
        var earnings = result.NetPay + result.TotalDeductions;
        var tdsTrace = (result.CalculationTrace ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(row => row.StartsWith("TDS=", StringComparison.OrdinalIgnoreCase));
        var warning = string.IsNullOrWhiteSpace(statuteWarning)
            ? tdsTrace
            : string.IsNullOrWhiteSpace(tdsTrace) ? statuteWarning : $"{statuteWarning} | {tdsTrace}";
        return new AssignmentPreview(earnings == RoundMoney(grossSalary), earnings, result.TotalDeductions, result.NetPay, lines, warning);
    }

    static PayLineResult CalculateAssignment(
        decimal grossSalary,
        IReadOnlyList<AssignmentComponent> specs,
        IReadOnlyList<StatutorySpec> statutes,
        IReadOnlyDictionary<string, decimal>? overrides,
        int month,
        decimal? approvedTaxDeductionAnnual = null,
        string? taxRegime = null,
        IReadOnlyList<TaxSlabBand>? taxSlabs = null,
        TdsRuntimeContext? tdsContext = null) =>
        SalaryCalculationEngine.Calculate(
            grossSalary,
            specs.Select(row => row.Spec).ToList(),
            statutes,
            new AttendanceInput(30, 30, 0, 0, 0, 0),
            overrides,
            month,
            approvedTaxDeductionAnnual,
            taxRegime,
            taxSlabs,
            tdsContext: tdsContext);

    static PayComponentSpec ToSpec(ComponentLink row) => new(
        row.Component.Code,
        row.Component.Name,
        row.Component.ComponentType,
        row.Link?.OverrideFormulaType ?? row.Component.FormulaType,
        row.Link?.OverridePercentage ?? row.Component.Percentage,
        row.Link?.OverridePercentageOf ?? row.Component.PercentageOf,
        row.Link?.OverrideAmount ?? row.Component.DefaultAmount,
        row.Component.CapAmount,
        row.Component.IsProratable,
        row.Component.IsPfEligible,
        row.Component.IsEsiEligible,
        row.Link?.DisplayOrder ?? row.Component.DisplayOrder,
        row.Component.IncludeInGross,
        row.Component.IsPtEligible,
        row.Component.IsLwfEligible,
        row.Component.IsTaxable);

    static AssignmentLine ToLine(AssignmentComponent row, decimal amount) => new(
        row.ComponentId,
        row.Spec.Code,
        row.Spec.Name,
        row.Spec.ComponentType,
        row.Spec.FormulaType,
        amount,
        row.Spec.IncludeInGross);

    static decimal RoundMoney(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    public async Task<PayslipPdfRequest> DocumentAsync(long payslipId, long companyId, CancellationToken cancellationToken)
    {
        var slip = await db.Payslips.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == payslipId && row.CompanyId == companyId && !row.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");
        var line = await db.PayrollLines.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == slip.PayrollLineId, cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");
        var run = await db.PayrollRuns.IgnoreQueryFilters().AsNoTracking()
            .FirstAsync(row => row.Id == line.PayrollRunId, cancellationToken);
        var employee = await db.Employees.AsNoTracking()
            .FirstAsync(row => row.Id == line.EmployeeId, cancellationToken);
        var company = await db.Companies.AsNoTracking()
            .FirstAsync(row => row.Id == companyId, cancellationToken);
        var designation = employee.DesignationId is long designationId
            ? await db.Designations.AsNoTracking().Where(row => row.Id == designationId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var departmentName = employee.DepartmentId is long departmentId
            ? await db.Departments.AsNoTracking().Where(row => row.Id == departmentId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken)
            : null;
        var identities = await LoadIdentitiesAsync(employee.Id, cancellationToken);
        var bank = await LoadPrimaryBankAsync(employee.Id, cancellationToken);
        var components = await (
            from item in db.PayrollLineComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on item.PayrollComponentId equals component.Id
            where item.PayrollLineId == line.Id && !item.IsDeleted
            orderby component.DisplayOrder
            select new PayComponentResult(component.Code, component.Name, item.ComponentType, item.Amount, component.DisplayOrder)
        ).ToListAsync(cancellationToken);

        var periodDays = Math.Max(0, run.PeriodEnd.DayNumber - run.PeriodStart.DayNumber + 1);
        var attendance = new AttendanceInput(
            line.WorkingDays ?? line.PayableDays ?? periodDays,
            line.DaysWorked ?? line.PayableDays ?? periodDays,
            line.LeaveDays ?? line.LopDays ?? 0,
            line.LateDays ?? 0,
            line.PaidLeaveDays ?? 0,
            line.NightShiftDays ?? 0);
        var hasSnapshot = line.WorkingDays is not null || line.DaysWorked is not null;
        var pay = components.Count == 0
            ? await RecalculateAsync(companyId, employee.Id, run.PeriodStart, run.PeriodEnd, hasSnapshot ? attendance : null, cancellationToken)
            : new PayLineResult(
                line.MasterSalary ?? line.GrossAmount,
                attendance,
                components,
                line.GrossAmount,
                line.TotalDeductions,
                line.NetAmount);

        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var address = string.Join(", ", new[]
        {
            company.AddressLine1, company.AddressLine2, company.City, company.State, company.PostalCode
        }.Where(part => !string.IsNullOrWhiteSpace(part)));

        string? legalCountry = null;
        string? legalCurrency = null;
        string? legalLocale = null;
        if (run.LegalEntityId is long legalEntityId)
        {
            var legal = await db.PayrollLegalEntities.AsNoTracking()
                .Where(row => row.Id == legalEntityId && row.CompanyId == companyId)
                .Select(row => new { row.CountryCode, row.CurrencyCode, row.Locale })
                .FirstOrDefaultAsync(cancellationToken);
            legalCountry = legal?.CountryCode;
            legalCurrency = legal?.CurrencyCode;
            legalLocale = legal?.Locale;
        }
        else
        {
            var defaultLegal = await db.PayrollLegalEntities.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Id)
                .Select(row => new { row.CountryCode, row.CurrencyCode, row.Locale })
            .FirstOrDefaultAsync(cancellationToken);
            legalCountry = defaultLegal?.CountryCode;
            legalCurrency = defaultLegal?.CurrencyCode;
            legalLocale = defaultLegal?.Locale;
        }

        // Prefer the template stamped at publish time so historical PDFs keep their look.
        PayslipTemplate? template = null;
        if (slip.TemplateId is long stampedTemplateId)
        {
            template = await db.PayslipTemplates.AsNoTracking()
                .FirstOrDefaultAsync(row => row.Id == stampedTemplateId && row.CompanyId == companyId, cancellationToken);
        }
        template ??= await db.PayslipTemplates.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var layoutStyle = PayslipLayoutStyles.Normalize(
            !string.IsNullOrWhiteSpace(slip.LayoutStyle) ? slip.LayoutStyle : template?.LayoutStyle);
        var look = PayslipAppearance.Parse(
            template?.HeaderJson,
            company.LegalName ?? company.Name,
            address,
            company.Phone ?? "",
            legalCountry,
            !string.IsNullOrWhiteSpace(run.CurrencyCode) ? run.CurrencyCode : legalCurrency ?? company.CurrencyCode,
            legalLocale);
        var passwordType = string.IsNullOrWhiteSpace(slip.PasswordType) || slip.PasswordType.Equals("Pan", StringComparison.OrdinalIgnoreCase)
            ? template?.PasswordType ?? slip.PasswordType
            : slip.PasswordType;

        var effectiveLocale = !string.IsNullOrWhiteSpace(legalLocale) ? legalLocale : look.Locale;
        var effectiveCurrency = !string.IsNullOrWhiteSpace(run.CurrencyCode) ? run.CurrencyCode.Trim().ToUpperInvariant() : look.CurrencyCode;
        var culture = CultureInfo.InvariantCulture;
        if (!string.IsNullOrWhiteSpace(effectiveLocale))
        {
            try { culture = CultureInfo.GetCultureInfo(effectiveLocale.Trim()); }
            catch (CultureNotFoundException) { culture = CultureInfo.InvariantCulture; }
        }

        var configuredFields = look.IdentityFields ?? PayslipAppearance.DefaultIdentityFields(look.CountryCode);
        var resolvedIdentityFields = configuredFields
            .Where(field => field.Enabled)
            .Select(field => new PayslipResolvedIdentityField(
                field.Key,
                field.Label,
                ResolveIdentityValue(field.Key, identities, bank)))
            .ToList();

        var identity = new PayslipIdentity(
            company.LegalName ?? company.Name,
            look.Address.Length > 0 ? look.Address : address,
            look.Phone,
            look.Brand,
            look.Footer,
            employee.EmployeeCode,
            $"{employee.FirstName} {employee.LastName}".Trim(),
            designation ?? "",
            employee.WorkLocation ?? company.City ?? "",
            identities.Pan,
            identities.Uan,
            identities.Esi,
            employee.JoinDate,
            run.PayrollYear ?? run.PeriodStart.Year,
            run.PayrollMonth ?? run.PeriodStart.Month,
            DecodeLogo(look.LogoBase64),
            look.Details ?? [],
            effectiveLocale,
            effectiveCurrency,
            look.CountryCode,
            look.DocumentTitle,
            departmentName,
            run.PayDate.ToString("d", culture),
            bank.BankName,
            bank.AccountMasked,
            resolvedIdentityFields,
            look.Sections);
        var password = PayslipAppearance.ResolvePassword(
            passwordType,
            identities.Pan,
            employee.EmployeeCode,
            employee.FirstName,
            employee.DateOfBirth,
            identities.NationalId);
        return new PayslipPdfRequest(identity, pay, password, layoutStyle, slip.PayslipNumber);
    }

    public async Task<PayslipViewDto> ViewAsync(long payslipId, long companyId, CancellationToken cancellationToken)
    {
        var document = await DocumentAsync(payslipId, companyId, cancellationToken);
        var slip = await db.Payslips.AsNoTracking()
            .FirstAsync(row => row.Id == payslipId, cancellationToken);
        var template = await db.PayslipTemplates.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault)
            .FirstOrDefaultAsync(cancellationToken);
        var passwordType = string.IsNullOrWhiteSpace(slip.PasswordType) || slip.PasswordType.Equals("Pan", StringComparison.OrdinalIgnoreCase)
            ? template?.PasswordType ?? slip.PasswordType
            : slip.PasswordType;
        var id = document.Identity;
        var pay = document.Pay;
        var culture = CultureInfo.InvariantCulture;
        if (!string.IsNullOrWhiteSpace(id.Locale))
        {
            try { culture = CultureInfo.GetCultureInfo(id.Locale.Trim()); }
            catch (CultureNotFoundException) { culture = CultureInfo.InvariantCulture; }
        }
        var sections = id.Sections ?? new PayslipSectionFlags();
        var lopDays = pay.Attendance.ExplicitLopDays > 0
            ? pay.Attendance.ExplicitLopDays
            : Math.Max(0, pay.Attendance.WorkingDays - Math.Min(pay.Attendance.WorkingDays, pay.Attendance.DaysWorked + pay.Attendance.PaidLeaveDays + pay.Attendance.OtherApprovedPaidDays));
        var payableDays = Math.Min(pay.Attendance.WorkingDays, pay.Attendance.DaysWorked + pay.Attendance.PaidLeaveDays + pay.Attendance.OtherApprovedPaidDays);
        return new PayslipViewDto(
            slip.PublicId,
            id.Year,
            id.Month,
            new DateOnly(id.Year, id.Month, 1).ToString("yyyy-MM", CultureInfo.InvariantCulture),
            id.Brand,
            id.CompanyName,
            id.CompanyAddress,
            id.CompanyPhone,
            id.Footer,
            id.EmployeeCode,
            id.EmployeeName,
            id.Designation,
            id.Location,
            id.Pan,
            id.Uan,
            id.Esi,
            id.JoinDate.ToString("d", culture),
            pay.Attendance.WorkingDays,
            pay.Attendance.DaysWorked,
            pay.Attendance.LeaveDays,
            pay.Attendance.LateDays,
            pay.Attendance.PaidLeaveDays,
            pay.Attendance.NightShiftDays,
            pay.MasterSalary,
            pay.Lines.Select(row => new PayslipLineViewDto(row.Code, row.Name, row.ComponentType, row.Amount)).ToList(),
            pay.GrossEarnings,
            pay.TotalDeductions,
            pay.NetPay,
            PayslipAppearance.PasswordHint(passwordType, id.CountryCode),
            (id.Details ?? []).Select(row => new PayslipDetailDto(row.Label, row.Value)).ToList(),
            PayslipAppearance.Parse(template?.HeaderJson, id.CompanyName, id.CompanyAddress, id.CompanyPhone).LogoBase64,
            (pay.EmployerLines ?? []).Select(row => new PayslipLineViewDto(row.Code, row.Name, row.ComponentType, row.Amount)).ToList(),
            pay.RuleVersions is { Count: > 0 } ? string.Join(", ", pay.RuleVersions) : null,
            pay.CalculationTrace,
            lopDays,
            pay.LopDeductionAmount,
            pay.Attendance.OtherApprovedPaidDays,
            payableDays,
            id.CurrencyCode,
            id.Locale ?? "en-IN",
            id.CountryCode,
            id.DocumentTitle,
            id.Department,
            id.PayDate,
            id.BankName,
            id.BankAccountMasked,
            PayslipAppearance.FormatAmountInWords(pay.NetPay, id.CurrencyCode, id.CountryCode),
            (id.IdentityFields ?? []).Select(field => new PayslipIdentityFieldDto(field.Key, field.Label, true, field.Value)).ToList(),
            new PayslipSectionFlagsDto(
                sections.ShowMasterSalaryColumn,
                sections.ShowAttendanceBlock,
                sections.ShowLopRow,
                sections.ShowEmployerContributions,
                sections.ShowRuleVersions,
                sections.ShowAmountInWords,
                sections.ShowBankDetails,
                sections.ShowSignatureBlock));
    }

    public async Task ApplyLineAsync(PayrollLine line, PayLineResult result, long companyId, CancellationToken cancellationToken)
    {
        line.WorkingDays = result.Attendance.WorkingDays;
        line.DaysWorked = result.Attendance.DaysWorked;
        line.LeaveDays = result.Attendance.LeaveDays;
        line.LateDays = result.Attendance.LateDays;
        line.PaidLeaveDays = result.Attendance.PaidLeaveDays;
        line.OtherApprovedPaidDays = result.Attendance.OtherApprovedPaidDays;
        line.UnpaidDays = result.Attendance.UnpaidDays;
        line.NightShiftDays = result.Attendance.NightShiftDays;
        var payable = Math.Min(
            result.Attendance.WorkingDays,
            result.Attendance.DaysWorked + result.Attendance.PaidLeaveDays + result.Attendance.OtherApprovedPaidDays);
        line.LopDays = result.Attendance.ExplicitLopDays > 0
            ? result.Attendance.ExplicitLopDays
            : Math.Max(0, result.Attendance.WorkingDays - payable);
        line.PayableDays = payable;
        line.LopDeductionAmount = result.LopDeductionAmount;
        if (string.IsNullOrWhiteSpace(line.AttendanceReviewStatus))
            line.AttendanceReviewStatus = "Pending";
        line.MasterSalary = result.MasterSalary;
        line.GrossAmount = result.GrossEarnings;
        line.TotalDeductions = result.TotalDeductions;
        line.NetAmount = result.NetPay;
        line.CalculationTrace = result.CalculationTrace;
        line.RuleVersions = result.RuleVersions is { Count: > 0 } ? string.Join(",", result.RuleVersions) : null;

        var existing = await db.PayrollLineComponents
            .Where(row => row.PayrollLineId == line.Id && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        foreach (var row in existing) row.IsDeleted = true;
        var missingCodes = new List<string>();
        var written = 0;
        await AetramPayrollCatalog.EnsureRuntimeComponentsAsync(db, companyId, cancellationToken);
        var catalog = await db.PayrollComponents.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);

        foreach (var item in result.Lines.Concat(result.EmployerLines ?? []))
        {
            var component = catalog.FirstOrDefault(row => row.Code.Equals(item.Code, StringComparison.OrdinalIgnoreCase));
            if (component is null)
            {
                missingCodes.Add(item.Code);
                continue;
            }
            db.PayrollLineComponents.Add(new PayrollLineComponent
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                PayrollLineId = line.Id,
                PayrollComponentId = component.Id,
                ComponentType = item.ComponentType,
                Amount = item.Amount,
                CreatedDate = DateTime.UtcNow
            });
            written++;
        }

        if (written == 0 && result.Lines.Count > 0)
        {
            var codes = missingCodes.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(code => code);
            throw new InvalidOperationException(
                $"Payroll line components could not be saved. Missing salary-component catalog codes: {string.Join(", ", codes)}. Ensure Salary Components exist for this company, then re-process the run.");
        }

        if (result.Tds is not null)
            await UpsertTdsAccountAsync(companyId, line, result.Tds, cancellationToken);
        if (result.Pt is not null)
            await UpsertPtAccountAsync(companyId, line, result.Pt, cancellationToken);
    }

    async Task UpsertPtAccountAsync(long companyId, PayrollLine line, PtCalculationSnapshot pt, CancellationToken cancellationToken)
    {
        var run = await db.PayrollRuns.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == line.PayrollRunId && row.CompanyId == companyId, cancellationToken);
        if (run is null) return;

        // Released history remains immutable — only refresh ledger when the run is not Released.
        if (string.Equals(run.Status, "Released", StringComparison.OrdinalIgnoreCase))
            return;

        var account = await db.EmployeePtPeriodAccounts
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == line.EmployeeId
                && row.AssessmentPeriodKey == pt.AssessmentPeriodKey && !row.IsDeleted, cancellationToken);
        if (account is null)
        {
            account = new EmployeePtPeriodAccount
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = line.EmployeeId,
                AssessmentPeriodKey = pt.AssessmentPeriodKey,
                PeriodStart = pt.PeriodStart,
                PeriodEnd = pt.PeriodEnd,
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeePtPeriodAccounts.Add(account);
        }

        account.CalculationMethod = pt.CalculationMethod;
        account.CumulativeEarnedGross = pt.CumulativeEarnedGross;
        account.HalfYearlyLiability = pt.HalfYearlyLiability;
        account.ApplicableRuleCode = pt.RuleCode;
        account.ApplicableRulePublicId = await RulePublicIdAsync(companyId, pt.RuleCode, cancellationToken);
        account.Status = pt.Status is "Reconciled" or "Credited" ? pt.Status : "Open";
        account.LastCalculatedAt = DateTime.UtcNow;
        account.ModifiedDate = DateTime.UtcNow;

        var history = await db.EmployeePtCalculationHistories
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PayrollRunId == line.PayrollRunId
                && row.EmployeeId == line.EmployeeId && !row.IsDeleted, cancellationToken);
        if (history is null)
        {
            history = new EmployeePtCalculationHistory
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = line.EmployeeId,
                PayrollRunId = line.PayrollRunId,
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeePtCalculationHistories.Add(history);
        }

        history.PayrollLineId = line.Id;
        history.AssessmentPeriodKey = pt.AssessmentPeriodKey;
        history.PeriodStart = pt.PeriodStart;
        history.PeriodEnd = pt.PeriodEnd;
        history.PayrollPeriodStart = run.PeriodStart;
        history.MonthAction = pt.MonthAction;
        history.CurrentEarnedGross = pt.CurrentEarnedGross;
        history.CumulativeEarnedGross = pt.CumulativeEarnedGross;
        history.HalfYearlyLiability = pt.HalfYearlyLiability;
        history.PreviousDeductions = pt.PreviousDeductions;
        history.CurrentDeduction = pt.CurrentDeduction;
        history.CreditRefund = pt.CreditRefund;
        history.MonthlyAdvance = pt.MonthlyAdvance;
        history.CalculationVersion = $"{pt.CalculationMethod}:{pt.RuleCode}:{run.PeriodStart:yyyyMM}";
        history.DetailJson = System.Text.Json.JsonSerializer.Serialize(pt);

        // Rebuild period totals from history (idempotent across reruns).
        var periodRows = await db.EmployeePtCalculationHistories
            .Where(row => row.CompanyId == companyId && row.EmployeeId == line.EmployeeId
                && row.AssessmentPeriodKey == pt.AssessmentPeriodKey && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        account.AdvancesDeducted = periodRows
            .Where(row => row.MonthAction is "Advance" or "AdvanceWithCatchUp")
            .Sum(row => row.CurrentDeduction);
        account.AdjustmentsDeducted = periodRows.Where(row => row.MonthAction == "Reconciliation" && row.CurrentDeduction > 0).Sum(row => row.CurrentDeduction);
        account.CreditRefunded = periodRows.Sum(row => row.CreditRefund);
        account.DeferredAdvances = Math.Max(0,
            periodRows.Where(row => row.MonthAction == "Deferred").Sum(row => row.MonthlyAdvance)
            - periodRows.Where(row => row.MonthAction == "AdvanceWithCatchUp")
                .Sum(row => Math.Max(0, row.CurrentDeduction - row.MonthlyAdvance)));
        account.TotalRetained = periodRows.Sum(row => row.CurrentDeduction);
        if (pt.Status is "DeferredZeroPay")
            account.Status = "Open";
    }

    async Task<PtRuntimeContext> LoadPtRuntimeAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        IReadOnlyList<StatutorySpec> statutes,
        CancellationToken cancellationToken)
    {
        var employee = await db.Employees.AsNoTracking()
            .Where(row => row.Id == employeeId && row.CompanyId == companyId && !row.IsDeleted)
            .Select(row => new
            {
                row.JoinDate,
                row.TerminationDate,
                row.IsPtExempt,
                row.PtExemptFrom,
                row.PtExemptTo,
                row.PtExemptReason
            })
            .FirstOrDefaultAsync(cancellationToken);

        var ptRule = statutes.FirstOrDefault(row => row.Applies && row.RuleType.Equals("PT", StringComparison.OrdinalIgnoreCase));
        var policy = PtPolicy.Parse(ptRule?.ConditionsJson);
        var isExempt = false;
        if (employee is { IsPtExempt: true })
        {
            var fromOk = employee.PtExemptFrom is null || employee.PtExemptFrom <= periodStart;
            var toOk = employee.PtExemptTo is null || employee.PtExemptTo >= periodStart;
            isExempt = fromOk && toOk;
        }

        if (ptRule is null || !policy.IsHalfYearly)
        {
            return new PtRuntimeContext(
                0,
                0,
                employee?.JoinDate,
                employee?.TerminationDate,
                isExempt,
                employee?.PtExemptReason,
                periodStart.Year);
        }

        var (periodBegin, periodEnd, periodKey) = PtHalfYearlyCalculator.ResolveAssessmentPeriod(periodStart.Year, periodStart.Month, policy);

        // Prior earned gross from persisted payroll lines in this assessment period (exclude current month).
        var priorGross = await (
            from line in db.PayrollLines.AsNoTracking()
            join run in db.PayrollRuns.AsNoTracking() on line.PayrollRunId equals run.Id
            where line.CompanyId == companyId && line.EmployeeId == employeeId && !line.IsDeleted
                && !run.IsDeleted
                && run.Status != "Cancelled"
                && run.PeriodStart >= periodBegin
                && run.PeriodStart < periodStart
                && run.PeriodStart <= periodEnd
            select line.GrossAmount
        ).SumAsync(cancellationToken);

        // Prior PT deductions for the period from history (exclude current month runs).
        var priorHistory = await db.EmployeePtCalculationHistories.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId
                && row.AssessmentPeriodKey == periodKey && !row.IsDeleted
                && row.PayrollPeriodStart < periodStart)
            .Select(row => new { row.CurrentDeduction, row.MonthAction, row.MonthlyAdvance })
            .ToListAsync(cancellationToken);
        var priorPt = priorHistory.Sum(row => row.CurrentDeduction);
        // Deferred zero-pay advances still owing (not yet caught up on a paid month).
        var deferredAdvances = priorHistory
            .Where(row => row.MonthAction.Equals("Deferred", StringComparison.OrdinalIgnoreCase))
            .Sum(row => row.MonthlyAdvance);
        var caughtUp = priorHistory
            .Where(row => row.MonthAction.Equals("AdvanceWithCatchUp", StringComparison.OrdinalIgnoreCase))
            .Sum(row => Math.Max(0, row.CurrentDeduction - row.MonthlyAdvance));
        var priorDeferred = Math.Max(0, deferredAdvances - caughtUp);

        // Fallback: component lines when history is empty (legacy runs before PT ledger).
        if (priorPt == 0 && priorHistory.Count == 0)
        {
            priorPt = await (
                from line in db.PayrollLines.AsNoTracking()
                join run in db.PayrollRuns.AsNoTracking() on line.PayrollRunId equals run.Id
                join comp in db.PayrollLineComponents.AsNoTracking() on line.Id equals comp.PayrollLineId
                join catalog in db.PayrollComponents.AsNoTracking() on comp.PayrollComponentId equals catalog.Id
                where line.CompanyId == companyId && line.EmployeeId == employeeId
                    && !line.IsDeleted && !run.IsDeleted && !comp.IsDeleted
                    && run.Status != "Cancelled"
                    && run.PeriodStart >= periodBegin
                    && run.PeriodStart < periodStart
                    && run.PeriodStart <= periodEnd
                    && catalog.Code == "PT"
                select comp.Amount
            ).SumAsync(cancellationToken);
        }

        return new PtRuntimeContext(
            priorGross,
            priorPt,
            employee?.JoinDate,
            employee?.TerminationDate,
            isExempt,
            employee?.PtExemptReason,
            periodStart.Year,
            PriorDeferredAdvances: priorDeferred);
    }

    async Task UpsertTdsAccountAsync(long companyId, PayrollLine line, TdsCalculationSnapshot tds, CancellationToken cancellationToken)
    {
        var run = await db.PayrollRuns.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == line.PayrollRunId && row.CompanyId == companyId, cancellationToken);
        if (run is null) return;
        var fy = FinancialYearLabel(run.PeriodStart);
        var account = await db.EmployeeTdsAnnualAccounts
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == line.EmployeeId
                && row.FinancialYear == fy && !row.IsDeleted, cancellationToken);
        if (account is null)
        {
            account = new EmployeeTdsAnnualAccount
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = line.EmployeeId,
                FinancialYear = fy,
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeeTdsAnnualAccounts.Add(account);
        }

        if (!account.TdsStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase))
        {
            account.TdsStatus = tds.Status == "Completed" ? "Completed" : "Active";
        }

        account.TaxRegime = tds.TaxRegime;
        account.CalculationMode = tds.CalculationMode;
        account.EstimatedAnnualTaxableIncome = tds.EstimatedAnnualTaxableIncome;
        account.YtdTaxableIncome = Math.Max(0, tds.EstimatedAnnualTaxableIncome - (tds.MonthlyTaxableIncome * Math.Max(0, tds.RemainingSalaryPayments)));
        account.AnnualTaxLiability = tds.AnnualTaxLiability;
        account.YtdTdsDeducted = tds.YtdTdsDeducted + tds.CurrentTds;
        account.RemainingTax = tds.RemainingTax;
        account.RemainingSalaryPayments = tds.RemainingSalaryPayments;
        account.ApplicableRuleCode = tds.RuleCode;
        account.ApplicableRulePublicId = await RulePublicIdAsync(companyId, tds.RuleCode, cancellationToken);
        account.LastCalculatedAt = DateTime.UtcNow;
        account.ModifiedDate = DateTime.UtcNow;

        var history = await db.EmployeeTdsCalculationHistories
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PayrollRunId == line.PayrollRunId
                && row.EmployeeId == line.EmployeeId && !row.IsDeleted, cancellationToken);
        if (history is null)
        {
            history = new EmployeeTdsCalculationHistory
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = line.EmployeeId,
                PayrollRunId = line.PayrollRunId,
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeeTdsCalculationHistories.Add(history);
        }

        history.PayrollLineId = line.Id;
        history.FinancialYear = fy;
        history.CalculationMode = tds.CalculationMode;
        history.MonthlyTaxableIncome = tds.MonthlyTaxableIncome;
        history.EstimatedAnnualTaxableIncome = tds.EstimatedAnnualTaxableIncome;
        history.AnnualTaxLiability = tds.AnnualTaxLiability;
        history.PreviousTdsDeducted = tds.YtdTdsDeducted;
        history.CurrentTds = tds.CurrentTds;
        history.RemainingTax = tds.RemainingTax;
        history.RemainingSalaryPayments = tds.RemainingSalaryPayments;
        history.CalculationVersion = $"{tds.CalculationMode}:{tds.RuleCode}:{run.PeriodStart:yyyyMM}";
        history.DetailJson = System.Text.Json.JsonSerializer.Serialize(tds);
    }

    async Task UpsertProjectedTdsAsync(
        long companyId,
        long employeeId,
        string financialYear,
        TdsCalculationSnapshot tds,
        DateOnly periodStart,
        CancellationToken cancellationToken)
    {
        var account = await db.EmployeeTdsAnnualAccounts
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employeeId
                && row.FinancialYear == financialYear && !row.IsDeleted, cancellationToken);
        if (account is null)
        {
            account = new EmployeeTdsAnnualAccount
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = employeeId,
                FinancialYear = financialYear,
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeeTdsAnnualAccounts.Add(account);
        }

        if (!account.TdsStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase))
            account.TdsStatus = tds.Status == "Completed" ? "Completed" : "Active";

        account.TaxRegime = tds.TaxRegime;
        account.CalculationMode = tds.CalculationMode;
        account.EstimatedAnnualTaxableIncome = tds.EstimatedAnnualTaxableIncome;
        account.YtdTaxableIncome = Math.Max(0, tds.EstimatedAnnualTaxableIncome - (tds.MonthlyTaxableIncome * Math.Max(0, tds.RemainingSalaryPayments)));
        account.AnnualTaxLiability = tds.AnnualTaxLiability;
        account.YtdTdsDeducted = tds.YtdTdsDeducted + tds.CurrentTds;
        account.RemainingTax = tds.RemainingTax;
        account.RemainingSalaryPayments = tds.RemainingSalaryPayments;
        account.ApplicableRuleCode = tds.RuleCode;
        account.ApplicableRulePublicId = await RulePublicIdAsync(companyId, tds.RuleCode, cancellationToken);
        account.LastCalculatedAt = DateTime.UtcNow;
        account.ModifiedDate = DateTime.UtcNow;

        var history = await db.EmployeeTdsCalculationHistories
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employeeId
                && row.PayrollRunId == null && row.FinancialYear == financialYear && !row.IsDeleted, cancellationToken);
        if (history is null)
        {
            history = new EmployeeTdsCalculationHistory
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = employeeId,
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeeTdsCalculationHistories.Add(history);
        }

        history.FinancialYear = financialYear;
        history.CalculationMode = tds.CalculationMode;
        history.MonthlyTaxableIncome = tds.MonthlyTaxableIncome;
        history.EstimatedAnnualTaxableIncome = tds.EstimatedAnnualTaxableIncome;
        history.AnnualTaxLiability = tds.AnnualTaxLiability;
        history.PreviousTdsDeducted = tds.YtdTdsDeducted;
        history.CurrentTds = tds.CurrentTds;
        history.RemainingTax = tds.RemainingTax;
        history.RemainingSalaryPayments = tds.RemainingSalaryPayments;
        history.CalculationVersion = $"{tds.CalculationMode}:{tds.RuleCode}:{periodStart:yyyyMM}:projected";
        history.DetailJson = System.Text.Json.JsonSerializer.Serialize(tds);
    }

    async Task<Guid?> RulePublicIdAsync(long companyId, string? ruleCode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ruleCode)) return null;
        return await db.PayrollStatutoryRules.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.RuleCode == ruleCode)
            .Select(row => (Guid?)row.PublicId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    static string NormalizeFinancialYear(string financialYear)
    {
        var trimmed = financialYear.Trim();
        if (trimmed.StartsWith("FY", StringComparison.OrdinalIgnoreCase))
            trimmed = trimmed[2..].Trim();
        if (trimmed.Length < 7 || trimmed[4] != '-')
            throw new InvalidOperationException("Financial year must be YYYY-YY.");
        return trimmed;
    }

    static (DateOnly Start, DateOnly End) FinancialYearBounds(string financialYear)
    {
        var startYear = int.Parse(financialYear[..4], CultureInfo.InvariantCulture);
        var start = new DateOnly(startYear, 4, 1);
        return (start, start.AddYears(1).AddDays(-1));
    }

    static string FinancialYearLabel(DateOnly periodStart)
    {
        var fyStartYear = periodStart.Month >= 4 ? periodStart.Year : periodStart.Year - 1;
        // Match pay.TaxSlab / TaxDeclaration / statutory TDS: YYYY-YY (no "FY " prefix).
        return $"{fyStartYear}-{(fyStartYear + 1) % 100:00}";
    }

    async Task<TdsRuntimeContext> LoadTdsRuntimeAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        IReadOnlyList<StatutorySpec> statutes,
        CancellationToken cancellationToken)
    {
        var fyStart = periodStart.Month >= 4
            ? new DateOnly(periodStart.Year, 4, 1)
            : new DateOnly(periodStart.Year - 1, 4, 1);
        var fyEnd = fyStart.AddYears(1).AddDays(-1);
        var fyLabel = FinancialYearLabel(periodStart);

        var priorLines = await (
            from line in db.PayrollLines.AsNoTracking()
            join run in db.PayrollRuns.AsNoTracking() on line.PayrollRunId equals run.Id
            where line.CompanyId == companyId && line.EmployeeId == employeeId && !line.IsDeleted
                && run.CompanyId == companyId && !run.IsDeleted
                && run.PeriodStart >= fyStart && run.PeriodStart < periodStart
                && run.PeriodStart <= fyEnd
                && (run.Status == PeoplePayrollRules.Locked
                    || run.Status == PeoplePayrollRules.Approved
                    || run.Status == PeoplePayrollRules.Processed
                    || run.Status == PeoplePayrollRules.Released
                    || run.Status == PeoplePayrollRules.Processing)
            select new { line.Id, line.GrossAmount, run.Status }
        ).ToListAsync(cancellationToken);

        var priorLineIds = priorLines.Select(row => row.Id).ToList();
        decimal ytdTds = 0;
        if (priorLineIds.Count > 0)
        {
            ytdTds = await (
                from lc in db.PayrollLineComponents.AsNoTracking()
                join comp in db.PayrollComponents.AsNoTracking() on lc.PayrollComponentId equals comp.Id
                where lc.CompanyId == companyId && !lc.IsDeleted && priorLineIds.Contains(lc.PayrollLineId)
                    && comp.Code == "TDS"
                select lc.Amount
            ).SumAsync(cancellationToken);
        }

        var ytdTaxable = priorLines.Sum(row => row.GrossAmount);
        var remainingAfter = CountRemainingSalaryMonths(periodStart, fyEnd);
        var account = await db.EmployeeTdsAnnualAccounts.AsNoTracking()
            .FirstOrDefaultAsync(row => row.CompanyId == companyId && row.EmployeeId == employeeId
                && row.FinancialYear == fyLabel && !row.IsDeleted, cancellationToken);
        var onHold = account is not null && account.TdsStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase);
        var declaration = await db.TaxDeclarations.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted
                && row.FinancialYear == fyLabel)
            .OrderByDescending(row => row.ModifiedDate ?? row.CreatedDate)
            .Select(row => new { row.PreviousEmployerIncome, row.TaxAlreadyDeducted })
            .FirstOrDefaultAsync(cancellationToken);
        var conflictCount = 0;
        var tdsRule = statutes.FirstOrDefault(row => row.Applies && row.RuleType.Equals("TDS", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(tdsRule?.ConditionsJson))
        {
            try
            {
                using var doc = System.Text.Json.JsonDocument.Parse(tdsRule.ConditionsJson);
                if (doc.RootElement.TryGetProperty("conflictingRuleCount", out var value) && value.TryGetInt32(out var count))
                    conflictCount = count;
            }
            catch
            {
                // ignore malformed conditions bag
            }
        }

        return new TdsRuntimeContext(
            ytdTaxable,
            ytdTds,
            remainingAfter,
            PreviousEmployerIncome: declaration?.PreviousEmployerIncome ?? 0,
            PreviousEmployerTds: declaration?.TaxAlreadyDeducted ?? 0,
            IsOnHold: onHold,
            HoldReason: account?.HoldReason,
            ConflictingRuleCount: conflictCount);
    }

    static int CountRemainingSalaryMonths(DateOnly periodStart, DateOnly fyEnd)
    {
        var count = 0;
        var cursor = new DateOnly(periodStart.Year, periodStart.Month, 1).AddMonths(1);
        var end = new DateOnly(fyEnd.Year, fyEnd.Month, 1);
        while (cursor <= end)
        {
            count++;
            cursor = cursor.AddMonths(1);
        }
        return count;
    }

    async Task<(decimal? ApprovedAnnualDeduction, string? Regime, IReadOnlyList<TaxSlabBand> Slabs)> LoadTaxContextAsync(
        long companyId,
        long employeeId,
        DateOnly periodStart,
        CancellationToken cancellationToken)
    {
        var fyStart = periodStart.Month >= 4
            ? new DateOnly(periodStart.Year, 4, 1)
            : new DateOnly(periodStart.Year - 1, 4, 1);
        var fyLabel = $"{fyStart.Year}-{(fyStart.Year + 1) % 100:00}";
        var declaration = await db.TaxDeclarations.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted
                && row.FinancialYear == fyLabel
                && (row.Status == "Approved" || row.Status == "PartiallyApproved"))
            .OrderByDescending(row => row.ModifiedDate ?? row.CreatedDate)
            .FirstOrDefaultAsync(cancellationToken);
        var regime = declaration?.RegimeType;
        if (string.IsNullOrWhiteSpace(regime))
        {
            regime = await db.PayrollStatutoryRules.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive && row.RuleType == "TDS"
                    && (row.FinancialYear == fyLabel || row.FinancialYear == null || row.FinancialYear == ""))
                .OrderByDescending(row => row.FinancialYear == fyLabel)
                .Select(row => row.TaxRegime)
                .FirstOrDefaultAsync(cancellationToken);
        }
        if (string.IsNullOrWhiteSpace(regime))
            throw new InvalidOperationException("Tax regime is missing. Set it on the employee tax declaration or the TDS statutory rule.");
        var slabs = await db.TaxSlabs.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive
                && row.FinancialYear == fyLabel
                && row.RegimeType == regime)
            .OrderBy(row => row.SlabFrom)
            .Select(row => new TaxSlabBand(row.SlabFrom, row.SlabTo, row.TaxRate))
            .ToListAsync(cancellationToken);
        return (declaration?.ApprovedAmount ?? declaration?.DeclaredAmount, regime, slabs);
    }

    async Task<(decimal Master, List<PayComponentSpec> Components, List<StatutorySpec> Statutes, AttendanceInput Attendance, Dictionary<string, decimal> Overrides)>
        LoadAsync(long companyId, long employeeId, DateOnly periodStart, DateOnly periodEnd, CancellationToken cancellationToken)
    {
        await AetramPayrollCatalog.EnsureAsync(db, companyId, cancellationToken);
        var salary = await db.EmployeeSalaries.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted && row.SalaryStatus == "Active"
                && row.EffectiveFrom <= periodEnd
                && (row.EffectiveTo == null || row.EffectiveTo >= periodStart))
            .OrderByDescending(row => row.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException(
                "No salary mapping is effective for this payroll period. Correct the employee salary effective dates before processing.");

        var linked = salary.SalaryStructureId is long structureId
            ? await (
                from link in db.SalaryStructureComponents.AsNoTracking()
                join component in db.PayrollComponents.AsNoTracking() on link.PayrollComponentId equals component.Id
                where link.SalaryStructureId == structureId && link.IsActive && !link.IsDeleted && component.IsActive && !component.IsDeleted
                select new { component, link }
            ).ToListAsync(cancellationToken)
            : [];
        var catalog = linked.Count > 0
            ? linked.Select(row => new ComponentLink(row.component, row.link)).ToList()
            : (await db.PayrollComponents.AsNoTracking()
                .Where(row => row.CompanyId == companyId && row.IsActive && !row.IsDeleted)
                .ToListAsync(cancellationToken))
                .Select(component => new ComponentLink(component, null))
                .ToList();

        var employeeAmounts = await (
            from item in db.EmployeeSalaryComponents.AsNoTracking()
            join component in db.PayrollComponents.AsNoTracking() on item.PayrollComponentId equals component.Id
            where item.EmployeeSalaryId == salary.Id && !item.IsDeleted
            select new { component.Code, component.ComponentType, item.EncryptedAmount, item.IsManualOverride }
        ).ToListAsync(cancellationToken);

        var overrides = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in employeeAmounts)
        {
            var earning = item.ComponentType.Equals("Earning", StringComparison.OrdinalIgnoreCase)
                || item.ComponentType.Equals("Reimbursement", StringComparison.OrdinalIgnoreCase);
            if (item.IsManualOverride == false && !earning) continue;
            var amount = Money(item.EncryptedAmount);
            if (amount is decimal value) overrides[item.Code] = value;
        }

        var structure = salary.SalaryStructureId is long sid
            ? await db.SalaryStructures.AsNoTracking().FirstOrDefaultAsync(row => row.Id == sid && row.CompanyId == companyId, cancellationToken)
            : null;
        var master = Money(salary.EncryptedGrossSalary) ?? structure?.GrossSalary ?? 0;
        if (master <= 0) throw new InvalidOperationException("Master / gross salary is missing for this employee.");

        catalog = await ApplicableAsync(companyId, employeeId, salary.SalaryStructureId, catalog, cancellationToken);

        var components = catalog
            .Select(row => new PayComponentSpec(
                row.Component.Code,
                row.Component.Name,
                row.Component.ComponentType,
                row.Link?.OverrideFormulaType ?? row.Component.FormulaType,
                row.Link?.OverridePercentage ?? row.Component.Percentage,
                row.Link?.OverridePercentageOf ?? row.Component.PercentageOf,
                row.Link?.OverrideAmount ?? row.Component.DefaultAmount,
                row.Component.CapAmount,
                row.Component.IsProratable,
                row.Component.IsPfEligible,
                row.Component.IsEsiEligible,
                row.Link?.DisplayOrder ?? row.Component.DisplayOrder,
                row.Component.IncludeInGross,
                row.Component.IsPtEligible,
                row.Component.IsLwfEligible,
                row.Component.IsTaxable))
            .ToList();

        var (statutes, _) = await ApplicableStatutesAsync(companyId, employeeId, salary.SalaryStructureId, periodStart, periodEnd, cancellationToken);

        var attendance = await AttendanceAsync(companyId, employeeId, periodStart, periodEnd, cancellationToken);
        return (master, components, statutes, attendance, overrides);
    }

    async Task<LopPolicy> LoadLopPolicyAsync(long companyId, CancellationToken cancellationToken)
    {
        var policy = await db.PayrollPolicies.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive)
            .OrderByDescending(row => row.EffectiveFrom)
            .FirstOrDefaultAsync(cancellationToken);
        if (policy is null) return new LopPolicy();
        return new LopPolicy(
            string.IsNullOrWhiteSpace(policy.LopMode) ? "ProratedEarnings" : policy.LopMode,
            policy.LopDenominatorDays,
            string.IsNullOrWhiteSpace(policy.LopWageBase) ? "Gross" : policy.LopWageBase);
    }

    public async Task<AttendanceLedgerResult> BuildAttendanceLedgerAsync(
        long companyId,
        long employeeId,
        DateOnly start,
        DateOnly end,
        CancellationToken cancellationToken)
    {
        var attendance = await db.Attendances.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted
                && row.AttendanceDate >= start && row.AttendanceDate <= end)
            .Select(row => new { row.AttendanceDate, row.Status, row.LateMinutes, row.Remarks })
            .ToListAsync(cancellationToken);

        var leave = await (
            from day in db.LeaveRequestDays.AsNoTracking()
            join req in db.LeaveRequests.AsNoTracking() on day.LeaveRequestId equals req.Id
            join type in db.LeaveTypes.AsNoTracking() on req.LeaveTypeId equals type.Id
            where day.CompanyId == companyId && !day.IsDeleted
                && req.EmployeeId == employeeId && !req.IsDeleted
                && day.LeaveDate >= start && day.LeaveDate <= end
                && (req.Status == "Approved" || req.Status == "Completed")
            select new
            {
                day.LeaveDate,
                day.Unit,
                type.IsPaid,
                day.IsHoliday,
                day.HolidayName,
                IsLop = (req.LopDays != null && req.LopDays > 0)
                    || type.Name.Contains("LOP")
                    || type.Code.Contains("LOP")
            }).ToListAsync(cancellationToken);

        return PayrollAttendanceDayLedger.Build(
            start,
            end,
            attendance.Select(row => (row.AttendanceDate, row.Status ?? "", row.LateMinutes, row.Remarks)).ToList(),
            leave.Select(row => (row.LeaveDate, row.Unit, row.IsPaid, row.IsHoliday, (string?)row.HolidayName, row.IsLop)).ToList());
    }

    async Task<AttendanceInput> AttendanceAsync(long companyId, long employeeId, DateOnly start, DateOnly end, CancellationToken cancellationToken)
    {
        var ledger = await BuildAttendanceLedgerAsync(companyId, employeeId, start, end, cancellationToken);
        return ledger.Attendance;
    }

    async Task<(string Pan, string Uan, string Esi, string NationalId, string TaxId)> LoadIdentitiesAsync(long employeeId, CancellationToken cancellationToken)
    {
        var raw = await db.EmployeeIdentities.AsNoTracking()
            .Where(row => row.EmployeeId == employeeId && !row.IsDeleted)
            .Select(row => new { row.IdentityType, row.NumberEncrypted, row.NumberMasked })
            .ToListAsync(cancellationToken);
        var identities = raw.Select(row => new IdentityRow(row.IdentityType, row.NumberEncrypted, row.NumberMasked)).ToList();
        var pan = Read(identities, "PAN");
        var uan = Read(identities, "UAN");
        var esi = Read(identities, "ESI");
        var nationalId = FirstNonEmpty(
            Read(identities, "NationalId"),
            Read(identities, "EmiratesId"),
            Read(identities, "Aadhaar"),
            Read(identities, "NIN"),
            Read(identities, "NRIC"),
            Read(identities, "Passport"));
        var taxId = FirstNonEmpty(
            Read(identities, "TaxId"),
            Read(identities, "SSN"),
            Read(identities, "TIN"),
            pan);
        return (pan, uan, esi.Length > 0 ? esi : Read(identities, "Other"), nationalId, taxId);
    }

    async Task<(string? BankName, string? AccountMasked)> LoadPrimaryBankAsync(long employeeId, CancellationToken cancellationToken)
    {
        var row = await db.EmployeeBankAccounts.AsNoTracking()
            .Where(item => item.EmployeeId == employeeId && !item.IsDeleted)
            .OrderByDescending(item => item.IsPrimary)
            .ThenByDescending(item => item.Id)
            .Select(item => new { item.BankName, item.AccountLast4, item.AccountNumberEncrypted })
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null) return (null, null);
        var last4 = !string.IsNullOrWhiteSpace(row.AccountLast4)
            ? row.AccountLast4.Trim()
            : ExtractLast4(protector.Unprotect(row.AccountNumberEncrypted) ?? row.AccountNumberEncrypted);
        var masked = string.IsNullOrWhiteSpace(last4) ? null : $"•••• {last4}";
        return (string.IsNullOrWhiteSpace(row.BankName) ? null : row.BankName.Trim(), masked);
    }

    static string? ExtractLast4(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var clean = value.Trim();
        if (clean.Length > 24) return null;
        return clean.Length <= 4 ? clean : clean[^4..];
    }

    static string ResolveIdentityValue(
        string key,
        (string Pan, string Uan, string Esi, string NationalId, string TaxId) identities,
        (string? BankName, string? AccountMasked) bank) =>
        key.Trim().ToUpperInvariant() switch
        {
            "PAN" => identities.Pan,
            "TAX_ID" => FirstNonEmpty(identities.TaxId, identities.Pan),
            "UAN" => identities.Uan,
            "ESI" => identities.Esi,
            "NATIONAL_ID" => FirstNonEmpty(identities.NationalId, identities.Pan),
            "BANK" => string.Join(" · ", new[] { bank.BankName, bank.AccountMasked }.Where(s => !string.IsNullOrWhiteSpace(s))),
            _ => ""
        };

    static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "";

    string Read(IReadOnlyList<IdentityRow> rows, string type)
    {
        var row = rows.FirstOrDefault(item => item.IdentityType.Equals(type, StringComparison.OrdinalIgnoreCase));
        if (row is null) return "";
        var plain = protector.Unprotect(row.NumberEncrypted);
        if (!string.IsNullOrWhiteSpace(plain)) return plain.Trim();
        var stored = row.NumberEncrypted?.Trim() ?? "";
        return stored.Length is > 0 and <= 20 ? stored : "";
    }

    static bool IsOff(string status) =>
        status.Contains("Week", StringComparison.OrdinalIgnoreCase)
        || status.Contains("Holiday", StringComparison.OrdinalIgnoreCase)
        || status.Equals("WO", StringComparison.OrdinalIgnoreCase);

    static bool IsLeave(string status) =>
        status.Contains("Leave", StringComparison.OrdinalIgnoreCase)
        || status.Contains("Absent", StringComparison.OrdinalIgnoreCase)
        || status.Contains("LOP", StringComparison.OrdinalIgnoreCase);

    static decimal? Money(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;
    }

    async Task<(List<StatutorySpec> Specs, string? Warning)> ApplicableStatutesAsync(
        long companyId,
        long employeeId,
        long? structureId,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken cancellationToken,
        bool strictJurisdiction = true)
    {
        var rules = await db.PayrollStatutoryRules.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive && !row.IsDeleted
                && row.EffectiveFrom <= periodEnd
                && (row.EffectiveTo == null || row.EffectiveTo >= periodStart)
                && (row.ConfigStatus == null || row.ConfigStatus == "Approved" || row.ConfigStatus == "Active"))
            .ToListAsync(cancellationToken);
        if (rules.Count == 0) return ([], null);

        string? warning = null;
        var ruleIds = rules.Select(row => row.Id).ToList();
        var targets = await db.PayrollStatutoryRuleTargets.AsNoTracking()
            .Where(row => row.CompanyId == companyId && ruleIds.Contains(row.PayrollStatutoryRuleId))
            .ToListAsync(cancellationToken);
        var byRule = targets
            .Where(row => !row.TargetType.Equals(EmployeeCategoryCatalog.TargetType, StringComparison.OrdinalIgnoreCase)
                && !row.TargetType.Equals(ComponentApplicability.SalaryStructureFilter, StringComparison.OrdinalIgnoreCase))
            .GroupBy(row => row.PayrollStatutoryRuleId)
            .ToDictionary(group => group.Key, group => (IReadOnlyCollection<long>)group.Select(row => row.TargetId).ToList());
        var categoriesByRule = targets
            .Where(row => row.TargetType.Equals(EmployeeCategoryCatalog.TargetType, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(row.TargetKey))
            .GroupBy(row => row.PayrollStatutoryRuleId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<string>)group
                    .Select(row => row.TargetKey!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList());
        var structureFilterByRule = targets
            .Where(row => row.TargetType.Equals(ComponentApplicability.SalaryStructureFilter, StringComparison.OrdinalIgnoreCase))
            .GroupBy(row => row.PayrollStatutoryRuleId)
            .ToDictionary(group => group.Key, group => (IReadOnlyCollection<long>)group.Select(row => row.TargetId).Distinct().ToList());
        var person = await db.Employees.AsNoTracking()
            .Where(row => row.Id == employeeId && row.CompanyId == companyId && !row.IsDeleted)
            .Select(row => new
            {
                row.DepartmentId,
                row.EmploymentType,
                row.EmploymentStatus,
                row.EmployeeCategoryCode,
                row.WorkLocation,
                BranchState = row.Branch != null ? row.Branch.State : null
            })
            .FirstOrDefaultAsync(cancellationToken);
        var categoryCatalog = await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken);
        var employeeCategories = EmployeeCategoryCatalog.ResolveForEmployee(
            person?.EmploymentType, person?.EmploymentStatus, categoryCatalog, person?.EmployeeCategoryCode);
        var jurisdiction = NormalizeJurisdiction(person?.BranchState) ?? NormalizeJurisdiction(person?.WorkLocation);
        var memberships = await db.EmployeeGroupMembers.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted)
            .Select(row => row.EmployeeGroupId)
            .ToListAsync(cancellationToken);
        var groups = memberships.Count == 0
            ? new HashSet<long>()
            : (await db.EmployeeGroups.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive && memberships.Contains(row.Id))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken)).ToHashSet();

        var selected = new List<StatutorySpec>();
        foreach (var typeGroup in rules.GroupBy(row => row.RuleType, StringComparer.OrdinalIgnoreCase))
        {
            var afterScope = typeGroup
                .Where(rule => ComponentApplicability.Applies(
                rule.Applicability,
                byRule.GetValueOrDefault(rule.Id) ?? [],
                employeeId,
                person?.DepartmentId,
                structureId,
                    groups,
                    categoriesByRule.GetValueOrDefault(rule.Id) ?? [],
                    employeeCategories))
                .Where(rule =>
                {
                    var filters = structureFilterByRule.GetValueOrDefault(rule.Id);
                    if (filters is null || filters.Count == 0) return true;
                    return structureId is long sid && filters.Contains(sid);
                })
                .ToList();

            // Missing jurisdiction: payroll runs fail visibly; salary-structure preview skips PT instead of blocking the whole sheet.
            if (jurisdiction is null
                && typeGroup.Key.Equals("PT", StringComparison.OrdinalIgnoreCase)
                && afterScope.Any(rule =>
                {
                    var required = NormalizeJurisdiction(rule.State);
                    if (required is null or "IN" or "INDIA") return false;
                    var conditions = PtPolicy.Parse(rule.ConditionsJson);
                    return conditions.ApplyConfiguredStatesOnly;
                }))
            {
                if (strictJurisdiction)
                {
                    throw new InvalidOperationException(
                        "Professional Tax cannot be calculated: employee jurisdiction is missing. Set Branch State or Work Location (e.g. TN / Tamil Nadu).");
                }

                warning ??= "Professional Tax skipped in preview: set Branch State or Work Location (e.g. TN / Tamil Nadu) before running payroll.";
                selected.Add(new StatutorySpec("PT", null, null, null, null, null, false));
                continue;
            }

            var candidates = afterScope
                .Where(rule =>
                {
                    var conditions = PtPolicy.Parse(rule.ConditionsJson);
                    // When "apply configured states only" is off, jurisdiction filter is bypassed.
                    if (rule.RuleType.Equals("PT", StringComparison.OrdinalIgnoreCase) && !conditions.ApplyConfiguredStatesOnly)
                        return true;
                    return JurisdictionMatches(rule.State, jurisdiction, rule.RuleType);
                })
                .OrderByDescending(rule => string.IsNullOrWhiteSpace(rule.State) ? 0 : 1)
                .ThenByDescending(rule => rule.EffectiveFrom)
                .ToList();
            var match = candidates.FirstOrDefault();
            var conditionsJson = match?.ConditionsJson;
            if (match is not null && typeGroup.Key.Equals("TDS", StringComparison.OrdinalIgnoreCase) && candidates.Count > 1)
            {
                // Surface conflict count into conditions for the engine/runtime warning path.
                conditionsJson = MergeTdsConflictCount(match.ConditionsJson, candidates.Count);
            }
            selected.Add(match is null
                ? new StatutorySpec(typeGroup.Key, null, null, null, null, null, false)
                : new StatutorySpec(
                    match.RuleType,
                    match.State,
                    match.EmployeeRate,
                    match.FixedAmount,
                    match.MinSalary,
                    match.MaxSalary,
                    true,
                    match.EmployerRate,
                    match.DeductionMonths,
                    match.BandsCsv,
                    match.RuleCode,
                    match.PublicId,
                    StatutoryWageBases.Normalize(match.WageBaseType, match.RuleType),
                    StatutoryWageBases.ParseComponentCodes(match.WageComponentCodes),
                    match.EmployerFixedAmount,
                    match.ContributionType,
                    conditionsJson,
                    match.TaxRegime,
                    match.FinancialYear));
        }
        return (selected, warning);
    }

    static string? MergeTdsConflictCount(string? conditionsJson, int conflictCount)
    {
        try
        {
            var map = string.IsNullOrWhiteSpace(conditionsJson)
                ? new Dictionary<string, object?>()
                : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object?>>(conditionsJson) ?? [];
            map["conflictingRuleCount"] = conflictCount;
            return System.Text.Json.JsonSerializer.Serialize(map);
        }
        catch
        {
            return conditionsJson;
        }
    }

    static string? NormalizeJurisdiction(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var text = value.Trim().ToUpperInvariant();
        if (text is "TN" or "TAMIL NADU" or "TAMILNADU") return "TN";
        if (text is "IN" or "INDIA") return "IN";
        return text.Length <= 100 ? text : text[..100];
    }

    static bool JurisdictionMatches(string? ruleState, string? employeeJurisdiction, string ruleType)
    {
        var required = NormalizeJurisdiction(ruleState);
        if (required is null) return true;
        // Nation-wide India rules apply regardless of state.
        if (required is "IN" or "INDIA") return true;
        // State-specific rules (PT/LWF) require matching employee jurisdiction when known.
        if (employeeJurisdiction is null)
            return !ruleType.Equals("PT", StringComparison.OrdinalIgnoreCase)
                && !ruleType.Equals("LWF", StringComparison.OrdinalIgnoreCase);
        return required.Equals(employeeJurisdiction, StringComparison.OrdinalIgnoreCase)
            || employeeJurisdiction.Contains(required, StringComparison.OrdinalIgnoreCase)
            || required.Contains(employeeJurisdiction, StringComparison.OrdinalIgnoreCase);
    }

    async Task<List<ComponentLink>> ApplicableAsync(
        long companyId,
        long employeeId,
        long? structureId,
        List<ComponentLink> catalog,
        CancellationToken cancellationToken)
    {
        var person = await db.Employees.AsNoTracking()
            .Where(row => row.Id == employeeId && row.CompanyId == companyId && !row.IsDeleted)
            .Select(row => new { row.DepartmentId, row.EmploymentType, row.EmploymentStatus, row.EmployeeCategoryCode })
            .FirstOrDefaultAsync(cancellationToken);
        var categoryCatalog = await EmployeeCategoryCatalog.ListAsync(db, companyId, cancellationToken);
        var employeeCategories = EmployeeCategoryCatalog.ResolveForEmployee(
            person?.EmploymentType, person?.EmploymentStatus, categoryCatalog, person?.EmployeeCategoryCode);
        var componentIds = catalog.Select(row => row.Component.Id).ToList();
        var targets = componentIds.Count == 0
            ? []
            : await db.PayrollComponentTargets.AsNoTracking()
                .Where(row => row.CompanyId == companyId && componentIds.Contains(row.PayrollComponentId))
                .ToListAsync(cancellationToken);
        var byComponent = targets
            .Where(row => !row.TargetType.Equals(EmployeeCategoryCatalog.TargetType, StringComparison.OrdinalIgnoreCase))
            .GroupBy(row => row.PayrollComponentId)
            .ToDictionary(group => group.Key, group => (IReadOnlyCollection<long>)group.Select(row => row.TargetId).ToList());
        var categoryByComponent = targets
            .Where(row => row.TargetType.Equals(EmployeeCategoryCatalog.TargetType, StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(row.TargetKey))
            .GroupBy(row => row.PayrollComponentId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyCollection<string>)group
                    .Select(row => row.TargetKey!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList());
        var memberships = await db.EmployeeGroupMembers.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.EmployeeId == employeeId && !row.IsDeleted)
            .Select(row => row.EmployeeGroupId)
            .ToListAsync(cancellationToken);
        var groups = memberships.Count == 0
            ? new HashSet<long>()
            : (await db.EmployeeGroups.AsNoTracking()
                .Where(row => row.CompanyId == companyId && !row.IsDeleted && row.IsActive && memberships.Contains(row.Id))
                .Select(row => row.Id)
                .ToListAsync(cancellationToken)).ToHashSet();

        return catalog
            .Where(row => ComponentApplicability.Applies(
                row.Component.Applicability,
                byComponent.GetValueOrDefault(row.Component.Id) ?? [],
                employeeId,
                person?.DepartmentId,
                structureId,
                groups,
                categoryByComponent.GetValueOrDefault(row.Component.Id) ?? [],
                employeeCategories))
            .ToList();
    }

    static byte[]? DecodeLogo(string? logoBase64)
    {
        if (string.IsNullOrWhiteSpace(logoBase64)) return null;
        try
        {
            return Convert.FromBase64String(logoBase64);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    sealed record AssignmentComponent(Guid ComponentId, PayComponentSpec Spec);
    sealed record ComponentLink(PayrollComponent Component, SalaryStructureComponent? Link);
    sealed record IdentityRow(string IdentityType, string NumberEncrypted, string? NumberMasked);
}

public sealed record AssignmentLine(
    Guid ComponentId,
    string Code,
    string Name,
    string ComponentType,
    string FormulaType,
    decimal Amount,
    bool IncludeInGross);

public sealed record AssignmentPreview(
    bool EarningsMatchGross,
    decimal TotalEarnings,
    decimal TotalDeductions,
    decimal NetPay,
    IReadOnlyList<AssignmentLine> Lines,
    string? Warning = null);
