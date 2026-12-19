#nullable enable
using System.Text;
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.Mauritius;

public interface IMauritiusPayeEngine
{
    Task<MauritiusSourceInfoDto> GetSourceInfoAsync(CancellationToken ct);
    Task<MauritiusRuleConfigDto> SeedOfficial202627DraftAsync(CancellationToken ct);
    Task<IReadOnlyList<MauritiusRuleConfigDto>> ListRuleConfigsAsync(string? incomeYearCode, CancellationToken ct);
    Task ApproveRuleConfigForUatAsync(Guid publicId, CancellationToken ct);
    Task<MauritiusEdfDto> UpsertEdfAsync(MauritiusEdfUpsert request, long actorUserId, CancellationToken ct);
    Task<MauritiusEdfDto> SubmitEdfAsync(Guid publicId, bool employeeCertified, long actorUserId, CancellationToken ct);
    Task<IReadOnlyList<MauritiusEdfDto>> ListEdfAsync(long employeeId, string? incomeYearCode, CancellationToken ct);
    Task UpsertTreatmentsAsync(IReadOnlyList<MauritiusTreatmentUpsert> items, CancellationToken ct);
    Task<IReadOnlyList<MauritiusTreatmentDto>> ListTreatmentsAsync(CancellationToken ct);
    Task<MauritiusPayeCalculationResult> PreviewAsync(MauritiusPayePreviewRequest request, CancellationToken ct);
    Task<MauritiusReturnPreviewDto> PreviewMonthlyReturnAsync(MauritiusReturnPreviewRequest request, CancellationToken ct);
}

public sealed class MauritiusSourceInfoDto
{
    public string IncomeYearCode { get; set; } = MauritiusMra202627Config.IncomeYearCode;
    public string PayeSourceUrl { get; set; } = MauritiusMra202627Config.PayeSourceUrl;
    public string EdfFormUrl { get; set; } = MauritiusMra202627Config.EdfFormUrl;
    public string FairShareUrl { get; set; } = MauritiusMra202627Config.FairShareUrl;
    public string PayeGuideUrl { get; set; } = MauritiusMra202627Config.PayeGuideUrl;
    public string RetrievedNote { get; set; } = MauritiusMra202627Config.RetrievedNote;
    public bool AdapterIsActive { get; set; }
    public bool AdapterIsImplemented { get; set; }
    public string ScopeNote { get; set; } =
        "Mauritius PAYE only. CSG, NSF and HRDC are separate programs. Live payroll not connected. Fair Share is calculated separately from PAYE.";
}

public sealed class MauritiusRuleConfigDto
{
    public Guid PublicId { get; set; }
    public string IncomeYearCode { get; set; } = "";
    public DateOnly IncomeYearStart { get; set; }
    public DateOnly IncomeYearEnd { get; set; }
    public string SourceUrl { get; set; } = "";
    public string ApprovalStatus { get; set; } = "";
    public bool RequiresMraReview { get; set; }
    public decimal MonthlyExemptionThreshold { get; set; }
    public decimal FairShareMonthlyEmolumentThreshold { get; set; }
    public int BracketCount { get; set; }
    public string? Notes { get; set; }
}

public sealed class MauritiusEdfUpsert
{
    public Guid? PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string IncomeYearCode { get; set; } = MauritiusMra202627Config.IncomeYearCode;
    public bool IsResident { get; set; } = true;
    public bool IsDesignatedEdfEmployer { get; set; } = true;
    public string? NidLast4 { get; set; }
    public string? NcidLast4 { get; set; }
    public string? TanReference { get; set; }
    public int DependentCount { get; set; }
    public decimal? DependentDeductionOverride { get; set; }
    public decimal AdditionalRetiredOrDisabled { get; set; }
    public decimal AdditionalTertiaryEducation { get; set; }
    public decimal InterestReliefHousing { get; set; }
    public decimal MedicalInsuranceRelief { get; set; }
    public decimal SolarEnergyInvestment { get; set; }
    public decimal RainwaterHarvesting { get; set; }
    public decimal FastChargerInvestment { get; set; }
    public decimal CharitableDonation { get; set; }
    public decimal PersonalPensionContribution { get; set; }
    public decimal PrivateSchoolFees { get; set; }
    public decimal CarerDeduction { get; set; }
    public decimal OtherReliefsTotal { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class MauritiusEdfDto
{
    public Guid PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string IncomeYearCode { get; set; } = "";
    public bool IsResident { get; set; }
    public bool IsDesignatedEdfEmployer { get; set; }
    public string? NidMasked { get; set; }
    public string? NcidMasked { get; set; }
    public int DependentCount { get; set; }
    public decimal DependentDeductionAmount { get; set; }
    public decimal TotalReliefsClaimed { get; set; }
    public bool HasAnyClaim { get; set; }
    public string Status { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class MauritiusTreatmentUpsert
{
    public string ComponentCode { get; set; } = "";
    public string TreatmentCode { get; set; } = MauritiusPayeTreatmentCodes.TaxableEmolument;
    public string? SourceReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}

public sealed class MauritiusTreatmentDto
{
    public Guid PublicId { get; set; }
    public string ComponentCode { get; set; } = "";
    public string TreatmentCode { get; set; } = "";
    public string? SourceReference { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public string ApprovalStatus { get; set; } = "";
}

public sealed class MauritiusPayePreviewRequest
{
    public long EmployeeId { get; set; }
    public Guid? RuleConfigPublicId { get; set; }
    public Guid? EdfPublicId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public bool? IsResident { get; set; }
    public bool IsDailyPaid { get; set; }
    public bool IsDirectorFeesOnly { get; set; }
    public bool PreferOptionalFlatRate20 { get; set; }
    public bool BonusPaidSeparately { get; set; }
    public List<MauritiusComponentAmountDto> Components { get; set; } = [];
    public decimal PriorCumulativeEmoluments { get; set; }
    public decimal PriorCommittedPaye { get; set; }
    public bool PersistPreviewSnapshot { get; set; } = true;
    public bool AllowOfficialFixtureFallback { get; set; } = true;
}

public sealed class MauritiusComponentAmountDto
{
    public string ComponentCode { get; set; } = "";
    public decimal Amount { get; set; }
    public string TreatmentCode { get; set; } = MauritiusPayeTreatmentCodes.TaxableEmolument;
}

public sealed class MauritiusReturnPreviewRequest
{
    public int ReturnYear { get; set; }
    public int ReturnMonth { get; set; }
    public List<MauritiusReturnEmployeeRow> Employees { get; set; } = [];
}

public sealed class MauritiusReturnEmployeeRow
{
    public string FullName { get; set; } = "";
    public string? NidOrNcidLast4 { get; set; }
    public string? Tan { get; set; }
    public bool IsCitizen { get; set; } = true;
    public decimal EmolumentsExcludingTravellingAndBonus { get; set; }
    public decimal PayeWithheld { get; set; }
}

public sealed class MauritiusReturnPreviewDto
{
    public Guid PublicId { get; set; }
    public string IncomeYearCode { get; set; } = "";
    public int ReturnYear { get; set; }
    public int ReturnMonth { get; set; }
    public int RowCount { get; set; }
    public string CsvPreview { get; set; } = "";
    public IReadOnlyList<string> ValidationNotes { get; set; } = [];
    public string Disclaimer { get; set; } =
        "Preview only — not submitted to MRA. Validate against current official monthly PAYE return CSV specification before use. Do not store MRA credentials here.";
}

public sealed class MauritiusPayeEngine(HrmsDbContext db, ICurrentUserCompanyScope scope) : IMauritiusPayeEngine
{
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public Task<MauritiusSourceInfoDto> GetSourceInfoAsync(CancellationToken ct) =>
        Task.FromResult(new MauritiusSourceInfoDto { AdapterIsActive = false, AdapterIsImplemented = false });

    public async Task<MauritiusRuleConfigDto> SeedOfficial202627DraftAsync(CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var fixture = MauritiusMra202627Config.CreateOfficialDraftConfig();
        var existing = await db.MauritiusPayeRuleConfigs
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.IncomeYearCode == fixture.IncomeYearCode
                && (x.CompanyId == null || x.CompanyId == companyId), ct);
        if (existing is not null)
            return MapRule(existing, fixture.Brackets.Count);

        var entity = new MauritiusPayeRuleConfig
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            IncomeYearCode = fixture.IncomeYearCode,
            IncomeYearStart = fixture.IncomeYearStart,
            IncomeYearEnd = fixture.IncomeYearEnd,
            SourceUrl = fixture.SourceUrl,
            EdfSourceUrl = fixture.EdfSourceUrl,
            ApprovalStatus = GlobalTaxRuleSetStatuses.Draft,
            RequiresMraReview = true,
            MonthlyExemptionThreshold = fixture.MonthlyExemptionThreshold,
            DirectorFlatRatePercent = fixture.DirectorFlatRatePercent,
            DirectorOptionalRatePercent = fixture.DirectorOptionalRatePercent,
            MissingEdfFlatRatePercent = fixture.MissingEdfFlatRatePercent,
            MissingEdfOptionalRatePercent = fixture.MissingEdfOptionalRatePercent,
            FairShareAnnualThreshold = fixture.FairShareAnnualThreshold,
            FairShareMonthlyEmolumentThreshold = fixture.FairShareMonthlyEmolumentThreshold,
            FairShareRatePercent = fixture.FairShareRatePercent,
            FairShareEffectiveFrom = fixture.FairShareEffectiveFrom,
            FairShareEffectiveTo = fixture.FairShareEffectiveTo,
            BracketsJson = JsonSerializer.Serialize(fixture.Brackets, JsonOptions),
            DependentDeductionsJson = JsonSerializer.Serialize(fixture.DependentDeductions, JsonOptions),
            ReliefCapsJson = JsonSerializer.Serialize(fixture.ReliefCaps, JsonOptions),
            Notes = "Seeded from MRA IY 2026/27 sources. RequiresMraReview. Draft — sandbox only. Reconcile EDF 4-band schedule vs employers/paye 3-band summary before production.",
            CreatedDate = DateTime.UtcNow
        };
        db.MauritiusPayeRuleConfigs.Add(entity);
        await db.SaveChangesAsync(ct);
        return MapRule(entity, fixture.Brackets.Count);
    }

    public async Task<IReadOnlyList<MauritiusRuleConfigDto>> ListRuleConfigsAsync(string? incomeYearCode, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var q = db.MauritiusPayeRuleConfigs.AsNoTracking()
            .Where(x => !x.IsDeleted && (x.CompanyId == null || x.CompanyId == companyId));
        if (!string.IsNullOrWhiteSpace(incomeYearCode))
            q = q.Where(x => x.IncomeYearCode == incomeYearCode);
        var rows = await q.OrderByDescending(x => x.IncomeYearStart).ToListAsync(ct);
        return rows.Select(r => MapRule(r, CountBrackets(r.BracketsJson))).ToList();
    }

    public async Task ApproveRuleConfigForUatAsync(Guid publicId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var row = await db.MauritiusPayeRuleConfigs
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId && x.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("RuleConfig not found for company.");
        if (row.ApprovalStatus is not (GlobalTaxRuleSetStatuses.Draft or "ApprovedForUat"))
            throw new InvalidOperationException($"Cannot mark UAT-approved from status '{row.ApprovalStatus}'.");
        row.ApprovalStatus = "ApprovedForUat";
        row.Notes = (row.Notes ?? "") + " | ApprovedForUat — still RequiresMraReview; not production Active.";
        await db.SaveChangesAsync(ct);
    }

    public async Task<MauritiusEdfDto> UpsertEdfAsync(MauritiusEdfUpsert request, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        if (request.EmployeeId <= 0) throw new InvalidOperationException("EmployeeId is required.");
        if (!request.IsResident)
            throw new InvalidOperationException("Non-residents are not entitled to EDF reliefs — do not submit an EDF claim for reliefs.");

        ValidateLast4(request.NidLast4, nameof(request.NidLast4));
        ValidateLast4(request.NcidLast4, nameof(request.NcidLast4));

        var fixture = MauritiusMra202627Config.CreateOfficialDraftConfig();
        var depAmount = request.DependentDeductionOverride
            ?? MauritiusMra202627Config.DependentDeductionForCount(fixture.DependentDeductions, request.DependentCount);

        // Cap configured reliefs where caps are known
        var medical = Math.Min(request.MedicalInsuranceRelief, fixture.ReliefCaps.MedicalSelf + fixture.ReliefCaps.MedicalFirstDependent + 3 * fixture.ReliefCaps.MedicalOtherDependent);
        var donation = Math.Min(request.CharitableDonation, fixture.ReliefCaps.CharitableDonationMax);
        var pension = Math.Min(request.PersonalPensionContribution, fixture.ReliefCaps.PersonalPensionMax);
        var retired = Math.Min(request.AdditionalRetiredOrDisabled, fixture.ReliefCaps.RetiredOrDisabledAdditional);
        var carer = Math.Min(request.CarerDeduction, fixture.ReliefCaps.CarerDeduction);

        var total = depAmount + retired + request.AdditionalTertiaryEducation + request.InterestReliefHousing
            + medical + request.SolarEnergyInvestment + request.RainwaterHarvesting + request.FastChargerInvestment
            + donation + pension + request.PrivateSchoolFees + carer + request.OtherReliefsTotal;
        var hasClaim = total > 0;

        EmployeeMauritiusEdf entity;
        if (request.PublicId is Guid pid)
        {
            entity = await db.EmployeeMauritiusEdfs
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == pid && x.CompanyId == companyId, ct)
                ?? throw new InvalidOperationException("EDF not found.");
            if (entity.Status is not ("Draft" or "Rejected"))
                throw new InvalidOperationException("Submitted/Accepted EDF is immutable; create a superseding draft.");
        }
        else
        {
            entity = new EmployeeMauritiusEdf
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                CreatedBy = actorUserId,
                CreatedDate = DateTime.UtcNow,
                Status = "Draft"
            };
            db.EmployeeMauritiusEdfs.Add(entity);
        }

        entity.IncomeYearCode = request.IncomeYearCode;
        entity.IsResident = request.IsResident;
        entity.IsDesignatedEdfEmployer = request.IsDesignatedEdfEmployer;
        entity.NidLast4 = request.NidLast4;
        entity.NcidLast4 = request.NcidLast4;
        entity.TanReference = request.TanReference;
        entity.DependentCount = request.DependentCount;
        entity.DependentDeductionAmount = depAmount;
        entity.AdditionalRetiredOrDisabled = retired;
        entity.AdditionalTertiaryEducation = request.AdditionalTertiaryEducation;
        entity.InterestReliefHousing = request.InterestReliefHousing;
        entity.MedicalInsuranceRelief = medical;
        entity.SolarEnergyInvestment = request.SolarEnergyInvestment;
        entity.RainwaterHarvesting = request.RainwaterHarvesting;
        entity.FastChargerInvestment = request.FastChargerInvestment;
        entity.CharitableDonation = donation;
        entity.PersonalPensionContribution = pension;
        entity.PrivateSchoolFees = request.PrivateSchoolFees;
        entity.CarerDeduction = carer;
        entity.OtherReliefsTotal = request.OtherReliefsTotal;
        entity.TotalReliefsClaimed = total;
        entity.HasAnyClaim = hasClaim;
        entity.EffectiveFrom = request.EffectiveFrom;
        entity.EffectiveTo = request.EffectiveTo;
        await db.SaveChangesAsync(ct);
        return MapEdf(entity);
    }

    public async Task<MauritiusEdfDto> SubmitEdfAsync(Guid publicId, bool employeeCertified, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        if (!employeeCertified) throw new InvalidOperationException("Employee certification is required.");
        var entity = await db.EmployeeMauritiusEdfs
            .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == publicId && x.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("EDF not found.");
        if (entity.Status != "Draft") throw new InvalidOperationException("Only Draft EDF can be submitted.");
        if (!entity.HasAnyClaim || entity.TotalReliefsClaimed <= 0)
            throw new InvalidOperationException("EDF without any claim for reliefs is not valid (MRA) — treat as no EDF.");

        var prior = await db.EmployeeMauritiusEdfs
            .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == entity.EmployeeId
                && x.IncomeYearCode == entity.IncomeYearCode && x.Status == "Accepted" && x.Id != entity.Id)
            .ToListAsync(ct);
        foreach (var p in prior)
        {
            p.Status = "Superseded";
            p.EffectiveTo ??= entity.EffectiveFrom.AddDays(-1);
            entity.SupersedesPublicId ??= p.PublicId;
        }

        entity.EmployeeCertified = true;
        entity.SubmittedAt = DateTime.UtcNow;
        entity.AcceptedAt = DateTime.UtcNow;
        entity.AcceptedBy = actorUserId;
        entity.Status = "Accepted";
        entity.SnapshotJson = JsonSerializer.Serialize(MapEdf(entity), JsonOptions);
        await db.SaveChangesAsync(ct);
        return MapEdf(entity);
    }

    public async Task<IReadOnlyList<MauritiusEdfDto>> ListEdfAsync(long employeeId, string? incomeYearCode, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var q = db.EmployeeMauritiusEdfs.AsNoTracking()
            .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == employeeId);
        if (!string.IsNullOrWhiteSpace(incomeYearCode))
            q = q.Where(x => x.IncomeYearCode == incomeYearCode);
        var rows = await q.OrderByDescending(x => x.EffectiveFrom).ToListAsync(ct);
        return rows.Select(MapEdf).ToList();
    }

    public async Task UpsertTreatmentsAsync(IReadOnlyList<MauritiusTreatmentUpsert> items, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.ComponentCode))
                throw new InvalidOperationException("ComponentCode is required.");
            var existing = await db.MauritiusPayeEarningTreatments
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.CompanyId == companyId
                    && x.ComponentCode == item.ComponentCode && x.EffectiveFrom == item.EffectiveFrom, ct);
            if (existing is null)
            {
                existing = new MauritiusPayeEarningTreatment
                {
                    PublicId = Guid.NewGuid(),
                    CompanyId = companyId,
                    ComponentCode = item.ComponentCode.Trim(),
                    CreatedDate = DateTime.UtcNow
                };
                db.MauritiusPayeEarningTreatments.Add(existing);
            }
            existing.TreatmentCode = item.TreatmentCode;
            existing.SourceReference = item.SourceReference;
            existing.EffectiveFrom = item.EffectiveFrom;
            existing.EffectiveTo = item.EffectiveTo;
            existing.ApprovalStatus = GlobalTaxRuleSetStatuses.Draft;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<MauritiusTreatmentDto>> ListTreatmentsAsync(CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var rows = await db.MauritiusPayeEarningTreatments.AsNoTracking()
            .Where(x => !x.IsDeleted && x.CompanyId == companyId)
            .OrderBy(x => x.ComponentCode)
            .ToListAsync(ct);
        return rows.Select(r => new MauritiusTreatmentDto
        {
            PublicId = r.PublicId,
            ComponentCode = r.ComponentCode,
            TreatmentCode = r.TreatmentCode,
            SourceReference = r.SourceReference,
            EffectiveFrom = r.EffectiveFrom,
            ApprovalStatus = r.ApprovalStatus
        }).ToList();
    }

    public async Task<MauritiusPayeCalculationResult> PreviewAsync(MauritiusPayePreviewRequest request, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var rules = await ResolveRulesAsync(request, companyId, ct);
        var edf = await ResolveEdfAsync(request, companyId, ct);
        if (request.PreferOptionalFlatRate20)
            edf = edf with { PreferOptionalFlatRate20 = true };

        var components = request.Components
            .Select(c => new MauritiusWageComponent(c.ComponentCode, c.Amount, c.TreatmentCode))
            .ToList();
        var hasBonus = components.Any(c => c.TreatmentCode == MauritiusPayeTreatmentCodes.PrescribedBonus);

        var input = new MauritiusPayeCalculationInput(
            companyId,
            request.EmployeeId,
            request.PeriodStart,
            request.PeriodEnd,
            rules,
            edf,
            request.IsResident,
            request.IsDailyPaid,
            request.IsDirectorFeesOnly,
            request.PreferOptionalFlatRate20,
            hasBonus,
            request.BonusPaidSeparately,
            components,
            request.PriorCumulativeEmoluments,
            request.PriorCommittedPaye,
            0,
            IsPreview: true);

        var result = MauritiusPayeCalculator.Calculate(input);

        if (request.PersistPreviewSnapshot && !result.IsBlocked)
        {
            db.MauritiusPayeCalculationSnapshots.Add(new MauritiusPayeCalculationSnapshot
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                IncomeYearCode = result.IncomeYearCode,
                PeriodStart = request.PeriodStart,
                PeriodEnd = request.PeriodEnd,
                RuleConfigPublicId = result.RuleConfigPublicId,
                EdfPublicId = edf.PublicId,
                IsPreview = true,
                PeriodPaye = result.PeriodPaye,
                PeriodFairShare = result.PeriodFairShareWithholding,
                TraceJson = JsonSerializer.Serialize(result.Trace, JsonOptions),
                ResultJson = JsonSerializer.Serialize(result, JsonOptions),
                CreatedDate = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }

        return result;
    }

    public async Task<MauritiusReturnPreviewDto> PreviewMonthlyReturnAsync(MauritiusReturnPreviewRequest request, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        if (request.ReturnMonth is < 1 or > 12) throw new InvalidOperationException("ReturnMonth must be 1–12.");
        var paymentDate = new DateOnly(request.ReturnYear, request.ReturnMonth, 15);
        var (iy, _, _) = MauritiusIncomeYear.Resolve(paymentDate);

        var notes = new List<string>
        {
            "Columns follow MRA monthly PAYE return fields described on employers/paye: full name; NIC/NCID/TAN; salary/wages/overtime/leave/other allowances excluding travelling and end-of-year bonus; tax withheld.",
            "Include ALL employees whether PAYE withheld or not.",
            "Verify latest official CSV specification on MRA e-services before filing. This preview is not an official submission."
        };

        var sb = new StringBuilder();
        sb.AppendLine("FullName,NID_or_NCID,TAN,EmolumentsExclTravellingAndBonus,PAYEWithheld");
        foreach (var row in request.Employees)
        {
            if (string.IsNullOrWhiteSpace(row.FullName))
                notes.Add("Row missing FullName.");
            if (row.IsCitizen && string.IsNullOrWhiteSpace(row.NidOrNcidLast4))
                notes.Add($"{row.FullName}: citizen should have NID (last-4 only stored in preview).");
            if (!row.IsCitizen && string.IsNullOrWhiteSpace(row.NidOrNcidLast4) && string.IsNullOrWhiteSpace(row.Tan))
                notes.Add($"{row.FullName}: non-citizen needs NCID or TAN.");
            var id = row.NidOrNcidLast4 is { Length: > 0 } ? $"****{row.NidOrNcidLast4}" : "";
            sb.AppendLine($"{Escape(row.FullName)},{id},{Escape(row.Tan ?? "")},{row.EmolumentsExcludingTravellingAndBonus:0.00},{row.PayeWithheld:0}");
        }

        var csv = sb.ToString();
        var entity = new MauritiusPayeReturnExport
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            ReturnYear = request.ReturnYear,
            ReturnMonth = request.ReturnMonth,
            IncomeYearCode = iy,
            IsPreview = true,
            RowCount = request.Employees.Count,
            CsvContent = csv,
            ValidationNotes = JsonSerializer.Serialize(notes, JsonOptions),
            CreatedDate = DateTime.UtcNow
        };
        db.MauritiusPayeReturnExports.Add(entity);
        await db.SaveChangesAsync(ct);

        return new MauritiusReturnPreviewDto
        {
            PublicId = entity.PublicId,
            IncomeYearCode = iy,
            ReturnYear = request.ReturnYear,
            ReturnMonth = request.ReturnMonth,
            RowCount = request.Employees.Count,
            CsvPreview = csv,
            ValidationNotes = notes
        };
    }

    async Task<MauritiusPayeRuleSetConfig> ResolveRulesAsync(MauritiusPayePreviewRequest request, long companyId, CancellationToken ct)
    {
        MauritiusPayeRuleConfig? row = null;
        if (request.RuleConfigPublicId is Guid id)
        {
            row = await db.MauritiusPayeRuleConfigs.AsNoTracking()
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == id
                    && (x.CompanyId == null || x.CompanyId == companyId), ct)
                ?? throw new InvalidOperationException("RuleConfig not found.");
        }
        else
        {
            var (code, _, _) = MauritiusIncomeYear.Resolve(request.PeriodEnd);
            row = await db.MauritiusPayeRuleConfigs.AsNoTracking()
                .Where(x => !x.IsDeleted && x.IncomeYearCode == code && (x.CompanyId == null || x.CompanyId == companyId))
                .OrderByDescending(x => x.CreatedDate)
                .FirstOrDefaultAsync(ct);
        }

        if (row is null)
        {
            if (!request.AllowOfficialFixtureFallback)
                throw new InvalidOperationException("No Mauritius PAYE RuleConfig — seed Official IY2026-27 Draft first.");
            return MauritiusMra202627Config.CreateOfficialDraftConfig();
        }

        return DeserializeRules(row);
    }

    async Task<MauritiusEdfElection> ResolveEdfAsync(MauritiusPayePreviewRequest request, long companyId, CancellationToken ct)
    {
        EmployeeMauritiusEdf? row = null;
        if (request.EdfPublicId is Guid eid)
        {
            row = await db.EmployeeMauritiusEdfs.AsNoTracking()
                .FirstOrDefaultAsync(x => !x.IsDeleted && x.PublicId == eid && x.CompanyId == companyId
                    && x.EmployeeId == request.EmployeeId, ct);
        }
        else
        {
            var (code, _, _) = MauritiusIncomeYear.Resolve(request.PeriodEnd);
            row = await db.EmployeeMauritiusEdfs.AsNoTracking()
                .Where(x => !x.IsDeleted && x.CompanyId == companyId && x.EmployeeId == request.EmployeeId
                    && x.IncomeYearCode == code && x.Status == "Accepted"
                    && x.EffectiveFrom <= request.PeriodEnd
                    && (x.EffectiveTo == null || x.EffectiveTo >= request.PeriodStart))
                .OrderByDescending(x => x.EffectiveFrom)
                .FirstOrDefaultAsync(ct);
        }

        if (row is null)
        {
            return new MauritiusEdfElection(
                null, MauritiusIncomeYear.Resolve(request.PeriodEnd).Code,
                request.IsResident ?? true, true, false, false, 0, 0, request.PreferOptionalFlatRate20);
        }

        var valid = row.Status == "Accepted" && row.HasAnyClaim && row.TotalReliefsClaimed > 0;
        return new MauritiusEdfElection(
            row.PublicId, row.IncomeYearCode, row.IsResident, row.IsDesignatedEdfEmployer,
            valid, row.HasAnyClaim, row.TotalReliefsClaimed, row.DependentCount, request.PreferOptionalFlatRate20);
    }

    static MauritiusPayeRuleSetConfig DeserializeRules(MauritiusPayeRuleConfig row)
    {
        var brackets = JsonSerializer.Deserialize<List<MauritiusTaxBracket>>(row.BracketsJson, JsonOptions) ?? [];
        var deps = JsonSerializer.Deserialize<MauritiusDependentDeductionSchedule>(row.DependentDeductionsJson, JsonOptions)
            ?? new MauritiusDependentDeductionSchedule(0, 0, 0, 0, 0);
        var caps = JsonSerializer.Deserialize<MauritiusReliefCaps>(row.ReliefCapsJson ?? "{}", JsonOptions)
            ?? new MauritiusReliefCaps(0, 0, 0, 0, 0, 0, 0, 0, 0);
        return new MauritiusPayeRuleSetConfig(
            row.PublicId, row.IncomeYearCode, row.IncomeYearStart, row.IncomeYearEnd,
            row.SourceUrl, row.EdfSourceUrl, row.ApprovalStatus, row.RequiresMraReview,
            row.MonthlyExemptionThreshold, row.DirectorFlatRatePercent, row.DirectorOptionalRatePercent,
            row.MissingEdfFlatRatePercent, row.MissingEdfOptionalRatePercent,
            row.FairShareAnnualThreshold, row.FairShareMonthlyEmolumentThreshold, row.FairShareRatePercent,
            row.FairShareEffectiveFrom, row.FairShareEffectiveTo, brackets, deps, caps);
    }

    static void ValidateLast4(string? value, string name)
    {
        if (string.IsNullOrEmpty(value)) return;
        if (value.Length != 4 || !value.All(char.IsDigit))
            throw new InvalidOperationException($"{name} must be exactly 4 digits when provided. Full NID/NCID is not stored.");
    }

    static string Escape(string value) =>
        value.Contains(',') || value.Contains('"')
            ? $"\"{value.Replace("\"", "\"\"")}\""
            : value;

    static MauritiusRuleConfigDto MapRule(MauritiusPayeRuleConfig row, int brackets) => new()
    {
        PublicId = row.PublicId,
        IncomeYearCode = row.IncomeYearCode,
        IncomeYearStart = row.IncomeYearStart,
        IncomeYearEnd = row.IncomeYearEnd,
        SourceUrl = row.SourceUrl,
        ApprovalStatus = row.ApprovalStatus,
        RequiresMraReview = row.RequiresMraReview,
        MonthlyExemptionThreshold = row.MonthlyExemptionThreshold,
        FairShareMonthlyEmolumentThreshold = row.FairShareMonthlyEmolumentThreshold,
        BracketCount = brackets,
        Notes = row.Notes
    };

    static MauritiusEdfDto MapEdf(EmployeeMauritiusEdf row) => new()
    {
        PublicId = row.PublicId,
        EmployeeId = row.EmployeeId,
        IncomeYearCode = row.IncomeYearCode,
        IsResident = row.IsResident,
        IsDesignatedEdfEmployer = row.IsDesignatedEdfEmployer,
        NidMasked = string.IsNullOrEmpty(row.NidLast4) ? null : $"****{row.NidLast4}",
        NcidMasked = string.IsNullOrEmpty(row.NcidLast4) ? null : $"****{row.NcidLast4}",
        DependentCount = row.DependentCount,
        DependentDeductionAmount = row.DependentDeductionAmount,
        TotalReliefsClaimed = row.TotalReliefsClaimed,
        HasAnyClaim = row.HasAnyClaim,
        Status = row.Status,
        EffectiveFrom = row.EffectiveFrom,
        EffectiveTo = row.EffectiveTo
    };

    static int CountBrackets(string json)
    {
        try { return JsonSerializer.Deserialize<List<MauritiusTaxBracket>>(json, JsonOptions)?.Count ?? 0; }
        catch { return 0; }
    }
}
