#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Us;

public interface IUsFederalFitEngine
{
    Task<UsFitSourceInfoDto> GetSourceInfoAsync(CancellationToken ct);
    Task<UsFitTableConfigDto> SeedOfficial2026DraftAsync(CancellationToken ct);
    Task<IReadOnlyList<UsFitTableConfigDto>> ListTableSetsAsync(int? taxYear, CancellationToken ct);
    Task<UsFitTableConfigDto?> GetTableSetAsync(Guid publicId, CancellationToken ct);
    Task ApproveTableSetForUatAsync(Guid publicId, CancellationToken ct);
    Task<EmployeeFormW4Dto> UpsertW4Async(EmployeeFormW4Upsert request, long actorUserId, CancellationToken ct);
    Task<EmployeeFormW4Dto> SubmitW4Async(Guid publicId, EmployeeFormW4SubmitRequest request, long actorUserId, CancellationToken ct);
    Task<IReadOnlyList<EmployeeFormW4Dto>> ListW4Async(long employeeId, int? taxYear, CancellationToken ct);
    Task<EmployeeFormW4Dto?> GetW4Async(Guid publicId, CancellationToken ct);
    Task<IReadOnlyList<UsFitEarningTreatmentDto>> ListTreatmentsAsync(CancellationToken ct);
    Task UpsertTreatmentsAsync(IReadOnlyList<UsFitEarningTreatmentUpsert> items, CancellationToken ct);
    Task<UsFitCalculationResult> PreviewAsync(UsFitPreviewRequest request, CancellationToken ct);
}

public sealed class UsFitSourceInfoDto
{
    public string PublicationCode { get; set; } = "Pub15-T";
    public string PublicationVersion { get; set; } = UsIrs2026Pub15TTables.PublicationVersion;
    public string SourceUrl { get; set; } = UsIrs2026Pub15TTables.SourceUrl;
    public string PdfUrl { get; set; } = UsIrs2026Pub15TTables.PdfUrl;
    public string FormW4Url { get; set; } = "https://www.irs.gov/forms-pubs/about-form-w-4";
    public string Pub15Url { get; set; } = "https://www.irs.gov/publications/p15";
    public string RetrievedNote { get; set; } = UsIrs2026Pub15TTables.RetrievedNote;
    public bool AdapterIsActive { get; set; }
    public bool AdapterIsImplemented { get; set; }
    public string ScopeNote { get; set; } =
        "Federal income-tax withholding (FIT) only. FICA, FUTA, state/local tax are separate future stages. Live payroll not connected.";
}

public sealed class UsFitTableConfigDto
{
    public Guid PublicId { get; set; }
    public int TaxYear { get; set; }
    public string PublicationCode { get; set; } = "";
    public string PublicationVersion { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public string ApprovalStatus { get; set; } = "";
    public bool RequiresIrsReview { get; set; }
    public decimal StandardDeductionMfj { get; set; }
    public decimal StandardDeductionOther { get; set; }
    public decimal OptionalFlatSupplementalRatePercent { get; set; }
    public decimal MandatoryFlatSupplementalRatePercent { get; set; }
    public decimal? MandatoryFlatThresholdYtd { get; set; }
    public int ScheduleCount { get; set; }
    public string? Notes { get; set; }
}

public sealed class EmployeeFormW4Upsert
{
    public Guid? PublicId { get; set; }
    public long EmployeeId { get; set; }
    public int TaxYear { get; set; } = 2026;
    public string FormVersion { get; set; } = "2026";
    public string FilingStatus { get; set; } = UsFilingStatusCodes.SingleOrMfs;
    public bool MultipleJobsStep2 { get; set; }
    public decimal Step3CreditsAnnual { get; set; }
    public decimal Step4aOtherIncomeAnnual { get; set; }
    public decimal Step4bDeductionsAnnual { get; set; }
    public decimal Step4cExtraWithholdingPerPeriod { get; set; }
    public bool ClaimExemption { get; set; }
    public int? ExemptionTaxYear { get; set; }
    public bool IsNonresidentAlien { get; set; }
    public int? LegacyAllowances { get; set; }
    public string? SsnLast4 { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class EmployeeFormW4SubmitRequest
{
    public bool EmployeeCertified { get; set; }
    public bool PerjuryDeclarationAccepted { get; set; }
    public string? SignatureEvidenceRef { get; set; }
}

public sealed class EmployeeFormW4Dto
{
    public Guid PublicId { get; set; }
    public long EmployeeId { get; set; }
    public int TaxYear { get; set; }
    public string FormVersion { get; set; } = "";
    public string FilingStatus { get; set; } = "";
    public bool MultipleJobsStep2 { get; set; }
    public decimal Step3CreditsAnnual { get; set; }
    public decimal Step4aOtherIncomeAnnual { get; set; }
    public decimal Step4bDeductionsAnnual { get; set; }
    public decimal Step4cExtraWithholdingPerPeriod { get; set; }
    public bool ClaimExemption { get; set; }
    public int? ExemptionTaxYear { get; set; }
    public bool IsNonresidentAlien { get; set; }
    public string? SsnLast4Masked { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "";
    public bool EmployeeCertified { get; set; }
    public bool PerjuryDeclarationAccepted { get; set; }
    public Guid? SupersedesPublicId { get; set; }
    public string ElectronicProcessReviewFlag { get; set; } =
        "Electronic W-4 substitute process requires US payroll/legal review before production (IRS e-sub W-4 rules).";
}

public sealed class UsFitEarningTreatmentUpsert
{
    public string ComponentCode { get; set; } = "";
    public string TreatmentCode { get; set; } = "FitTaxable";
    public decimal? TaxablePercent { get; set; }
    public string? SourceReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class UsFitEarningTreatmentDto
{
    public Guid PublicId { get; set; }
    public string ComponentCode { get; set; } = "";
    public string TreatmentCode { get; set; } = "";
    public decimal? TaxablePercent { get; set; }
    public string? SourceReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string ApprovalStatus { get; set; } = "";
}

public sealed class UsFitPreviewRequest
{
    public long EmployeeId { get; set; }
    public Guid? TableSetPublicId { get; set; }
    public Guid? W4PublicId { get; set; }
    public bool UseDefaultNoFormW4 { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string PayFrequency { get; set; } = UsPayFrequencyCodes.Biweekly;
    public List<UsFitComponentAmountDto> Components { get; set; } = [];
    public decimal? OverrideFitTaxableWages { get; set; }
    public bool IsSupplemental { get; set; }
    public string? SupplementalMethod { get; set; }
    public decimal YtdSupplementalWages { get; set; }
    public bool PersistPreviewSnapshot { get; set; } = true;
    /// <summary>When true and no DB table set, uses in-memory official 2026 Draft fixture (sandbox only).</summary>
    public bool AllowOfficialFixtureFallback { get; set; } = true;
}

public sealed class UsFitComponentAmountDto
{
    public string ComponentCode { get; set; } = "";
    public decimal Amount { get; set; }
    public string TreatmentCode { get; set; } = "FitTaxable";
    public decimal? TaxablePercent { get; set; }
}

public sealed class UsFederalFitEngine(HrmsDbContext db, ICurrentUserCompanyScope scope) : IUsFederalFitEngine
{
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public Task<UsFitSourceInfoDto> GetSourceInfoAsync(CancellationToken ct) =>
        Task.FromResult(new UsFitSourceInfoDto
        {
            AdapterIsActive = false,
            AdapterIsImplemented = false
        });

    public async Task<UsFitTableConfigDto> SeedOfficial2026DraftAsync(CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var fixture = UsIrs2026Pub15TTables.CreateOfficialDraftConfig();
        var existing = await db.UsFitWithholdingTableSets
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.TaxYear == 2026
                && x.PublicationVersion == fixture.PublicationVersion
                && (x.CompanyId == null || x.CompanyId == companyId), ct);

        if (existing is not null)
            return MapTable(existing, fixture.Schedules.Count);

        var entity = new UsFitWithholdingTableSet
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            TaxYear = fixture.TaxYear,
            PublicationCode = fixture.PublicationCode,
            PublicationVersion = fixture.PublicationVersion,
            SourceUrl = fixture.SourceUrl,
            RetrievedAt = DateTime.UtcNow,
            ApprovalStatus = GlobalTaxRuleSetStatuses.Draft,
            RequiresIrsReview = true,
            StandardDeductionMfj = fixture.StandardDeductionMfj,
            StandardDeductionOther = fixture.StandardDeductionOther,
            LegacyAllowanceAmount = fixture.LegacyAllowanceAmount,
            OptionalFlatSupplementalRatePercent = fixture.OptionalFlatSupplementalRatePercent,
            MandatoryFlatSupplementalRatePercent = fixture.MandatoryFlatSupplementalRatePercent,
            MandatoryFlatThresholdYtd = fixture.MandatoryFlatThresholdYtd,
            TablesJson = JsonSerializer.Serialize(fixture.Schedules, JsonOptions),
            NraAdjustmentJson = JsonSerializer.Serialize(new
            {
                table1Legacy = fixture.NraTable1Legacy,
                table2Current = fixture.NraTable2Current
            }, JsonOptions),
            Notes = "Seeded from IRS Pub 15-T 2026 official tables. Requires IRS/payroll specialist approval before production. Draft — sandbox preview only.",
            CreatedDate = DateTime.UtcNow
        };
        db.UsFitWithholdingTableSets.Add(entity);
        await db.SaveChangesAsync(ct);
        return MapTable(entity, fixture.Schedules.Count);
    }

    public async Task<IReadOnlyList<UsFitTableConfigDto>> ListTableSetsAsync(int? taxYear, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var q = db.UsFitWithholdingTableSets.AsNoTracking()
            .Where(x => !x.IsDeleted && (x.CompanyId == null || x.CompanyId == companyId));
        if (taxYear is int y) q = q.Where(x => x.TaxYear == y);
        var rows = await q.OrderByDescending(x => x.TaxYear).ThenByDescending(x => x.CreatedDate).ToListAsync(ct);
        return rows.Select(r => MapTable(r, CountSchedules(r.TablesJson))).ToList();
    }

    public async Task<UsFitTableConfigDto?> GetTableSetAsync(Guid publicId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var row = await db.UsFitWithholdingTableSets.AsNoTracking()
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId
                && (x.CompanyId == null || x.CompanyId == companyId), ct);
        return row is null ? null : MapTable(row, CountSchedules(row.TablesJson));
    }

    public async Task ApproveTableSetForUatAsync(Guid publicId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var row = await db.UsFitWithholdingTableSets
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId && x.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("Table set not found for company.");
        if (row.ApprovalStatus is not (GlobalTaxRuleSetStatuses.Draft or "ApprovedForUat"))
            throw new InvalidOperationException($"Cannot mark UAT-approved from status '{row.ApprovalStatus}'.");
        row.ApprovalStatus = "ApprovedForUat";
        row.Notes = (row.Notes ?? "") + " | ApprovedForUat — still RequiresIrsReview; not production Active.";
        await db.SaveChangesAsync(ct);
    }

    public async Task<EmployeeFormW4Dto> UpsertW4Async(EmployeeFormW4Upsert request, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        ValidateW4Draft(request);

        EmployeeFormW4 entity;
        if (request.PublicId is Guid pid)
        {
            entity = await db.EmployeeFormW4s
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == pid && x.CompanyId == companyId, ct)
                ?? throw new InvalidOperationException("W-4 not found.");
            if (entity.Status is not ("Draft" or "Rejected"))
                throw new InvalidOperationException("Submitted/Accepted W-4 forms are immutable; create a superseding draft.");
        }
        else
        {
            entity = new EmployeeFormW4
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                CreatedBy = actorUserId,
                CreatedDate = DateTime.UtcNow,
                Status = "Draft"
            };
            db.EmployeeFormW4s.Add(entity);
        }

        ApplyW4Fields(entity, request);
        await db.SaveChangesAsync(ct);
        return MapW4(entity);
    }

    public async Task<EmployeeFormW4Dto> SubmitW4Async(Guid publicId, EmployeeFormW4SubmitRequest request, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        if (!request.EmployeeCertified || !request.PerjuryDeclarationAccepted)
            throw new InvalidOperationException("Employee certification and perjury declaration are required to submit Form W-4.");

        var entity = await db.EmployeeFormW4s
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId && x.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("W-4 not found.");
        if (entity.Status != "Draft")
            throw new InvalidOperationException("Only Draft W-4 can be submitted.");

        if (entity.ClaimExemption)
        {
            entity.ExemptionTaxYear ??= entity.TaxYear;
            if (entity.ExemptionTaxYear != entity.TaxYear)
                throw new InvalidOperationException("Exemption tax year must match the form tax year and does not carry forward.");
        }

        // Supersede prior Accepted forms for same employee/tax year when new form becomes effective.
        var prior = await db.EmployeeFormW4s
            .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == entity.EmployeeId
                && x.TaxYear == entity.TaxYear && x.Status == "Accepted" && x.Id != entity.Id)
            .ToListAsync(ct);
        foreach (var p in prior)
        {
            p.Status = "Superseded";
            p.EffectiveTo ??= entity.EffectiveFrom.AddDays(-1);
            entity.SupersedesPublicId ??= p.PublicId;
        }

        entity.EmployeeCertified = true;
        entity.PerjuryDeclarationAccepted = true;
        entity.SignatureEvidenceRef = request.SignatureEvidenceRef;
        entity.SubmittedAt = DateTime.UtcNow;
        entity.AcceptedAt = DateTime.UtcNow;
        entity.AcceptedBy = actorUserId;
        entity.Status = "Accepted";
        entity.SnapshotJson = JsonSerializer.Serialize(MapW4(entity), JsonOptions);
        await db.SaveChangesAsync(ct);
        return MapW4(entity);
    }

    public async Task<IReadOnlyList<EmployeeFormW4Dto>> ListW4Async(long employeeId, int? taxYear, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var q = db.EmployeeFormW4s.AsNoTracking()
            .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == employeeId);
        if (taxYear is int y) q = q.Where(x => x.TaxYear == y);
        var rows = await q.OrderByDescending(x => x.EffectiveFrom).ThenByDescending(x => x.CreatedDate).ToListAsync(ct);
        return rows.Select(MapW4).ToList();
    }

    public async Task<EmployeeFormW4Dto?> GetW4Async(Guid publicId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var row = await db.EmployeeFormW4s.AsNoTracking()
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId && x.CompanyId == companyId, ct);
        return row is null ? null : MapW4(row);
    }

    public async Task<IReadOnlyList<UsFitEarningTreatmentDto>> ListTreatmentsAsync(CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var rows = await db.UsFitEarningTreatments.AsNoTracking()
            .Where(x => !x.IsDeleted && x.CompanyId == companyId)
            .OrderBy(x => x.ComponentCode)
            .ToListAsync(ct);
        return rows.Select(MapTreatment).ToList();
    }

    public async Task UpsertTreatmentsAsync(IReadOnlyList<UsFitEarningTreatmentUpsert> items, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.ComponentCode))
                throw new InvalidOperationException("ComponentCode is required.");
            var existing = await db.UsFitEarningTreatments
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.CompanyId == companyId
                    && x.ComponentCode == item.ComponentCode && x.EffectiveFrom == item.EffectiveFrom, ct);
            if (existing is null)
            {
                existing = new UsFitEarningTreatment
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    ComponentCode = item.ComponentCode.Trim(),
                    CreatedDate = DateTime.UtcNow
                };
                db.UsFitEarningTreatments.Add(existing);
            }
            existing.TreatmentCode = item.TreatmentCode;
            existing.TaxablePercent = item.TaxablePercent;
            existing.SourceReference = item.SourceReference;
            existing.EffectiveFrom = item.EffectiveFrom;
            existing.EffectiveTo = item.EffectiveTo;
            existing.ApprovalStatus = GlobalTaxRuleSetStatuses.Draft;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<UsFitCalculationResult> PreviewAsync(UsFitPreviewRequest request, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var tables = await ResolveTablesAsync(request, companyId, ct);
        var w4 = await ResolveW4Async(request, companyId, ct);

        var components = request.Components.Select(c =>
            new UsFitWageComponent(c.ComponentCode, c.Amount, c.TreatmentCode, c.TaxablePercent)).ToList();

        var input = new UsFitCalculationInput(
            companyId,
            request.EmployeeId,
            request.PeriodStart,
            request.PeriodEnd,
            request.PayFrequency,
            w4,
            tables,
            components,
            request.OverrideFitTaxableWages,
            request.IsSupplemental,
            request.SupplementalMethod,
            request.YtdSupplementalWages,
            IsPreview: true);

        var result = UsFederalFitCalculator.Calculate(input);

        if (request.PersistPreviewSnapshot && !result.IsBlocked)
        {
            db.UsFitCalculationSnapshots.Add(new UsFitCalculationSnapshot
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                TaxYear = result.TaxYear,
                PayFrequency = result.PayFrequency,
                PeriodStart = request.PeriodStart,
                PeriodEnd = request.PeriodEnd,
                TableSetPublicId = result.TableSetPublicId,
                W4PublicId = w4.PublicId,
                IsPreview = true,
                PeriodWithholding = result.PeriodWithholding,
                TraceJson = JsonSerializer.Serialize(result.Trace, JsonOptions),
                ResultJson = JsonSerializer.Serialize(result, JsonOptions),
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }

        return result;
    }

    async Task<UsFitTableConfig> ResolveTablesAsync(UsFitPreviewRequest request, long companyId, CancellationToken ct)
    {
        UsFitWithholdingTableSet? row = null;
        if (request.TableSetPublicId is Guid tid)
        {
            row = await db.UsFitWithholdingTableSets.AsNoTracking()
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == tid
                    && (x.CompanyId == null || x.CompanyId == companyId), ct)
                ?? throw new InvalidOperationException("Withholding table set not found.");
        }
        else
        {
            row = await db.UsFitWithholdingTableSets.AsNoTracking()
                .Where(x => !x.IsDeleted && (x.CompanyId == null || x.CompanyId == companyId) && x.TaxYear == 2026)
                .OrderByDescending(x => x.CreatedDate)
                .FirstOrDefaultAsync(ct);
        }

        if (row is null)
        {
            if (!request.AllowOfficialFixtureFallback)
                throw new InvalidOperationException("No US FIT table set configured. Seed Official 2026 Draft first.");
            return UsIrs2026Pub15TTables.CreateOfficialDraftConfig();
        }

        return DeserializeTables(row);
    }

    async Task<UsFormW4Election> ResolveW4Async(UsFitPreviewRequest request, long companyId, CancellationToken ct)
    {
        if (request.UseDefaultNoFormW4)
        {
            return new UsFormW4Election(
                null, "2026", 2026, UsFilingStatusCodes.SingleOrMfs,
                false, 0, 0, 0, 0, false, null, false, null,
                IsDefaultNoForm: true, IsLegacy2019OrEarlier: false);
        }

        EmployeeFormW4? row = null;
        if (request.W4PublicId is Guid wid)
        {
            row = await db.EmployeeFormW4s.AsNoTracking()
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == wid && x.CompanyId == companyId
                    && x.EmployeeId == request.EmployeeId, ct)
                ?? throw new InvalidOperationException("W-4 not found for employee/company.");
        }
        else
        {
            row = await db.EmployeeFormW4s.AsNoTracking()
                .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == request.EmployeeId
                    && x.Status == "Accepted"
                    && x.EffectiveFrom <= request.PeriodEnd
                    && (x.EffectiveTo == null || x.EffectiveTo >= request.PeriodStart))
                .OrderByDescending(x => x.EffectiveFrom)
                .FirstOrDefaultAsync(ct);
        }

        if (row is null)
        {
            return new UsFormW4Election(
                null, "2026", request.PeriodEnd.Year, UsFilingStatusCodes.SingleOrMfs,
                false, 0, 0, 0, 0, false, null, false, null,
                IsDefaultNoForm: true, IsLegacy2019OrEarlier: false);
        }

        var legacy = string.Compare(row.FormVersion, "2020", StringComparison.Ordinal) < 0;
        return new UsFormW4Election(
            row.PublicId,
            row.FormVersion,
            row.TaxYear,
            row.FilingStatus,
            row.MultipleJobsStep2,
            row.Step3CreditsAnnual,
            row.Step4aOtherIncomeAnnual,
            row.Step4bDeductionsAnnual,
            row.Step4cExtraWithholdingPerPeriod,
            row.ClaimExemption,
            row.ExemptionTaxYear,
            row.IsNonresidentAlien,
            row.LegacyAllowances,
            IsDefaultNoForm: false,
            IsLegacy2019OrEarlier: legacy);
    }

    static UsFitTableConfig DeserializeTables(UsFitWithholdingTableSet row)
    {
        var schedules = JsonSerializer.Deserialize<List<UsPercentageMethodSchedule>>(row.TablesJson, JsonOptions)
            ?? [];
        var nra = JsonSerializer.Deserialize<NraBundle>(row.NraAdjustmentJson ?? "{}", JsonOptions);
        return new UsFitTableConfig(
            row.PublicId,
            row.TaxYear,
            row.PublicationCode,
            row.PublicationVersion,
            row.SourceUrl,
            row.ApprovalStatus,
            row.RequiresIrsReview,
            row.StandardDeductionMfj,
            row.StandardDeductionOther,
            row.LegacyAllowanceAmount,
            row.OptionalFlatSupplementalRatePercent,
            row.MandatoryFlatSupplementalRatePercent,
            row.MandatoryFlatThresholdYtd,
            schedules,
            nra?.Table1Legacy ?? [],
            nra?.Table2Current ?? []);
    }

    sealed class NraBundle
    {
        public List<UsNraAdjustmentRow> Table1Legacy { get; set; } = [];
        public List<UsNraAdjustmentRow> Table2Current { get; set; } = [];
    }

    static void ValidateW4Draft(EmployeeFormW4Upsert request)
    {
        if (request.EmployeeId <= 0) throw new InvalidOperationException("EmployeeId is required.");
        if (request.TaxYear < 2020) throw new InvalidOperationException("Use legacy form handling only with FormVersion < 2020.");
        var allowed = new[] { UsFilingStatusCodes.SingleOrMfs, UsFilingStatusCodes.MarriedFilingJointly, UsFilingStatusCodes.HeadOfHousehold };
        if (!allowed.Contains(request.FilingStatus))
            throw new InvalidOperationException($"FilingStatus must be one of: {string.Join(", ", allowed)}.");
        if (request.Step3CreditsAnnual < 0 || request.Step4aOtherIncomeAnnual < 0 || request.Step4bDeductionsAnnual < 0
            || request.Step4cExtraWithholdingPerPeriod < 0)
            throw new InvalidOperationException("W-4 Step 3/4 amounts cannot be negative.");
        if (request.ClaimExemption && request.ExemptionTaxYear is int ey && ey != request.TaxYear)
            throw new InvalidOperationException("Exemption does not carry forward; ExemptionTaxYear must equal form TaxYear.");
        if (!string.IsNullOrEmpty(request.SsnLast4) && (request.SsnLast4.Length != 4 || !request.SsnLast4.All(char.IsDigit)))
            throw new InvalidOperationException("SsnLast4 must be exactly 4 digits when provided. Full SSN is not stored.");
    }

    static void ApplyW4Fields(EmployeeFormW4 entity, EmployeeFormW4Upsert request)
    {
        entity.EmployeeId = request.EmployeeId;
        entity.TaxYear = request.TaxYear;
        entity.FormVersion = request.FormVersion;
        entity.FilingStatus = request.FilingStatus;
        entity.MultipleJobsStep2 = request.MultipleJobsStep2;
        entity.Step3CreditsAnnual = request.Step3CreditsAnnual;
        entity.Step4aOtherIncomeAnnual = request.Step4aOtherIncomeAnnual;
        entity.Step4bDeductionsAnnual = request.Step4bDeductionsAnnual;
        entity.Step4cExtraWithholdingPerPeriod = request.Step4cExtraWithholdingPerPeriod;
        entity.ClaimExemption = request.ClaimExemption;
        entity.ExemptionTaxYear = request.ClaimExemption ? (request.ExemptionTaxYear ?? request.TaxYear) : null;
        entity.IsNonresidentAlien = request.IsNonresidentAlien;
        entity.LegacyAllowances = request.LegacyAllowances;
        entity.SsnLast4 = string.IsNullOrWhiteSpace(request.SsnLast4) ? null : request.SsnLast4;
        entity.EffectiveFrom = request.EffectiveFrom;
        entity.EffectiveTo = request.EffectiveTo;
    }

    static UsFitTableConfigDto MapTable(UsFitWithholdingTableSet row, int scheduleCount) => new()
    {
        PublicId = row.PublicId,
        TaxYear = row.TaxYear,
        PublicationCode = row.PublicationCode,
        PublicationVersion = row.PublicationVersion,
        SourceUrl = row.SourceUrl,
        ApprovalStatus = row.ApprovalStatus,
        RequiresIrsReview = row.RequiresIrsReview,
        StandardDeductionMfj = row.StandardDeductionMfj,
        StandardDeductionOther = row.StandardDeductionOther,
        OptionalFlatSupplementalRatePercent = row.OptionalFlatSupplementalRatePercent,
        MandatoryFlatSupplementalRatePercent = row.MandatoryFlatSupplementalRatePercent,
        MandatoryFlatThresholdYtd = row.MandatoryFlatThresholdYtd,
        ScheduleCount = scheduleCount,
        Notes = row.Notes
    };

    static EmployeeFormW4Dto MapW4(EmployeeFormW4 row) => new()
    {
        PublicId = row.PublicId,
        EmployeeId = row.EmployeeId,
        TaxYear = row.TaxYear,
        FormVersion = row.FormVersion,
        FilingStatus = row.FilingStatus,
        MultipleJobsStep2 = row.MultipleJobsStep2,
        Step3CreditsAnnual = row.Step3CreditsAnnual,
        Step4aOtherIncomeAnnual = row.Step4aOtherIncomeAnnual,
        Step4bDeductionsAnnual = row.Step4bDeductionsAnnual,
        Step4cExtraWithholdingPerPeriod = row.Step4cExtraWithholdingPerPeriod,
        ClaimExemption = row.ClaimExemption,
        ExemptionTaxYear = row.ExemptionTaxYear,
        IsNonresidentAlien = row.IsNonresidentAlien,
        SsnLast4Masked = string.IsNullOrEmpty(row.SsnLast4) ? null : $"***-**-{row.SsnLast4}",
        EffectiveFrom = row.EffectiveFrom,
        EffectiveTo = row.EffectiveTo,
        Status = row.Status,
        EmployeeCertified = row.EmployeeCertified,
        PerjuryDeclarationAccepted = row.PerjuryDeclarationAccepted,
        SupersedesPublicId = row.SupersedesPublicId
    };

    static UsFitEarningTreatmentDto MapTreatment(UsFitEarningTreatment row) => new()
    {
        PublicId = row.PublicId,
        ComponentCode = row.ComponentCode,
        TreatmentCode = row.TreatmentCode,
        TaxablePercent = row.TaxablePercent,
        SourceReference = row.SourceReference,
        EffectiveFrom = row.EffectiveFrom,
        EffectiveTo = row.EffectiveTo,
        ApprovalStatus = row.ApprovalStatus
    };

    static int CountSchedules(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<UsPercentageMethodSchedule>>(json, JsonOptions)?.Count ?? 0;
        }
        catch { return 0; }
    }
}
