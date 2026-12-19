#nullable enable
using System.Text.Json;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities.GlobalPayroll;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using iTextSharp.text;
using iTextSharp.text.pdf;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Phase 14 — Payslips. Generated from Locked/Released run lines; tenant + employee access enforced.
/// </summary>
public interface IGlobalPayrollPayslipService
{
    Task<IReadOnlyList<GlobalPayrollPayslipListItemDto>> ListAsync(
        Guid? runId,
        Guid? employeePublicId,
        string? status,
        CancellationToken ct);

    Task<GlobalPayrollPayslipDetailDto> GetAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollPayslipListItemDto>> GenerateAsync(
        GenerateGlobalPayrollPayslipsDto dto,
        CancellationToken ct);

    Task<GlobalPayrollPayslipDetailDto> MarkReleasedAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollPayslipListItemDto>> ReleaseForRunAsync(Guid runId, CancellationToken ct);

    Task<(byte[] Content, string FileName, string ContentType)> DownloadPdfAsync(
        Guid id,
        CancellationToken ct);

    /// <summary>
    /// Builds the Release-style detailed PDF from an already-authorized payslip entity
    /// (used by My Payslips ESS so LE session scope is not required).
    /// </summary>
    (byte[] Content, string FileName, string ContentType) RenderDetailedPdf(GpPayslip payslip);
}

public sealed class GlobalPayrollPayslipService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    IGlobalPayrollPayslipTemplateService payslipTemplates) : IGlobalPayrollPayslipService
{
    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public async Task<IReadOnlyList<GlobalPayrollPayslipListItemDto>> ListAsync(
        Guid? runId,
        Guid? employeePublicId,
        string? status,
        CancellationToken ct)
    {
        try
        {
            var query = QueryPayslips().AsNoTracking().AsQueryable();

            Entities.Employee? self = null;
            try
            {
                self = await employees.TryAsync(ct);
            }
            catch
            {
                // Admin / non-employee principals may not resolve an employee row.
            }

            // Payroll viewers see company payslips; self-service employees only their own.
            if (!CanViewCompanyPayslips() && self is not null)
                query = query.Where(p => p.EmployeeId == self.Id);

            if (runId is Guid rid && rid != Guid.Empty)
            {
                var run = await LoadRunScopedAsync(rid, ct);
                query = query.Where(p => p.RunId == run.Id);
            }

            if (employeePublicId is Guid eid && eid != Guid.Empty)
            {
                if (!CanViewCompanyPayslips() && self is not null && self.PublicId != eid)
                    throw new UnauthorizedAccessException("Access denied: cannot view another employee's payslips.");
                query = query.Where(p => p.EmployeePublicId == eid);
            }

            if (!string.IsNullOrWhiteSpace(status))
                query = query.Where(p => p.Status == status.Trim());

            var rows = await query
                .OrderByDescending(p => p.PeriodStart)
                .ThenByDescending(p => p.CreatedDate)
                .Take(500)
                .ToListAsync(ct);

            if (rows.Count == 0)
                return Array.Empty<GlobalPayrollPayslipListItemDto>();

            var runIds = rows.Select(r => r.RunId).Distinct().ToList();
            var lineIds = rows.Select(r => r.RunLineId).Distinct().ToList();
            var leIds = rows.Select(r => r.LegalEntityId).Distinct().ToList();
            var runs = await GlobalPayrollTenantQuery.PayrollRuns(db, scope).AsNoTracking()
                .Where(r => runIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
            var lines = await GlobalPayrollTenantQuery.PayrollRunLines(db, scope).AsNoTracking()
                .Where(l => lineIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);
            var les = await GlobalPayrollTenantQuery.LegalEntities(db, scope).AsNoTracking()
                .Where(e => leIds.Contains(e.Id)).ToDictionaryAsync(e => e.Id, ct);

            return rows.Select(p =>
            {
                runs.TryGetValue(p.RunId, out var run);
                lines.TryGetValue(p.RunLineId, out var line);
                les.TryGetValue(p.LegalEntityId, out var le);
                return new GlobalPayrollPayslipListItemDto(
                    p.PublicId,
                    run?.PublicId ?? Guid.Empty,
                    line?.PublicId ?? Guid.Empty,
                    p.EmployeePublicId,
                    p.EmployeeId,
                    le?.PublicId ?? Guid.Empty,
                    le?.Name ?? string.Empty,
                    p.PeriodStart,
                    p.PeriodEnd,
                    p.CurrencyCode,
                    p.NetPay,
                    p.Version,
                    p.Status,
                    p.ReleasedAt,
                    p.CreatedDate,
                    le?.CountryCode,
                    line?.EmployeeCode,
                    line?.EmployeeName,
                    line?.Gross,
                    line?.Deductions);
            }).ToList();
        }
        catch (Exception ex) when (ex.Message.Contains("Invalid object name", StringComparison.OrdinalIgnoreCase)
                                   || ex.InnerException?.Message.Contains("Invalid object name", StringComparison.OrdinalIgnoreCase) == true)
        {
            // Schema patch may still be applying on first boot.
            return Array.Empty<GlobalPayrollPayslipListItemDto>();
        }
    }

    public async Task<GlobalPayrollPayslipDetailDto> GetAsync(Guid id, CancellationToken ct)
    {
        var payslip = await LoadAsync(id, ct, tracking: false);
        await EnsureEmployeeAccessAsync(payslip.EmployeeId, ct);
        return MapDetail(payslip);
    }

    public async Task<IReadOnlyList<GlobalPayrollPayslipListItemDto>> GenerateAsync(
        GenerateGlobalPayrollPayslipsDto dto,
        CancellationToken ct)
    {
        EnsureFinanceApprove();
        var run = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.PayrollRuns(db, scope),
                currentUser,
                r => r.LegalEntityId)
            .Include(r => r.LegalEntity)
            .Include(r => r.Lines.Where(l => !l.IsDeleted))
            .FirstOrDefaultAsync(r => r.PublicId == dto.RunId, ct)
            ?? throw new KeyNotFoundException("Payroll run not found.");

        GlobalPayrollTenantQuery.EnsureSameCompany(run.CompanyId, scope, "payroll run");
        LegalEntityScope.EnsureAuthorized(currentUser, run.CompanyId, run.LegalEntityId);

        if (!string.Equals(run.Status, "Locked", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(run.Status, "Released", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Payslips can only be generated from Locked or Released runs.");
        }

        var lines = run.Lines.Where(l => !l.IsDeleted).ToList();
        if (dto.RunLineIds is { Count: > 0 })
        {
            var wanted = dto.RunLineIds.ToHashSet();
            lines = lines.Where(l => wanted.Contains(l.PublicId)).ToList();
        }

        if (lines.Count == 0)
            throw new InvalidOperationException("No run lines selected for payslip generation.");

        var empIds = lines.Select(l => l.EmployeeId).Distinct().ToList();
        var empMeta = await db.Employees.IgnoreQueryFilters()
            .AsNoTracking()
            .Include(e => e.Designation)
            .Where(e => empIds.Contains(e.Id) && !e.IsDeleted)
            .ToDictionaryAsync(
                e => e.Id,
                e => new
                {
                    Designation = e.Designation?.Name,
                    JoinDate = e.JoinDate.ToString("M/d/yyyy"),
                },
                ct);

        var empProfiles = await GlobalPayrollTenantQuery.EmployeePayrollProfiles(db, scope)
            .AsNoTracking()
            .Where(p => empIds.Contains(p.EmployeeId) && p.Status != "Superseded")
            .OrderByDescending(p => p.EffectiveFrom)
            .ToListAsync(ct);
        var profileByEmpId = empProfiles
            .GroupBy(p => p.EmployeeId)
            .ToDictionary(g => g.Key, g => g.First());

        var created = new List<GpPayslip>();
        foreach (var line in lines)
        {
            var existing = await QueryPayslips()
                .Where(p => p.RunLineId == line.Id)
                .OrderByDescending(p => p.Version)
                .FirstOrDefaultAsync(ct);

            var nextVersion = (existing?.Version ?? 0) + 1;
            if (existing is not null && string.Equals(existing.Status, "Generated", StringComparison.OrdinalIgnoreCase))
            {
                // Soft-supersede prior generated (unreleased) version
                existing.IsDeleted = true;
                existing.ModifiedDate = DateTime.UtcNow;
                existing.ModifiedBy = scope.UserId;
            }

            var (earnings, deductions, employerContributions) = ParseComponentLines(line.BreakdownJson);
            if (earnings.Count == 0 && line.Gross != 0m)
                earnings.Add(new PayslipLineItem("GROSS", "Gross Earnings", line.Gross));
            if (deductions.Count == 0 && line.Deductions != 0m)
                deductions.Add(new PayslipLineItem("DED", "Total Deductions", line.Deductions));

            empMeta.TryGetValue(line.EmployeeId, out var meta);
            profileByEmpId.TryGetValue(line.EmployeeId, out var empProf);
            var isUaeRun = string.Equals(run.LegalEntity.CountryCode, "AE", StringComparison.OrdinalIgnoreCase);
            string? panNumber = null, uanNumber = null, esiNumber = null;
            string? emiratesId = null, iban = null, mohreNumber = null, nationality = null, bankName = null;
            if (!string.IsNullOrWhiteSpace(empProf?.FieldValuesJson))
            {
                try
                {
                    var fv = JsonSerializer.Deserialize<Dictionary<string, string?>>(empProf.FieldValuesJson);
                    if (fv is not null)
                    {
                        fv.TryGetValue("in.pan", out panNumber);
                        fv.TryGetValue("in.uan", out uanNumber);
                        fv.TryGetValue("in.esiNumber", out esiNumber);
                        fv.TryGetValue("ae.emiratesId", out emiratesId);
                        fv.TryGetValue("ae.iban", out iban);
                        fv.TryGetValue("ae.mohreNumber", out mohreNumber);
                        if (string.IsNullOrWhiteSpace(mohreNumber))
                            fv.TryGetValue("ae.laborCardNumber", out mohreNumber);
                        fv.TryGetValue("ae.nationality", out nationality);
                        fv.TryGetValue("payment.bankName", out bankName);
                    }
                }
                catch { /* ignore malformed JSON */ }
            }

            var content = new
            {
                demoBanner = "DEMO – NOT FOR PAYMENT OR LEGAL COMPLIANCE",
                countryCode = run.LegalEntity.CountryCode,
                employeeCode = line.EmployeeCode,
                employeeName = line.EmployeeName,
                designation = meta?.Designation,
                dateOfJoining = meta?.JoinDate,
                location = isUaeRun ? "Dubai, United Arab Emirates" : "Chennai",
                panNumber,
                uanNumber,
                esiNumber,
                emiratesId,
                iban,
                mohreNumber,
                nationality,
                bankName,
                earnings,
                deductions,
                employerContributions,
                attendanceSummary = run.AttendanceSnapshotJson,
                gross = line.Gross,
                totalDeductions = line.Deductions,
                net = line.Net,
                employerCost = line.EmployerCost,
                breakdown = line.BreakdownJson,
            };

            long? templateVersionId = null;
            if (run.ProfileId is long profileId)
            {
                templateVersionId = await GlobalPayrollTenantQuery.ConfigurationProfiles(db, scope)
                    .AsNoTracking()
                    .Where(p => p.Id == profileId)
                    .Select(p => p.PayslipTemplateVersionId)
                    .FirstOrDefaultAsync(ct);
            }

            var currency = run.LegalEntity.CurrencyCode;
            if (string.IsNullOrWhiteSpace(currency))
            {
                currency = string.Equals(run.LegalEntity.CountryCode, "AE", StringComparison.OrdinalIgnoreCase)
                    ? "AED"
                    : "INR";
            }

            var payslip = new GpPayslip
            {
                PublicId = Guid.NewGuid(),
                CompanyId = scope.CompanyId,
                RunId = run.Id,
                RunLineId = line.Id,
                EmployeeId = line.EmployeeId,
                EmployeePublicId = line.EmployeePublicId,
                LegalEntityId = run.LegalEntityId,
                PeriodStart = run.PeriodStart,
                PeriodEnd = run.PeriodEnd,
                CurrencyCode = currency,
                NetPay = line.Net,
                ContentJson = JsonSerializer.Serialize(content, JsonOptions),
                Version = nextVersion,
                TemplateVersionId = templateVersionId,
                Status = "Generated",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = scope.UserId,
            };
            db.GpPayslips.Add(payslip);
            created.Add(payslip);
        }

        await db.SaveChangesAsync(ct);

        // Persist placeholder PDF paths after IDs exist
        foreach (var p in created)
        {
            p.PdfPath = $"gp-payslips/{scope.CompanyId}/{p.PublicId:N}.pdf";
            p.ModifiedDate = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);

        return created.Select(p => new GlobalPayrollPayslipListItemDto(
            p.PublicId,
            run.PublicId,
            lines.First(l => l.Id == p.RunLineId).PublicId,
            p.EmployeePublicId,
            p.EmployeeId,
            run.LegalEntity.PublicId,
            run.LegalEntity.Name,
            p.PeriodStart,
            p.PeriodEnd,
            p.CurrencyCode,
            p.NetPay,
            p.Version,
            p.Status,
            p.ReleasedAt,
            p.CreatedDate)).ToList();
    }

    public async Task<GlobalPayrollPayslipDetailDto> MarkReleasedAsync(Guid id, CancellationToken ct)
    {
        EnsureFinanceApprove();
        var payslip = await LoadAsync(id, ct, tracking: true);
        if (string.Equals(payslip.Status, "Released", StringComparison.OrdinalIgnoreCase))
            return MapDetail(payslip);

        payslip.Status = "Released";
        payslip.ReleasedAt = DateTime.UtcNow;
        payslip.ModifiedDate = DateTime.UtcNow;
        payslip.ModifiedBy = scope.UserId;
        await db.SaveChangesAsync(ct);
        return MapDetail(payslip);
    }

    public async Task<IReadOnlyList<GlobalPayrollPayslipListItemDto>> ReleaseForRunAsync(
        Guid runId,
        CancellationToken ct)
    {
        EnsureFinanceApprove();
        var run = await LoadRunScopedAsync(runId, ct);

        if (!string.Equals(run.Status, "Locked", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(run.Status, "Released", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Only Locked or Released runs can release payslips.");
        }

        var existingCount = await QueryPayslips()
            .CountAsync(p => p.RunId == run.Id, ct);
        if (existingCount == 0)
        {
            await GenerateAsync(new GenerateGlobalPayrollPayslipsDto { RunId = runId }, ct);
        }

        var now = DateTime.UtcNow;
        var slips = await QueryPayslips()
            .Where(p => p.RunId == run.Id)
            .ToListAsync(ct);

        foreach (var slip in slips)
        {
            if (!string.Equals(slip.Status, "Released", StringComparison.OrdinalIgnoreCase))
            {
                slip.Status = "Released";
                slip.ReleasedAt = now;
                slip.ModifiedDate = now;
                slip.ModifiedBy = scope.UserId;
            }
        }

        if (string.Equals(run.Status, "Locked", StringComparison.OrdinalIgnoreCase))
        {
            run.Status = "Released";
            run.ModifiedDate = now;
            run.ModifiedBy = scope.UserId;
        }

        await db.SaveChangesAsync(ct);
        return await ListAsync(runId, null, null, ct);
    }

    public async Task<(byte[] Content, string FileName, string ContentType)> DownloadPdfAsync(
        Guid id,
        CancellationToken ct)
    {
        var payslip = await LoadAsync(id, ct, tracking: false);
        await EnsureEmployeeAccessAsync(payslip.EmployeeId, ct);

        // UAE / AED always use the Release Payslip detailed layout so admin Eye and PDF match.
        var isUae = string.Equals(payslip.CurrencyCode, "AED", StringComparison.OrdinalIgnoreCase)
            || string.Equals(payslip.LegalEntity?.CountryCode, "AE", StringComparison.OrdinalIgnoreCase);

        if (!isUae && payslip.TemplateVersionId is long templateVersionId)
        {
            var version = await GlobalPayrollTenantQuery.PayslipTemplateVersions(db, scope)
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == templateVersionId, ct);
            if (version is not null)
            {
                var layout = GlobalPayrollPayslipTemplateLayoutSerializer.ParseOrDefault(version.LayoutJson);
                var bound = BuildBoundValuesFromContent(payslip);
                var bytes = payslipTemplates.RenderPdf(layout, bound, payslip.CurrencyCode);
                var name = $"payslip-{payslip.EmployeePublicId:N}-{payslip.PeriodStart:yyyyMM}.pdf";
                return (bytes, name, "application/pdf");
            }
        }

        return RenderDetailedPdf(payslip);
    }

    public (byte[] Content, string FileName, string ContentType) RenderDetailedPdf(GpPayslip payslip)
    {
        var bytes = BuildDetailedPdf(payslip);
        var name = $"payslip-{payslip.EmployeePublicId:N}-{payslip.PeriodStart:yyyyMM}.pdf";
        return (bytes, name, "application/pdf");
    }

    sealed record PayslipLineItem(string Code, string Name, decimal Amount);

    static (List<PayslipLineItem> Earnings, List<PayslipLineItem> Deductions, List<PayslipLineItem> Employer)
        ParseComponentLines(string? breakdownJson)
    {
        var earnings = new List<PayslipLineItem>();
        var deductions = new List<PayslipLineItem>();
        var employer = new List<PayslipLineItem>();
        if (string.IsNullOrWhiteSpace(breakdownJson))
            return (earnings, deductions, employer);

        try
        {
            using var doc = JsonDocument.Parse(breakdownJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return (earnings, deductions, employer);

            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var code = item.TryGetProperty("code", out var c) ? c.GetString() ?? "" : "";
                var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? code : code;
                var amount = 0m;
                if (item.TryGetProperty("amount", out var a) && a.TryGetDecimal(out var amt))
                    amount = amt;
                if (string.IsNullOrWhiteSpace(code) || amount == 0m)
                    continue;

                var category = item.TryGetProperty("category", out var cat) ? cat.GetString() ?? "" : "";
                var phase = item.TryGetProperty("phase", out var ph) ? ph.GetString() ?? "" : "";
                if (category.Equals("Contribution", StringComparison.OrdinalIgnoreCase)
                    || phase.Equals("Employer", StringComparison.OrdinalIgnoreCase)
                    || code.EndsWith("_ER", StringComparison.OrdinalIgnoreCase))
                {
                    employer.Add(new PayslipLineItem(code, name, amount));
                }
                else if (category.Equals("Deduction", StringComparison.OrdinalIgnoreCase)
                         || category.Equals("Statutory", StringComparison.OrdinalIgnoreCase)
                         || phase is "PreTax" or "PostTax" or "Statutory")
                {
                    deductions.Add(new PayslipLineItem(code, name, amount));
                }
                else
                {
                    earnings.Add(new PayslipLineItem(code, name, amount));
                }
            }
        }
        catch (JsonException)
        {
            // Keep empty lists; caller falls back to gross/ded totals.
        }

        return (earnings, deductions, employer);
    }

    static Dictionary<string, string> BuildBoundValuesFromContent(GpPayslip payslip)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LegalEntity.Name"] = payslip.LegalEntity.Name,
            ["Employee.Code"] = payslip.EmployeePublicId.ToString("N")[..8].ToUpperInvariant(),
            ["PayrollRun.Period"] =
                $"{payslip.PeriodStart:dd-MMM-yyyy} – {payslip.PeriodEnd:dd-MMM-yyyy}",
            ["PayrollRun.Currency"] = payslip.CurrencyCode,
            ["PayrollTotals.NetPay"] = payslip.NetPay.ToString("0.####"),
        };

        try
        {
            using var doc = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(payslip.ContentJson) ? "{}" : payslip.ContentJson);
            if (doc.RootElement.TryGetProperty("net", out var net))
                values["PayrollTotals.NetPay"] = net.ToString();
            if (doc.RootElement.TryGetProperty("employerCost", out var er))
                values["EmployerContributions.EmployerCost"] = er.ToString();
            if (doc.RootElement.TryGetProperty("earnings", out var earnings)
                && earnings.ValueKind == JsonValueKind.Array)
            {
                var total = 0m;
                foreach (var item in earnings.EnumerateArray())
                {
                    if (item.TryGetProperty("code", out var code)
                        && item.TryGetProperty("amount", out var amount)
                        && amount.TryGetDecimal(out var amt))
                    {
                        values[$"Earnings.{code.GetString()}"] = amt.ToString("0.####");
                        total += amt;
                    }
                }

                values["Earnings.Total"] = total.ToString("0.####");
                values["PayrollTotals.GrossPay"] = total.ToString("0.####");
            }

            if (doc.RootElement.TryGetProperty("deductions", out var deductions)
                && deductions.ValueKind == JsonValueKind.Array)
            {
                var total = 0m;
                foreach (var item in deductions.EnumerateArray())
                {
                    if (item.TryGetProperty("code", out var code)
                        && item.TryGetProperty("amount", out var amount)
                        && amount.TryGetDecimal(out var amt))
                    {
                        values[$"EmployeeDeductions.{code.GetString()}"] = amt.ToString("0.####");
                        total += amt;
                    }
                }

                values["EmployeeDeductions.Total"] = total.ToString("0.####");
                values["PayrollTotals.TotalEmployeeDeductions"] = total.ToString("0.####");
            }
        }
        catch (JsonException)
        {
            // Keep minimal bound values from payslip columns.
        }

        return values;
    }

    IQueryable<GpPayslip> QueryPayslips() =>
        GlobalPayrollTenantQuery.ForSessionLegalEntity(
            GlobalPayrollTenantQuery.Payslips(db, scope),
            currentUser,
            p => p.LegalEntityId);

    async Task<GpPayrollRun> LoadRunScopedAsync(Guid runId, CancellationToken ct)
    {
        var run = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.PayrollRuns(db, scope),
                currentUser,
                r => r.LegalEntityId)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.PublicId == runId, ct)
            ?? throw new KeyNotFoundException("Payroll run not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(run.CompanyId, scope, "payroll run");
        LegalEntityScope.EnsureAuthorized(currentUser, run.CompanyId, run.LegalEntityId);
        return run;
    }

    async Task<GpPayslip> LoadAsync(Guid id, CancellationToken ct, bool tracking)
    {
        var query = QueryPayslips()
            .Include(p => p.LegalEntity)
            .Include(p => p.Run)
            .Include(p => p.RunLine)
            .Where(p => p.PublicId == id);
        if (!tracking)
            query = query.AsNoTracking();

        var payslip = await query.FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Payslip not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(payslip.CompanyId, scope, "payslip");
        LegalEntityScope.EnsureAuthorized(currentUser, payslip.CompanyId, payslip.LegalEntityId);
        return payslip;
    }

    async Task EnsureEmployeeAccessAsync(long employeeId, CancellationToken ct)
    {
        if (CanViewCompanyPayslips())
            return;
        var self = await employees.TryAsync(ct);
        if (self is null || self.Id != employeeId)
            throw new UnauthorizedAccessException("Access denied: cannot view another employee's payslip.");
    }

    bool CanViewCompanyPayslips() =>
        scope.IsSystemAdmin
        || scope.Permissions.Contains("global-payroll.view")
        || scope.Permissions.Contains("global-payroll.configure")
        || scope.Permissions.Contains(Permissions.GlobalPayroll.View)
        || scope.Permissions.Contains(Permissions.GlobalPayroll.Configure);

    void EnsureFinanceApprove()
    {
        if (currentUser.IsSystemAdmin || scope.IsSystemAdmin) return;
        if (currentUser.Permissions.Contains(Permissions.GlobalPayroll.FinanceApprove)
            || currentUser.Permissions.Contains("global-payroll.finance-approve")
            || scope.Permissions.Contains(Permissions.GlobalPayroll.FinanceApprove)
            || scope.Permissions.Contains("global-payroll.finance-approve"))
            return;
        throw new UnauthorizedAccessException(
            "Finance Approve permission is required to generate or release payslips.");
    }

    static GlobalPayrollPayslipListItemDto MapListItem(GpPayslip p) =>
        new(
            p.PublicId,
            p.Run.PublicId,
            p.RunLine.PublicId,
            p.EmployeePublicId,
            p.EmployeeId,
            p.LegalEntity.PublicId,
            p.LegalEntity.Name,
            p.PeriodStart,
            p.PeriodEnd,
            p.CurrencyCode,
            p.NetPay,
            p.Version,
            p.Status,
            p.ReleasedAt,
            p.CreatedDate);

    static GlobalPayrollPayslipDetailDto MapDetail(GpPayslip p) =>
        new(
            p.PublicId,
            p.Run.PublicId,
            p.RunLine.PublicId,
            p.EmployeePublicId,
            p.EmployeeId,
            p.LegalEntity.PublicId,
            p.LegalEntity.Name,
            p.PeriodStart,
            p.PeriodEnd,
            p.CurrencyCode,
            p.NetPay,
            p.ContentJson,
            p.PdfPath,
            p.Version,
            p.Status,
            p.ReleasedAt,
            p.CreatedDate,
            p.ModifiedDate);

    static byte[] BuildDetailedPdf(GpPayslip payslip)
    {
        using var ms = new MemoryStream();
        using var doc = new Document(PageSize.A4, 36, 36, 36, 36);
        PdfWriter.GetInstance(doc, ms);
        doc.Open();

        var isUae = string.Equals(payslip.CurrencyCode, "AED", StringComparison.OrdinalIgnoreCase);
        var currency = string.IsNullOrWhiteSpace(payslip.CurrencyCode) ? "AED" : payslip.CurrencyCode.ToUpperInvariant();

        var brandGold = new BaseColor(180, 134, 42);
        var darkText = new BaseColor(15, 23, 42);
        var mutedText = new BaseColor(100, 116, 139);
        var borderGray = new BaseColor(226, 232, 240);
        var softBg = new BaseColor(248, 250, 252);

        var brandFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 16, brandGold);
        var entityFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 11, darkText);
        var subFont = FontFactory.GetFont(FontFactory.HELVETICA, 8.5f, mutedText);
        var secFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 8.5f, mutedText);
        var labelFont = FontFactory.GetFont(FontFactory.HELVETICA, 9, mutedText);
        var valFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9, darkText);
        var bodyFont = FontFactory.GetFont(FontFactory.HELVETICA, 9, darkText);
        var totalFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 9.5f, darkText);
        var netLabelFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 10, mutedText);
        var netValFont = FontFactory.GetFont(FontFactory.HELVETICA_BOLD, 15, darkText);

        string? empCode = null;
        string? empName = null;
        string? designation = null;
        string? location = null;
        string? bankName = null;
        string? iban = null;
        string? emiratesId = null;
        string? mohreNumber = null;
        string? dateOfJoining = null;
        decimal workingDays = 30m;
        decimal presentDays = 30m;
        decimal leaveDays = 0m;
        var earnings = new List<PayslipLineItem>();
        var deductions = new List<PayslipLineItem>();
        var employer = new List<PayslipLineItem>();
        decimal? gross = null;
        decimal? totalDed = null;
        decimal? employerCost = null;
        try
        {
            using var json = JsonDocument.Parse(
                string.IsNullOrWhiteSpace(payslip.ContentJson) ? "{}" : payslip.ContentJson);
            var root = json.RootElement;
            if (root.TryGetProperty("employeeCode", out var ec)) empCode = ec.GetString();
            if (root.TryGetProperty("employeeName", out var en)) empName = en.GetString();
            if (root.TryGetProperty("designation", out var ds)) designation = ds.GetString();
            if (root.TryGetProperty("location", out var lc)) location = lc.GetString();
            if (root.TryGetProperty("bankName", out var bn)) bankName = bn.GetString();
            if (root.TryGetProperty("iban", out var ib)) iban = ib.GetString();
            if (root.TryGetProperty("emiratesId", out var eid)) emiratesId = eid.GetString();
            if (root.TryGetProperty("mohreNumber", out var mh)) mohreNumber = mh.GetString();
            if (root.TryGetProperty("dateOfJoining", out var doj)) dateOfJoining = doj.GetString();
            if (root.TryGetProperty("gross", out var g) && g.TryGetDecimal(out var gv)) gross = gv;
            if (root.TryGetProperty("totalDeductions", out var td) && td.TryGetDecimal(out var tdv))
                totalDed = tdv;
            if (root.TryGetProperty("employerCost", out var er) && er.TryGetDecimal(out var erv))
                employerCost = erv;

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
                        presentDays = pdv;
                    var paid = 0m;
                    var unpaid = 0m;
                    if ((attObj.TryGetProperty("paidLeaveDays", out var pld) || attObj.TryGetProperty("PaidLeaveDays", out pld))
                        && pld.TryGetDecimal(out var pldv))
                        paid = pldv;
                    if ((attObj.TryGetProperty("unpaidLeaveDays", out var uld) || attObj.TryGetProperty("UnpaidLeaveDays", out uld))
                        && uld.TryGetDecimal(out var uldv))
                        unpaid = uldv;
                    leaveDays = paid + unpaid;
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
                        // Ignore malformed attendance snapshot.
                    }
                }
                else
                {
                    ReadAttendance(att);
                }
            }

            void ReadArr(string prop, List<PayslipLineItem> target)
            {
                if (!root.TryGetProperty(prop, out var arr) || arr.ValueKind != JsonValueKind.Array)
                    return;
                foreach (var item in arr.EnumerateArray())
                {
                    var code = item.TryGetProperty("code", out var c) ? c.GetString() ?? "" : "";
                    var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? code : code;
                    if (item.TryGetProperty("amount", out var a) && a.TryGetDecimal(out var amt))
                        target.Add(new PayslipLineItem(code, name, amt));
                }
            }

            ReadArr("earnings", earnings);
            ReadArr("deductions", deductions);
            ReadArr("employerContributions", employer);
        }
        catch (JsonException)
        {
            // Fall through with totals only.
        }

        var grossTotal = gross ?? earnings.Sum(x => x.Amount);
        var dedTotal = totalDed ?? deductions.Sum(x => x.Amount);
        var legalEntityLabel = DisplayPayrollLegalEntityName(payslip.LegalEntity?.Code, payslip.LegalEntity?.Name);

        // 1. Header
        var headerTable = new PdfPTable(2) { WidthPercentage = 100 };
        headerTable.SetWidths([32f, 68f]);

        var leftHeader = new PdfPCell { Border = Rectangle.BOTTOM_BORDER, BorderColor = borderGray, PaddingBottom = 10 };
        leftHeader.AddElement(new Paragraph("AETRAM", brandFont));
        leftHeader.AddElement(new Paragraph($"Salary Statement - {payslip.PeriodStart:MMMM yyyy}", entityFont));
        leftHeader.AddElement(new Paragraph($"{payslip.PeriodStart:MMM dd, yyyy} - {payslip.PeriodEnd:MMM dd, yyyy}", subFont));

        var rightHeader = new PdfPCell { Border = Rectangle.BOTTOM_BORDER, BorderColor = borderGray, PaddingBottom = 10, HorizontalAlignment = Element.ALIGN_RIGHT };
        var entP = new Paragraph(legalEntityLabel, entityFont) { Alignment = Element.ALIGN_RIGHT };
        var addrP = new Paragraph(
            isUae ? "Business Bay, Bay Square, Building 4, Dubai, United Arab Emirates" : "India Operations",
            subFont) { Alignment = Element.ALIGN_RIGHT };
        var statusP = new Paragraph($"Status: {payslip.Status}  |  Currency: {currency}", subFont) { Alignment = Element.ALIGN_RIGHT };
        rightHeader.AddElement(entP);
        rightHeader.AddElement(addrP);
        rightHeader.AddElement(statusP);

        headerTable.AddCell(leftHeader);
        headerTable.AddCell(rightHeader);
        headerTable.SpacingAfter = 14;
        doc.Add(headerTable);

        // 2. Employee & Attendance/WPS Info Box
        var infoWrap = new PdfPTable(2) { WidthPercentage = 100, SpacingAfter = 14 };
        infoWrap.SetWidths([50f, 50f]);

        PdfPTable BuildKvTable(string heading, (string K, string V)[] rows)
        {
            var t = new PdfPTable(2) { WidthPercentage = 100 };
            t.SetWidths([45f, 55f]);
            var h = new PdfPCell(new Phrase(heading, secFont))
            {
                Colspan = 2,
                Border = Rectangle.NO_BORDER,
                PaddingBottom = 6
            };
            t.AddCell(h);
            foreach (var (k, v) in rows)
            {
                t.AddCell(new PdfPCell(new Phrase(k, labelFont)) { Border = Rectangle.NO_BORDER, PaddingTop = 2.5f, PaddingBottom = 2.5f });
                t.AddCell(new PdfPCell(new Phrase(v, valFont)) { Border = Rectangle.NO_BORDER, HorizontalAlignment = Element.ALIGN_RIGHT, PaddingTop = 2.5f, PaddingBottom = 2.5f });
            }
            return t;
        }

        var empRows = new[]
        {
            ("Employee Name", string.IsNullOrWhiteSpace(empName) ? payslip.EmployeePublicId.ToString() : empName),
            ("Employee ID", string.IsNullOrWhiteSpace(empCode) ? "-" : empCode),
            ("Designation", string.IsNullOrWhiteSpace(designation) ? "Employee" : designation),
            ("Emirate / Location", string.IsNullOrWhiteSpace(location) ? (isUae ? "Dubai, United Arab Emirates" : "India") : location),
            ("Date of Joining", string.IsNullOrWhiteSpace(dateOfJoining) ? "-" : dateOfJoining)
        };

        var attendanceLabel = leaveDays > 0
            ? $"{presentDays:0} / {workingDays:0} days · Leave: {leaveDays:0}"
            : $"{presentDays:0} / {workingDays:0} days";

        var payRows = isUae
            ? new[]
            {
                ("Emirates ID", string.IsNullOrWhiteSpace(emiratesId) ? "-" : emiratesId),
                ("MOHRE / Labor Card", string.IsNullOrWhiteSpace(mohreNumber) ? "-" : mohreNumber),
                ("IBAN (WPS Transfer)", string.IsNullOrWhiteSpace(iban) ? "-" : iban),
                ("Bank", string.IsNullOrWhiteSpace(bankName) ? "Emirates NBD" : bankName),
                ("Attendance (Worked / Working)", attendanceLabel)
            }
            : new[]
            {
                ("Payment Mode", "Bank Transfer"),
                ("Bank", string.IsNullOrWhiteSpace(bankName) ? "-" : bankName),
                ("Currency", currency),
                ("Status", payslip.Status),
                ("Version", $"v{payslip.Version}")
            };

        var leftInfoCell = new PdfPCell(BuildKvTable("EMPLOYEE INFORMATION", empRows))
        {
            BorderColor = borderGray,
            BackgroundColor = softBg,
            Padding = 10
        };
        var rightInfoCell = new PdfPCell(BuildKvTable(isUae ? "UAE WPS & ATTENDANCE DETAILS" : "STATUTORY & PAYROLL DETAILS", payRows))
        {
            BorderColor = borderGray,
            BackgroundColor = softBg,
            Padding = 10
        };
        infoWrap.AddCell(leftInfoCell);
        infoWrap.AddCell(rightInfoCell);
        doc.Add(infoWrap);

        // 3. Earnings & Deductions Side-by-Side
        PdfPTable BuildLineTable(string heading, IReadOnlyList<PayslipLineItem> items, string totalLabel, decimal totalVal)
        {
            var t = new PdfPTable(2) { WidthPercentage = 100 };
            t.SetWidths([65f, 35f]);

            t.AddCell(new PdfPCell(new Phrase(heading, secFont)) { Border = Rectangle.BOTTOM_BORDER, BorderColor = borderGray, PaddingBottom = 6 });
            t.AddCell(new PdfPCell(new Phrase($"AMOUNT ({currency})", secFont)) { Border = Rectangle.BOTTOM_BORDER, BorderColor = borderGray, HorizontalAlignment = Element.ALIGN_RIGHT, PaddingBottom = 6 });

            if (items.Count == 0)
            {
                t.AddCell(new PdfPCell(new Phrase(isUae && heading == "DEDUCTIONS" ? "Personal Income Tax (UAE)" : "None", bodyFont)) { Border = Rectangle.NO_BORDER, PaddingTop = 5, PaddingBottom = 5 });
                t.AddCell(new PdfPCell(new Phrase("0.00", bodyFont)) { Border = Rectangle.NO_BORDER, HorizontalAlignment = Element.ALIGN_RIGHT, PaddingTop = 5, PaddingBottom = 5 });
            }
            else
            {
                foreach (var line in items)
                {
                    t.AddCell(new PdfPCell(new Phrase(line.Name, bodyFont)) { Border = Rectangle.BOTTOM_BORDER, BorderColor = softBg, PaddingTop = 5, PaddingBottom = 5 });
                    t.AddCell(new PdfPCell(new Phrase($"{line.Amount:N2}", bodyFont)) { Border = Rectangle.BOTTOM_BORDER, BorderColor = softBg, HorizontalAlignment = Element.ALIGN_RIGHT, PaddingTop = 5, PaddingBottom = 5 });
                }
            }

            t.AddCell(new PdfPCell(new Phrase(totalLabel, totalFont)) { Border = Rectangle.TOP_BORDER, BorderColor = borderGray, PaddingTop = 7, PaddingBottom = 4 });
            t.AddCell(new PdfPCell(new Phrase($"{currency} {totalVal:N2}", totalFont)) { Border = Rectangle.TOP_BORDER, BorderColor = borderGray, HorizontalAlignment = Element.ALIGN_RIGHT, PaddingTop = 7, PaddingBottom = 4 });
            return t;
        }

        var breakdownWrap = new PdfPTable(2) { WidthPercentage = 100, SpacingAfter = 14 };
        breakdownWrap.SetWidths([50f, 50f]);
        breakdownWrap.AddCell(new PdfPCell(BuildLineTable("EARNINGS", earnings, "Total Earnings", grossTotal)) { BorderColor = borderGray, Padding = 10 });
        breakdownWrap.AddCell(new PdfPCell(BuildLineTable("DEDUCTIONS", deductions, "Total Deductions", dedTotal)) { BorderColor = borderGray, Padding = 10 });
        doc.Add(breakdownWrap);

        // 4. Net Pay Summary Box
        var netTable = new PdfPTable(2) { WidthPercentage = 100, SpacingAfter = 16 };
        netTable.SetWidths([50f, 50f]);
        netTable.AddCell(new PdfPCell(new Phrase("NET PAY", netLabelFont))
        {
            BorderColor = borderGray,
            BackgroundColor = softBg,
            VerticalAlignment = Element.ALIGN_MIDDLE,
            Padding = 12
        });
        netTable.AddCell(new PdfPCell(new Phrase($"{currency} {payslip.NetPay:N2}", netValFont))
        {
            BorderColor = borderGray,
            BackgroundColor = softBg,
            HorizontalAlignment = Element.ALIGN_RIGHT,
            VerticalAlignment = Element.ALIGN_MIDDLE,
            Padding = 12
        });
        doc.Add(netTable);

        // 5. Footer
        var footer = new Paragraph(
            isUae
                ? $"This is a computer-generated UAE WPS salary statement issued by {legalEntityLabel} and does not require a physical signature."
                : $"This is a computer-generated salary statement issued by {legalEntityLabel} and does not require a physical signature.",
            subFont)
        {
            Alignment = Element.ALIGN_CENTER
        };
        doc.Add(footer);

        doc.Close();
        return ms.ToArray();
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
}
