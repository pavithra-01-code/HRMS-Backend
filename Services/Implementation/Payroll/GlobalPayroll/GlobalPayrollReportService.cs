#nullable enable
using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Hrms.DBContext;
using Hrms.Models.Payroll.GlobalPayrollHub;
using Hrms.Services.Implementation.Payroll.GlobalTax;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalPayroll;

/// <summary>
/// Phase 15 — Reports &amp; Audit. Register export, variance, audit trail, calculation traces.
/// </summary>
public interface IGlobalPayrollReportService
{
    Task<GlobalPayrollRegisterDto> GetRegisterAsync(Guid runId, CancellationToken ct);

    Task<(byte[] Content, string FileName, string ContentType)> ExportRegisterAsync(
        Guid runId,
        string format,
        CancellationToken ct);

    Task<GlobalPayrollVarianceSummaryDto> GetVarianceSummaryAsync(Guid runId, CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollAuditTrailItemDto>> GetAuditTrailAsync(
        Guid? runId,
        int take,
        CancellationToken ct);

    Task<IReadOnlyList<GlobalPayrollCalculationTraceItemDto>> GetCalculationTracesAsync(
        Guid? runId,
        Guid? employeePublicId,
        DateOnly? periodStart,
        DateOnly? periodEnd,
        CancellationToken ct);
}

public sealed class GlobalPayrollReportService(
    HrmsDbContext db,
    ICurrentUserCompanyScope scope,
    ICurrentUserService currentUser) : IGlobalPayrollReportService
{
    public async Task<GlobalPayrollRegisterDto> GetRegisterAsync(Guid runId, CancellationToken ct)
    {
        var run = await LoadRunAsync(runId, ct);
        var lines = run.Lines.Where(l => !l.IsDeleted).OrderBy(l => l.EmployeeCode).ToList();
        return new GlobalPayrollRegisterDto(
            run.PublicId,
            run.LegalEntity.PublicId,
            run.LegalEntity.Name,
            run.PeriodStart,
            run.PeriodEnd,
            run.Status,
            run.EmployeeCount,
            run.TotalGross,
            run.TotalNet,
            run.TotalEmployerCost,
            lines.Select(l => new GlobalPayrollRegisterRowDto(
                l.PublicId,
                l.EmployeePublicId,
                l.EmployeeCode,
                l.EmployeeName,
                l.Gross,
                l.Deductions,
                l.Net,
                l.EmployerCost,
                l.Status)).ToList());
    }

    public async Task<(byte[] Content, string FileName, string ContentType)> ExportRegisterAsync(
        Guid runId,
        string format,
        CancellationToken ct)
    {
        var register = await GetRegisterAsync(runId, ct);
        var fmt = (format ?? "xlsx").Trim().ToLowerInvariant();
        if (fmt is "csv" or "text/csv")
        {
            var csv = BuildCsv(register);
            return (Encoding.UTF8.GetBytes(csv),
                $"payroll-register-{register.PeriodStart:yyyyMM}.csv",
                "text/csv");
        }

        var xlsx = BuildExcel(register);
        return (xlsx,
            $"payroll-register-{register.PeriodStart:yyyyMM}.xlsx",
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    public async Task<GlobalPayrollVarianceSummaryDto> GetVarianceSummaryAsync(
        Guid runId,
        CancellationToken ct)
    {
        var run = await LoadRunAsync(runId, ct);
        var lines = run.Lines.Where(l => !l.IsDeleted).ToList();
        var errorCount = lines.Count(l =>
            string.Equals(l.Status, "Error", StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrWhiteSpace(l.ErrorsJson));
        var notes = new List<string>();
        if (lines.Count == 0)
            notes.Add("Run has no employee lines.");
        if (errorCount > 0)
            notes.Add($"{errorCount} line(s) have calculation errors.");
        if (Math.Abs(run.TotalGross - lines.Sum(l => l.Gross)) > 0.01m)
            notes.Add("Header TotalGross differs from sum of line gross amounts.");
        if (Math.Abs(run.TotalNet - lines.Sum(l => l.Net)) > 0.01m)
            notes.Add("Header TotalNet differs from sum of line net amounts.");

        return new GlobalPayrollVarianceSummaryDto(
            run.PublicId,
            lines.Count,
            errorCount,
            run.TotalGross,
            lines.Sum(l => l.Deductions),
            run.TotalNet,
            run.TotalEmployerCost,
            lines.Count == 0 ? 0 : lines.Average(l => l.Net),
            lines.Count == 0 ? 0 : lines.Max(l => l.Gross),
            lines.Count == 0 ? 0 : lines.Min(l => l.Gross),
            notes);
    }

    public async Task<IReadOnlyList<GlobalPayrollAuditTrailItemDto>> GetAuditTrailAsync(
        Guid? runId,
        int take,
        CancellationToken ct)
    {
        take = Math.Clamp(take <= 0 ? 100 : take, 1, 500);
        var items = new List<GlobalPayrollAuditTrailItemDto>();

        long? runInternalId = null;
        if (runId is Guid rid && rid != Guid.Empty)
        {
            var run = await LoadRunAsync(rid, ct);
            runInternalId = run.Id;
        }

        var runActivities = GlobalPayrollTenantQuery.PayrollRunActivities(db, scope).AsNoTracking();
        if (runInternalId is long ridInternal)
            runActivities = runActivities.Where(a => a.RunId == ridInternal);

        items.AddRange(await runActivities
            .OrderByDescending(a => a.CreatedDate)
            .Take(take)
            .Select(a => new GlobalPayrollAuditTrailItemDto(
                a.PublicId,
                "PayrollRun",
                a.Action,
                a.Summary,
                a.CreatedDate,
                a.ActorUserId,
                null))
            .ToListAsync(ct));

        // Profile + formula activities (company-filtered) for broader audit view
        if (runInternalId is null)
        {
            items.AddRange(await GlobalPayrollTenantQuery.EmployeePayrollProfileActivities(db, scope)
                .AsNoTracking()
                .OrderByDescending(a => a.CreatedDate)
                .Take(take)
                .Select(a => new GlobalPayrollAuditTrailItemDto(
                    a.PublicId,
                    "EmployeePayrollProfile",
                    a.Action,
                    a.Summary,
                    a.CreatedDate,
                    a.ActorUserId,
                    null))
                .ToListAsync(ct));

            items.AddRange(await GlobalPayrollTenantQuery.FormulaActivities(db, scope)
                .AsNoTracking()
                .OrderByDescending(a => a.CreatedDate)
                .Take(take)
                .Select(a => new GlobalPayrollAuditTrailItemDto(
                    a.PublicId,
                    "PayrollFormula",
                    a.Action,
                    a.Summary,
                    a.CreatedDate,
                    a.ActorUserId,
                    null))
                .ToListAsync(ct));
        }

        return items
            .OrderByDescending(i => i.CreatedDate)
            .Take(take)
            .ToList();
    }

    public async Task<IReadOnlyList<GlobalPayrollCalculationTraceItemDto>> GetCalculationTracesAsync(
        Guid? runId,
        Guid? employeePublicId,
        DateOnly? periodStart,
        DateOnly? periodEnd,
        CancellationToken ct)
    {
        var query = GlobalPayrollTenantQuery.ForSessionLegalEntity(
            GlobalPayrollTenantQuery.PayrollCalculationResults(db, scope),
            currentUser,
            r => r.LegalEntityId).AsNoTracking();

        if (runId is Guid rid && rid != Guid.Empty)
        {
            var run = await LoadRunAsync(rid, ct);

            var calcIds = run.Lines
                .Where(l => l.CalculationResultId.HasValue)
                .Select(l => l.CalculationResultId!.Value)
                .Distinct()
                .ToList();

            query = query.Where(r =>
                calcIds.Contains(r.Id)
                || (r.PeriodStart == run.PeriodStart && r.PeriodEnd == run.PeriodEnd
                    && r.LegalEntityId == run.LegalEntityId));
        }

        if (employeePublicId is Guid eid && eid != Guid.Empty)
            query = query.Where(r => r.EmployeePublicId == eid);

        if (periodStart is DateOnly ps)
            query = query.Where(r => r.PeriodStart >= ps);

        if (periodEnd is DateOnly pe)
            query = query.Where(r => r.PeriodEnd <= pe);

        var rows = await query
            .OrderByDescending(r => r.CreatedDate)
            .Take(200)
            .ToListAsync(ct);

        return rows.Select(r => new GlobalPayrollCalculationTraceItemDto(
            r.PublicId,
            r.EmployeePublicId,
            r.EmployeeId,
            r.PeriodStart,
            r.PeriodEnd,
            r.Status,
            r.EngineVersion,
            r.Gross,
            r.NetPay,
            r.TraceJson,
            r.CreatedDate)).ToList();
    }

    async Task<Entities.GlobalPayroll.GpPayrollRun> LoadRunAsync(Guid runId, CancellationToken ct)
    {
        var run = await GlobalPayrollTenantQuery.ForSessionLegalEntity(
                GlobalPayrollTenantQuery.PayrollRuns(db, scope),
                currentUser,
                r => r.LegalEntityId)
            .AsNoTracking()
            .Include(r => r.LegalEntity)
            .Include(r => r.Lines.Where(l => !l.IsDeleted))
            .FirstOrDefaultAsync(r => r.PublicId == runId, ct)
            ?? throw new KeyNotFoundException("Payroll run not found.");
        GlobalPayrollTenantQuery.EnsureSameCompany(run.CompanyId, scope, "payroll run");
        LegalEntityScope.EnsureAuthorized(currentUser, run.CompanyId, run.LegalEntityId);
        return run;
    }

    static string BuildCsv(GlobalPayrollRegisterDto register)
    {
        var sb = new StringBuilder();
        sb.AppendLine("EmployeeCode,EmployeeName,EmployeePublicId,Gross,Deductions,Net,EmployerCost,Status");
        foreach (var row in register.Rows)
        {
            sb.Append(Escape(row.EmployeeCode)).Append(',')
                .Append(Escape(row.EmployeeName)).Append(',')
                .Append(row.EmployeePublicId).Append(',')
                .Append(row.Gross.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(row.Deductions.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(row.Net.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(row.EmployerCost.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Escape(row.Status)).AppendLine();
        }

        return sb.ToString();
    }

    static byte[] BuildExcel(GlobalPayrollRegisterDto register)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Register");
        sheet.Cell(1, 1).Value = "Legal entity";
        sheet.Cell(1, 2).Value = register.LegalEntityName;
        sheet.Cell(2, 1).Value = "Period";
        sheet.Cell(2, 2).Value = $"{register.PeriodStart:yyyy-MM-dd} – {register.PeriodEnd:yyyy-MM-dd}";
        sheet.Cell(3, 1).Value = "Status";
        sheet.Cell(3, 2).Value = register.Status;

        var headers = new[]
        {
            "EmployeeCode", "EmployeeName", "EmployeePublicId", "Gross", "Deductions", "Net",
            "EmployerCost", "Status",
        };
        for (var i = 0; i < headers.Length; i++)
            sheet.Cell(5, i + 1).Value = headers[i];

        var r = 6;
        foreach (var row in register.Rows)
        {
            sheet.Cell(r, 1).Value = row.EmployeeCode;
            sheet.Cell(r, 2).Value = row.EmployeeName;
            sheet.Cell(r, 3).Value = row.EmployeePublicId.ToString();
            sheet.Cell(r, 4).Value = row.Gross;
            sheet.Cell(r, 5).Value = row.Deductions;
            sheet.Cell(r, 6).Value = row.Net;
            sheet.Cell(r, 7).Value = row.EmployerCost;
            sheet.Cell(r, 8).Value = row.Status;
            r++;
        }

        sheet.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n'))
            return $"\"{value.Replace("\"", "\"\"")}\"";
        return value;
    }
}
