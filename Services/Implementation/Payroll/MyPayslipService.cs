using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Payroll.GlobalPayroll;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll;

/// <summary>
/// Released payslips for the signed-in employee from India V1 (rpt.vPayslipList)
/// and Global Payroll (gp.Payslip).
/// </summary>
public sealed class MyPayslipService(
    HrmsDbContext db,
    CurrentEmployeeResolver employees,
    PayrollCalculationCoordinator calculator,
    IGlobalPayrollPayslipService globalPayslips) : IMyPayslipService
{
    public async Task<IReadOnlyList<MyPayslipDto>> GetAsync(int year, CancellationToken cancellationToken)
    {
        var employee = await LinkedEmployeeAsync(cancellationToken);
        if (employee is null) return [];

        var company = await db.Companies.AsNoTracking()
            .Where(row => row.Id == employee.CompanyId)
            .Select(row => new { row.CurrencyCode })
            .FirstOrDefaultAsync(cancellationToken);
        var defaultLegal = await db.PayrollLegalEntities.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Id)
            .Select(row => new { row.CountryCode, row.CurrencyCode, row.Locale })
            .FirstOrDefaultAsync(cancellationToken);
        var template = await db.PayslipTemplates.AsNoTracking()
            .Where(row => row.CompanyId == employee.CompanyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault)
            .FirstOrDefaultAsync(cancellationToken);
        var look = PayslipAppearance.Parse(
            template?.HeaderJson,
            "",
            "",
            "",
            defaultLegal?.CountryCode,
            defaultLegal?.CurrencyCode ?? company?.CurrencyCode,
            defaultLegal?.Locale);

        List<MyPayslipDto> india = [];
        try
        {
            india = await (
                from view in db.VPayslipLists.AsNoTracking()
                join slip in db.Payslips.AsNoTracking() on view.PayslipId equals slip.Id
                where view.EmployeeId == employee.Id
                    && view.CompanyId == employee.CompanyId
                    && view.PayrollYear == year
                    && (view.Status == "Published" || view.Status == "Released")
                    && !slip.IsDeleted
                orderby view.PayrollMonth descending
                select new MyPayslipDto(
                    slip.PublicId,
                    view.PayrollYear ?? year,
                    view.PayrollMonth ?? 0,
                    Period(view.PayrollYear ?? year, view.PayrollMonth ?? 0),
                    view.GrossAmount,
                    view.TotalDeductions,
                    view.NetAmount,
                    view.Status == "Published" ? "Released" : view.Status,
                    view.EmployeeCode,
                    view.EmployeeName,
                    look.CurrencyCode,
                    look.Locale))
                .ToListAsync(cancellationToken);
        }
        catch
        {
            // India V1 payslip views may be unavailable for UAE-only tenants; keep Global Payroll rows.
            india = [];
        }

        // Match by EmployeeId, EmployeePublicId, or EmployeeCode (dump/import can leave
        // run-line IDs pointing at a twin row while Member login resolves the current employee).
        // Include Generated slips whose parent run is already Released. Prefer Released rows.
        var employeeCode = employee.EmployeeCode;
        var gpRows = await (
            from slip in db.GpPayslips.AsNoTracking()
            join line in db.GpPayrollRunLines.AsNoTracking() on slip.RunLineId equals line.Id
            join run in db.GpPayrollRuns.AsNoTracking() on slip.RunId equals run.Id
            where slip.CompanyId == employee.CompanyId
                && !slip.IsDeleted
                && !run.IsDeleted
                && slip.PeriodStart.Year == year
                && (slip.Status == "Released"
                    || (slip.Status == "Generated"
                        && run.Status == "Released"))
                && (slip.EmployeeId == employee.Id
                    || slip.EmployeePublicId == employee.PublicId
                    || line.EmployeeId == employee.Id
                    || line.EmployeePublicId == employee.PublicId
                    || (employeeCode != null
                        && employeeCode != ""
                        && line.EmployeeCode == employeeCode))
            orderby slip.PeriodStart descending, slip.Status == "Released" descending
            select new
            {
                slip.PublicId,
                slip.PeriodStart,
                slip.CurrencyCode,
                slip.NetPay,
                slip.Status,
                RunStatus = run.Status,
                line.EmployeeCode,
                line.EmployeeName,
                line.Gross,
                line.Deductions,
            })
            .ToListAsync(cancellationToken);

        var global = gpRows
            .GroupBy(row => row.PublicId)
            .Select(g => g.First())
            .Select(row =>
            {
                var visibleStatus =
                    string.Equals(row.Status, "Released", StringComparison.OrdinalIgnoreCase)
                    || (string.Equals(row.Status, "Generated", StringComparison.OrdinalIgnoreCase)
                        && string.Equals(row.RunStatus, "Released", StringComparison.OrdinalIgnoreCase))
                        ? "Released"
                        : row.Status;
                return new MyPayslipDto(
                    row.PublicId,
                    row.PeriodStart.Year,
                    row.PeriodStart.Month,
                    Period(row.PeriodStart.Year, row.PeriodStart.Month),
                    row.Gross,
                    row.Deductions,
                    row.NetPay,
                    visibleStatus,
                    row.EmployeeCode ?? "",
                    row.EmployeeName ?? "",
                    string.IsNullOrWhiteSpace(row.CurrencyCode) ? "AED" : row.CurrencyCode,
                    string.Equals(row.CurrencyCode, "AED", StringComparison.OrdinalIgnoreCase) ? "en-AE" : "en-IN");
            })
            .Where(row => string.Equals(row.Status, "Released", StringComparison.OrdinalIgnoreCase))
            .ToList();

        return india
            .Concat(global)
            .OrderByDescending(row => row.Year)
            .ThenByDescending(row => row.Month)
            .ToList();
    }

    public async Task<PayslipViewDto> GetDetailAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await LinkedEmployeeAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");

        var gp = await TryLoadReleasedGpPayslipAsync(id, employee.Id, employee.CompanyId, cancellationToken);
        if (gp is not null)
            return MapGlobalPayslipView(gp);

        var payslipId = await OwnedIndiaPayslipIdAsync(id, employee, cancellationToken);
        return await calculator.ViewAsync(payslipId, employee.CompanyId, cancellationToken);
    }

    public async Task<MyPayslipFile> DownloadAsync(Guid id, CancellationToken cancellationToken)
    {
        var employee = await LinkedEmployeeAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");

        var gp = await TryLoadReleasedGpPayslipAsync(id, employee.Id, employee.CompanyId, cancellationToken);
        if (gp is not null)
        {
            // Ownership already verified — render Release-style PDF without admin LE session scope.
            var (content, fileName, contentType) = globalPayslips.RenderDetailedPdf(gp);
            return new MyPayslipFile(content, fileName, contentType);
        }

        var payslipId = await OwnedIndiaPayslipIdAsync(id, employee, cancellationToken);
        var row = await db.VPayslipLists.AsNoTracking()
            .Where(item => item.PayslipId == payslipId && item.EmployeeId == employee.Id)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("Payslip was not found.");
        var classicName = $"Payslip-{Safe(row.EmployeeCode)}-{Period(row.PayrollYear ?? 0, row.PayrollMonth ?? 0)}.pdf";
        var document = await calculator.DocumentAsync(payslipId, employee.CompanyId, cancellationToken);
        var file = new MyPayslipFile(PayslipPdfBuilder.Build(document), classicName, "application/pdf");
        var tracked = await db.Payslips.FirstOrDefaultAsync(
            item => item.Id == payslipId && item.CompanyId == employee.CompanyId && !item.IsDeleted,
            cancellationToken);
        if (tracked is not null && tracked.FirstViewedDate is null)
        {
            tracked.FirstViewedDate = DateTime.UtcNow;
            tracked.ModifiedDate = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
        return file;
    }

    async Task<long> OwnedIndiaPayslipIdAsync(Guid id, EmployeeLink employee, CancellationToken cancellationToken)
    {
        var payslipId = await db.Payslips.AsNoTracking()
            .Where(row => row.PublicId == id && !row.IsDeleted && row.CompanyId == employee.CompanyId && (row.Status == "Published" || row.Status == "Released"))
            .Select(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (payslipId == 0) throw new KeyNotFoundException("Payslip was not found.");
        var owned = await db.VPayslipLists.AsNoTracking()
            .AnyAsync(item => item.PayslipId == payslipId && item.EmployeeId == employee.Id, cancellationToken);
        if (!owned) throw new KeyNotFoundException("Payslip was not found.");
        return payslipId;
    }

    async Task<GpPayslip?> TryLoadReleasedGpPayslipAsync(
        Guid id,
        long employeeId,
        long companyId,
        CancellationToken cancellationToken)
    {
        var employee = await LinkedEmployeeAsync(cancellationToken);
        if (employee is null) return null;

        var code = employee.EmployeeCode;
        return await db.GpPayslips.AsNoTracking()
            .Include(p => p.LegalEntity)
            .Include(p => p.RunLine)
            .Include(p => p.Run)
            .FirstOrDefaultAsync(
                p => p.PublicId == id
                     && !p.IsDeleted
                     && p.CompanyId == companyId
                     && (p.Status == "Released"
                         || (p.Status == "Generated"
                             && p.Run != null
                             && p.Run.Status == "Released"))
                     && (p.EmployeeId == employeeId
                         || p.EmployeePublicId == employee.PublicId
                         || (p.RunLine != null && (
                             p.RunLine.EmployeeId == employeeId
                             || p.RunLine.EmployeePublicId == employee.PublicId
                             || (code != null
                                 && code != ""
                                 && p.RunLine.EmployeeCode == code)))),
                cancellationToken);
    }

    static PayslipViewDto MapGlobalPayslipView(GpPayslip payslip)
    {
        var year = payslip.PeriodStart.Year;
        var month = payslip.PeriodStart.Month;
        var currency = string.IsNullOrWhiteSpace(payslip.CurrencyCode) ? "AED" : payslip.CurrencyCode;
        var isUae = currency.Equals("AED", StringComparison.OrdinalIgnoreCase);
        var locale = isUae ? "en-AE" : "en-IN";
        var country = payslip.LegalEntity?.CountryCode
            ?? (isUae ? "AE" : "IN");

        string empCode = payslip.RunLine?.EmployeeCode ?? "";
        string empName = payslip.RunLine?.EmployeeName ?? "";
        string designation = "";
        string location = payslip.LegalEntity?.Name ?? "";
        string? department = null;
        string? bankName = null;
        string? iban = null;
        string joinDate = "";
        string? emiratesId = null;
        string? mohreNumber = null;
        decimal workingDays = 0;
        decimal daysWorked = 0;
        decimal leaveDays = 0;
        decimal lateDays = 0;
        decimal paidLeaveDays = 0;
        decimal nightShiftDays = 0;
        decimal gross = payslip.RunLine?.Gross ?? 0m;
        decimal deductions = payslip.RunLine?.Deductions ?? 0m;
        var earnings = new List<PayslipLineViewDto>();
        var deductionLines = new List<PayslipLineViewDto>();
        var employerLines = new List<PayslipLineViewDto>();
        var contentJson = string.IsNullOrWhiteSpace(payslip.ContentJson) ? "{}" : payslip.ContentJson;

        try
        {
            using var doc = JsonDocument.Parse(contentJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("employeeCode", out var ec)) empCode = ec.GetString() ?? empCode;
            if (root.TryGetProperty("employeeName", out var en)) empName = en.GetString() ?? empName;
            if (root.TryGetProperty("designation", out var ds)) designation = ds.GetString() ?? "";
            if (root.TryGetProperty("location", out var lc)) location = lc.GetString() ?? location;
            if (root.TryGetProperty("department", out var dep)) department = dep.GetString();
            if (root.TryGetProperty("bankName", out var bn)) bankName = bn.GetString();
            if (root.TryGetProperty("iban", out var ib)) iban = ib.GetString();
            if (root.TryGetProperty("dateOfJoining", out var doj)) joinDate = doj.GetString() ?? "";
            if (root.TryGetProperty("emiratesId", out var eid)) emiratesId = eid.GetString();
            if (root.TryGetProperty("mohreNumber", out var mh)) mohreNumber = mh.GetString();
            if (root.TryGetProperty("gross", out var g) && g.TryGetDecimal(out var gv)) gross = gv;
            if (root.TryGetProperty("totalDeductions", out var td) && td.TryGetDecimal(out var tdv))
                deductions = tdv;

            if (root.TryGetProperty("attendanceSummary", out var att))
            {
                void ReadAttendance(JsonElement attObj)
                {
                    if (attObj.ValueKind != JsonValueKind.Object) return;
                    if ((attObj.TryGetProperty("workingDays", out var wd) || attObj.TryGetProperty("WorkingDays", out wd))
                        && wd.TryGetDecimal(out var wdv))
                        workingDays = wdv;
                    if ((attObj.TryGetProperty("presentDays", out var pd) || attObj.TryGetProperty("PresentDays", out pd))
                        && pd.TryGetDecimal(out var pdv))
                        daysWorked = pdv;
                    if ((attObj.TryGetProperty("paidLeaveDays", out var pld) || attObj.TryGetProperty("PaidLeaveDays", out pld))
                        && pld.TryGetDecimal(out var pldv))
                        paidLeaveDays = pldv;
                    if ((attObj.TryGetProperty("unpaidLeaveDays", out var uld) || attObj.TryGetProperty("UnpaidLeaveDays", out uld))
                        && uld.TryGetDecimal(out var uldv))
                        leaveDays = paidLeaveDays + uldv;
                    else
                        leaveDays = paidLeaveDays;
                    if ((attObj.TryGetProperty("lateDays", out var ld) || attObj.TryGetProperty("LateDays", out ld))
                        && ld.TryGetDecimal(out var ldv))
                        lateDays = ldv;
                    if ((attObj.TryGetProperty("nightShiftDays", out var nsd) || attObj.TryGetProperty("NightShiftDays", out nsd))
                        && nsd.TryGetDecimal(out var nsdv))
                        nightShiftDays = nsdv;
                }

                if (att.ValueKind == JsonValueKind.String)
                {
                    try
                    {
                        using var attDoc = JsonDocument.Parse(att.GetString() ?? "{}");
                        ReadAttendance(attDoc.RootElement);
                    }
                    catch (JsonException)
                    {
                        // Ignore malformed attendance.
                    }
                }
                else
                {
                    ReadAttendance(att);
                }
            }

            void ReadArr(string prop, string componentType, List<PayslipLineViewDto> target)
            {
                if (!root.TryGetProperty(prop, out var arr) || arr.ValueKind != JsonValueKind.Array)
                    return;
                foreach (var item in arr.EnumerateArray())
                {
                    var code = item.TryGetProperty("code", out var c) ? c.GetString() ?? "" : "";
                    var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? code : code;
                    var amount = 0m;
                    if (item.TryGetProperty("amount", out var a) && a.TryGetDecimal(out var amt))
                        amount = amt;
                    if (string.IsNullOrWhiteSpace(code) && amount == 0m) continue;
                    target.Add(new PayslipLineViewDto(code, name, componentType, amount));
                }
            }

            ReadArr("earnings", "Earning", earnings);
            ReadArr("deductions", "Deduction", deductionLines);
            ReadArr("employer", "Employer", employerLines);
            ReadArr("employerContributions", "Employer", employerLines);
        }
        catch (JsonException)
        {
            // Keep run-line totals when content JSON is incomplete.
        }

        if (earnings.Count == 0 && gross > 0)
            earnings.Add(new PayslipLineViewDto("GROSS", "Gross salary", "Earning", gross));
        if (deductionLines.Count == 0 && deductions > 0)
            deductionLines.Add(new PayslipLineViewDto("DED", "Deductions", "Deduction", deductions));

        var lines = earnings.Concat(deductionLines).ToList();
        var period = Period(year, month);
        var companyName = DisplayPayrollLegalEntityName(payslip.LegalEntity?.Code, payslip.LegalEntity?.Name);
        var identity = new List<PayslipIdentityFieldDto>();
        if (isUae)
        {
            identity.Add(new PayslipIdentityFieldDto("EMIRATES_ID", "Emirates ID", true, emiratesId));
            identity.Add(new PayslipIdentityFieldDto("MOHRE", "MOHRE / Labor Card", true, mohreNumber));
            identity.Add(new PayslipIdentityFieldDto("IBAN", "IBAN (WPS Transfer)", true, iban));
        }

        return new PayslipViewDto(
            payslip.PublicId,
            year,
            month,
            period,
            Brand: "AETRAM",
            CompanyName: companyName,
            CompanyAddress: isUae
                ? "Business Bay, Bay Square, Building 4, Dubai, United Arab Emirates"
                : "",
            CompanyPhone: "",
            Footer: isUae
                ? $"This is a computer-generated UAE WPS salary statement issued by {companyName}."
                : "Global Payroll · Released payslip",
            EmployeeCode: empCode,
            EmployeeName: empName,
            Designation: designation,
            Location: string.IsNullOrWhiteSpace(location) && isUae ? "Dubai, United Arab Emirates" : location,
            Pan: "",
            Uan: "",
            Esi: "",
            JoinDate: joinDate,
            WorkingDays: workingDays,
            DaysWorked: daysWorked,
            LeaveDays: leaveDays,
            LateDays: lateDays,
            PaidLeaveDays: paidLeaveDays,
            NightShiftDays: nightShiftDays,
            MasterSalary: gross,
            Lines: lines,
            GrossEarnings: gross,
            TotalDeductions: deductions,
            NetPay: payslip.NetPay,
            PasswordHint: "",
            Details: [],
            LogoBase64: null,
            EmployerLines: employerLines.Count > 0 ? employerLines : null,
            CurrencyCode: currency,
            Locale: locale,
            CountryCode: country,
            DocumentTitle: isUae
                ? $"Salary Statement · {payslip.PeriodStart:MMMM yyyy}"
                : $"Salary Slip for {period}",
            Department: department,
            BankName: bankName,
            BankAccountMasked: MaskIban(iban),
            IdentityFields: identity.Count > 0 ? identity : null,
            Sections: new PayslipSectionFlagsDto(
                ShowMasterSalaryColumn: true,
                ShowAttendanceBlock: isUae,
                ShowLopRow: false,
                ShowEmployerContributions: employerLines.Count > 0,
                ShowRuleVersions: false,
                ShowAmountInWords: false,
                ShowBankDetails: !string.IsNullOrWhiteSpace(bankName) || !string.IsNullOrWhiteSpace(iban),
                ShowSignatureBlock: false),
            ContentJson: contentJson,
            PeriodStart: payslip.PeriodStart,
            PeriodEnd: payslip.PeriodEnd,
            Source: "GlobalPayroll");
    }

    static string DisplayPayrollLegalEntityName(string? code, string? name)
    {
        if (!string.IsNullOrWhiteSpace(code)
            && code.Equals("AETRAM-AE", StringComparison.OrdinalIgnoreCase))
            return "AETRAM Business Solutions";
        if (!string.IsNullOrWhiteSpace(name)
            && name.Contains("Aetram Technologies UAE", StringComparison.OrdinalIgnoreCase))
            return "AETRAM Business Solutions";
        return string.IsNullOrWhiteSpace(name) ? "AETRAM" : name;
    }

    static string? MaskIban(string? iban)
    {
        if (string.IsNullOrWhiteSpace(iban) || iban.Length < 8) return iban;
        return $"{iban[..4]}****{iban[^4..]}";
    }

    async Task<EmployeeLink?> LinkedEmployeeAsync(CancellationToken cancellationToken)
    {
        var employee = await employees.TryAsync(cancellationToken);
        return employee is null
            ? null
            : new EmployeeLink(
                employee.Id,
                employee.CompanyId,
                employee.PublicId,
                employee.EmployeeCode);
    }

    sealed record EmployeeLink(long Id, long CompanyId, Guid PublicId, string? EmployeeCode);

    static string Period(int year, int month) => $"{year}-{month:00}";

    static string Safe(string value)
    {
        var text = string.IsNullOrWhiteSpace(value) ? "Employee" : value.Trim();
        foreach (var character in Path.GetInvalidFileNameChars())
            text = text.Replace(character, '-');
        return text;
    }
}
