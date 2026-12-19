#nullable enable
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Payroll.GlobalTax.India;

public interface IIndiaSalaryTaxEngine
{
    Task<IndiaSalaryTaxResult> PreviewAsync(IndiaTaxPreviewRequest request, CancellationToken ct);
    Task<IndiaShadowComparisonResult> ShadowCompareAsync(IndiaShadowCompareRequest request, long? actorUserId, CancellationToken ct);
    Task<IndiaTaxRuleSetConfig> LoadRuleSetConfigAsync(Guid versionPublicId, long companyId, CancellationToken ct);
    Task UpsertStatutoryParametersAsync(Guid versionPublicId, long companyId, IReadOnlyList<IndiaRegimeStatutoryUpsert> regimes, CancellationToken ct);
    Task ReplaceDeductionCategoriesAsync(Guid versionPublicId, long companyId, IReadOnlyList<IndiaDeductionCategoryUpsert> categories, CancellationToken ct);
    Task<EmployeeTaxElectionV2Dto> UpsertElectionAsync(EmployeeTaxElectionUpsert request, long actorUserId, CancellationToken ct);
    Task<EmployeeTaxDeclarationV2Dto> UpsertDeclarationAsync(EmployeeTaxDeclarationUpsert request, long actorUserId, CancellationToken ct);
    Task<EmployeeTaxDeclarationV2Dto> ReviewDeclarationAsync(Guid declarationPublicId, bool approve, string? notes, long actorUserId, CancellationToken ct);
    Task<EmployeePreviousEmployerDto> UpsertPreviousEmployerAsync(EmployeePreviousEmployerUpsert request, long actorUserId, CancellationToken ct);
    Task<IReadOnlyList<IndiaShadowComparisonResult>> ListShadowAsync(long? employeeId, CancellationToken ct);
}

public sealed class IndiaTaxPreviewRequest
{
    public long EmployeeId { get; set; }
    public Guid RuleSetVersionPublicId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public string? TaxRegimeElection { get; set; }
    public bool ElectionIsValid { get; set; } = true;
    public List<IndiaComponentAmountDto> Components { get; set; } = [];
    public decimal CommittedYtdTaxable { get; set; }
    public decimal CommittedYtdWithheld { get; set; }
    public decimal PreviousEmployerTaxable { get; set; }
    public decimal PreviousEmployerTaxDeducted { get; set; }
    public List<IndiaDeclarationItemDto> DeclarationItems { get; set; } = [];
    public int? RemainingPaymentsAfterCurrent { get; set; }
    public bool PersistPreviewSnapshot { get; set; } = true;
}

public sealed class IndiaShadowCompareRequest
{
    public long EmployeeId { get; set; }
    public Guid RuleSetVersionPublicId { get; set; }
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    /// <summary>V1 period withholding from existing production path / history — not recalculated by mutating V1.</summary>
    public decimal V1PeriodWithholding { get; set; }
    public string? V1TraceOrNote { get; set; }
    public IndiaTaxPreviewRequest? V2Preview { get; set; }
}

public sealed class IndiaComponentAmountDto
{
    public string ComponentCode { get; set; } = "";
    public decimal Amount { get; set; }
    public string TreatmentCode { get; set; } = "Taxable";
    public decimal? TaxablePercent { get; set; }
}

public sealed class IndiaDeclarationItemDto
{
    public string CategoryCode { get; set; } = "";
    public decimal DeclaredAmount { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public string Status { get; set; } = "Declared";
}

public sealed class IndiaRegimeStatutoryUpsert
{
    public string TaxRegimeCode { get; set; } = "";
    public string LegalFrameworkCode { get; set; } = "";
    public string? WithholdingSection { get; set; }
    public decimal StandardDeductionAmount { get; set; }
    public decimal? RebateMaxIncome { get; set; }
    public decimal? RebateMaxAmount { get; set; }
    public string? RebateSectionRef { get; set; }
    public decimal CessPercent { get; set; }
    public string? SurchargeJson { get; set; }
    public string? MarginalReliefJson { get; set; }
    public bool IsDefaultRegime { get; set; }
    public string? SourceUrl { get; set; }
    public string? LegalReference { get; set; }
    public bool RequiresCaReview { get; set; } = true;
}

public sealed class IndiaDeductionCategoryUpsert
{
    public string CategoryCode { get; set; } = "";
    public string Name { get; set; } = "";
    public string? StatutoryReference { get; set; }
    public decimal? MaxAmount { get; set; }
    public bool AppliesToNewRegime { get; set; }
    public bool AppliesToOldRegime { get; set; } = true;
}

public sealed class EmployeeTaxElectionUpsert
{
    public long EmployeeId { get; set; }
    public string TaxPeriodCode { get; set; } = "";
    public string TaxRegimeCode { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string? Notes { get; set; }
}

public sealed class EmployeeTaxElectionV2Dto
{
    public Guid PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string TaxPeriodCode { get; set; } = "";
    public string TaxRegimeCode { get; set; } = "";
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "";
}

public sealed class EmployeeTaxDeclarationUpsert
{
    public Guid? PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string TaxPeriodCode { get; set; } = "";
    public string TaxRegimeCode { get; set; } = "";
    public List<IndiaDeclarationItemDto> Items { get; set; } = [];
    public bool Submit { get; set; }
}

public sealed class EmployeeTaxDeclarationV2Dto
{
    public Guid PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string TaxPeriodCode { get; set; } = "";
    public string TaxRegimeCode { get; set; } = "";
    public string Status { get; set; } = "";
    public List<IndiaDeclarationItemDto> Items { get; set; } = [];
}

public sealed class EmployeePreviousEmployerUpsert
{
    public long EmployeeId { get; set; }
    public string TaxPeriodCode { get; set; } = "";
    public string EmployerName { get; set; } = "";
    public decimal TaxableSalary { get; set; }
    public decimal TaxDeducted { get; set; }
    public string? EvidenceRef { get; set; }
    public bool Approve { get; set; }
}

public sealed class EmployeePreviousEmployerDto
{
    public Guid PublicId { get; set; }
    public long EmployeeId { get; set; }
    public string TaxPeriodCode { get; set; } = "";
    public string EmployerName { get; set; } = "";
    public decimal TaxableSalary { get; set; }
    public decimal TaxDeducted { get; set; }
    public string Status { get; set; } = "";
}

public sealed class IndiaSalaryTaxEngine(HrmsDbContext db, ICurrentUserCompanyScope scope) : IIndiaSalaryTaxEngine
{
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<IndiaSalaryTaxResult> PreviewAsync(IndiaTaxPreviewRequest request, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var config = await LoadRuleSetConfigAsync(request.RuleSetVersionPublicId, companyId, ct);
        var input = MapPreview(request, companyId, config);
        var result = IndiaSalaryTaxCalculator.Calculate(input);

        if (request.PersistPreviewSnapshot)
            await PersistSnapshotAsync(companyId, request, result, ct);

        return result;
    }

    public async Task<IndiaShadowComparisonResult> ShadowCompareAsync(IndiaShadowCompareRequest request, long? actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var previewReq = request.V2Preview ?? new IndiaTaxPreviewRequest
        {
            EmployeeId = request.EmployeeId,
            RuleSetVersionPublicId = request.RuleSetVersionPublicId,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            PersistPreviewSnapshot = false
        };
        previewReq.EmployeeId = request.EmployeeId;
        previewReq.RuleSetVersionPublicId = request.RuleSetVersionPublicId;
        previewReq.PeriodStart = request.PeriodStart;
        previewReq.PeriodEnd = request.PeriodEnd;
        previewReq.PersistPreviewSnapshot = true;

        var v2 = await PreviewAsync(previewReq, ct);
        var v1 = decimal.Round(request.V1PeriodWithholding, 2, MidpointRounding.AwayFromZero);
        var v2Amount = v2.IsBlocked ? 0m : v2.PeriodWithholding;
        var diff = decimal.Round(v2Amount - v1, 2, MidpointRounding.AwayFromZero);
        decimal? pct = v1 == 0 ? null : decimal.Round(diff / Math.Abs(v1) * 100m, 4, MidpointRounding.AwayFromZero);

        var explanation = BuildShadowExplanation(v1, v2, request.V1TraceOrNote, diff);
        var status = v2.IsBlocked ? "V2Blocked" : Math.Abs(diff) < 0.01m ? "Match" : "Difference";

        var row = new IndiaTaxShadowComparison
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = request.EmployeeId,
            TaxPeriodCode = v2.TaxPeriodCode,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            V1PeriodWithholding = v1,
            V2PeriodWithholding = v2Amount,
            DifferenceAmount = diff,
            DifferencePercent = pct,
            Explanation = explanation,
            RuleSetVersionPublicId = v2.RuleSetVersionPublicId,
            ValidationStatus = status,
            ComparisonJson = JsonSerializer.Serialize(new { v1Note = request.V1TraceOrNote, v2 }, JsonOptions),
            CreatedBy = actorUserId,
            CreatedDate = DateTime.UtcNow
        };
        db.IndiaTaxShadowComparisons.Add(row);
        await db.SaveChangesAsync(ct);

        return new IndiaShadowComparisonResult(
            row.PublicId, row.EmployeeId, row.TaxPeriodCode, row.PeriodStart, row.PeriodEnd,
            row.V1PeriodWithholding, row.V2PeriodWithholding, row.DifferenceAmount, row.DifferencePercent,
            explanation, row.RuleSetVersionPublicId, status, v2);
    }

    public async Task<IndiaTaxRuleSetConfig> LoadRuleSetConfigAsync(Guid versionPublicId, long companyId, CancellationToken ct)
    {
        var version = await (
            from v in db.GlobalTaxRuleSetVersions.AsNoTracking()
            join s in db.GlobalTaxRuleSets.AsNoTracking() on v.GlobalTaxRuleSetId equals s.Id
            where !v.IsDeleted && !s.IsDeleted && v.PublicId == versionPublicId && s.CompanyId == companyId
            select new { Version = v, Set = s }).FirstOrDefaultAsync(ct)
            ?? throw new InvalidOperationException("RuleSet version not found for this company.");

        string? periodCode = null;
        if (version.Version.GlobalTaxPeriodId is long periodId)
        {
            periodCode = await db.GlobalTaxPeriods.AsNoTracking()
                .Where(row => row.Id == periodId)
                .Select(row => row.PeriodCode)
                .FirstOrDefaultAsync(ct);
        }

        var brackets = await db.GlobalTaxBrackets.AsNoTracking()
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Version.Id)
            .OrderBy(row => row.SortOrder)
            .Select(row => new IndiaTaxBracketConfig(row.FromInclusive, row.ToInclusive, row.RatePercent, row.SortOrder))
            .ToListAsync(ct);

        var parameters = await db.IndiaTaxStatutoryParameters.AsNoTracking()
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Version.Id)
            .ToListAsync(ct);

        var regimes = new Dictionary<string, IndiaRegimeStatutoryConfig>(StringComparer.OrdinalIgnoreCase);
        foreach (var param in parameters)
        {
            regimes[param.TaxRegimeCode] = new IndiaRegimeStatutoryConfig(
                param.TaxRegimeCode,
                param.LegalFrameworkCode,
                param.WithholdingSection,
                param.StandardDeductionAmount,
                param.RebateMaxIncome,
                param.RebateMaxAmount,
                param.RebateSectionRef,
                param.CessPercent,
                ParseSurcharge(param.SurchargeJson),
                ParseMarginalRelief(param.MarginalReliefJson),
                param.IsDefaultRegime,
                param.SourceUrl,
                param.LegalReference,
                param.RequiresCaReview);
        }

        var categories = await db.IndiaTaxDeductionCategories.AsNoTracking()
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Version.Id)
            .Select(row => new IndiaDeductionCategoryConfig(
                row.CategoryCode, row.Name, row.StatutoryReference, row.MaxAmount,
                row.AppliesToNewRegime, row.AppliesToOldRegime))
            .ToListAsync(ct);

        return new IndiaTaxRuleSetConfig(
            version.Version.PublicId,
            version.Version.RevisionCode,
            version.Version.ApprovalStatus,
            version.Version.CurrencyCode,
            periodCode ?? version.Set.CountryCode,
            version.Version.EffectiveFrom,
            version.Version.EffectiveTo,
            version.Version.SourceUrl,
            brackets,
            regimes,
            categories);
    }

    public async Task UpsertStatutoryParametersAsync(Guid versionPublicId, long companyId, IReadOnlyList<IndiaRegimeStatutoryUpsert> regimes, CancellationToken ct)
    {
        var version = await LoadOwnedVersionTrackedAsync(versionPublicId, companyId, ct);
        if (version.IsImmutable || !GlobalTaxRuleSetStatuses.IsEditable(version.ApprovalStatus))
            throw new InvalidOperationException("Cannot modify statutory parameters on an immutable RuleSet version. Clone a new draft.");

        var existing = await db.IndiaTaxStatutoryParameters
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Id)
            .ToListAsync(ct);
        foreach (var row in existing) row.IsDeleted = true;

        foreach (var item in regimes)
        {
            if (item.CessPercent < 0 || item.CessPercent > 100)
                throw new InvalidOperationException("CessPercent must be 0–100.");
            db.IndiaTaxStatutoryParameters.Add(new IndiaTaxStatutoryParameter
            {
                PublicId = Guid.NewGuid(),
                GlobalTaxRuleSetVersionId = version.Id,
                TaxRegimeCode = item.TaxRegimeCode.Trim(),
                LegalFrameworkCode = item.LegalFrameworkCode.Trim(),
                WithholdingSection = item.WithholdingSection?.Trim(),
                StandardDeductionAmount = item.StandardDeductionAmount,
                RebateMaxIncome = item.RebateMaxIncome,
                RebateMaxAmount = item.RebateMaxAmount,
                RebateSectionRef = item.RebateSectionRef,
                CessPercent = item.CessPercent,
                SurchargeJson = item.SurchargeJson,
                MarginalReliefJson = item.MarginalReliefJson,
                IsDefaultRegime = item.IsDefaultRegime,
                SourceUrl = item.SourceUrl,
                LegalReference = item.LegalReference,
                RequiresCaReview = item.RequiresCaReview,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task ReplaceDeductionCategoriesAsync(Guid versionPublicId, long companyId, IReadOnlyList<IndiaDeductionCategoryUpsert> categories, CancellationToken ct)
    {
        var version = await LoadOwnedVersionTrackedAsync(versionPublicId, companyId, ct);
        if (version.IsImmutable || !GlobalTaxRuleSetStatuses.IsEditable(version.ApprovalStatus))
            throw new InvalidOperationException("Cannot modify deduction categories on an immutable RuleSet version.");

        var existing = await db.IndiaTaxDeductionCategories
            .Where(row => !row.IsDeleted && row.GlobalTaxRuleSetVersionId == version.Id)
            .ToListAsync(ct);
        foreach (var row in existing) row.IsDeleted = true;

        foreach (var item in categories)
        {
            db.IndiaTaxDeductionCategories.Add(new IndiaTaxDeductionCategory
            {
                PublicId = Guid.NewGuid(),
                GlobalTaxRuleSetVersionId = version.Id,
                CategoryCode = item.CategoryCode.Trim().ToUpperInvariant(),
                Name = item.Name.Trim(),
                StatutoryReference = item.StatutoryReference,
                MaxAmount = item.MaxAmount,
                AppliesToNewRegime = item.AppliesToNewRegime,
                AppliesToOldRegime = item.AppliesToOldRegime,
                CreatedDate = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task<EmployeeTaxElectionV2Dto> UpsertElectionAsync(EmployeeTaxElectionUpsert request, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        if (request.EmployeeId <= 0) throw new InvalidOperationException("EmployeeId is required.");
        var regime = request.TaxRegimeCode.Trim();
        if (regime is not (IndiaTaxRegimeCodes.New or IndiaTaxRegimeCodes.Old)
            && !regime.Equals("New", StringComparison.OrdinalIgnoreCase)
            && !regime.Equals("Old", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("TaxRegimeCode must be New or Old.");

        var normalized = regime.StartsWith("N", StringComparison.OrdinalIgnoreCase) ? IndiaTaxRegimeCodes.New : IndiaTaxRegimeCodes.Old;
        var active = await db.EmployeeTaxElectionsV2
            .Where(row => !row.IsDeleted && row.CompanyId == companyId && row.EmployeeId == request.EmployeeId
                          && row.TaxPeriodCode == request.TaxPeriodCode && row.Status == "Active")
            .ToListAsync(ct);
        foreach (var row in active)
        {
            row.Status = "Superseded";
            row.EffectiveTo ??= request.EffectiveFrom.AddDays(-1);
        }

        var election = new EmployeeTaxElectionV2
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = request.EmployeeId,
            TaxPeriodCode = request.TaxPeriodCode.Trim(),
            TaxRegimeCode = normalized,
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            Status = "Active",
            Notes = request.Notes,
            CreatedBy = actorUserId,
            CreatedDate = DateTime.UtcNow
        };
        db.EmployeeTaxElectionsV2.Add(election);
        await db.SaveChangesAsync(ct);
        return new EmployeeTaxElectionV2Dto
        {
            PublicId = election.PublicId,
            EmployeeId = election.EmployeeId,
            TaxPeriodCode = election.TaxPeriodCode,
            TaxRegimeCode = election.TaxRegimeCode,
            EffectiveFrom = election.EffectiveFrom,
            EffectiveTo = election.EffectiveTo,
            Status = election.Status
        };
    }

    public async Task<EmployeeTaxDeclarationV2Dto> UpsertDeclarationAsync(EmployeeTaxDeclarationUpsert request, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        EmployeeTaxDeclarationV2 declaration;
        if (request.PublicId is Guid id)
        {
            declaration = await db.EmployeeTaxDeclarationsV2
                .FirstOrDefaultAsync(row => !row.IsDeleted && row.PublicId == id && row.CompanyId == companyId, ct)
                ?? throw new InvalidOperationException("Declaration not found.");
            if (declaration.Status is "Approved" or "Rejected")
                throw new InvalidOperationException("Approved/Rejected declarations cannot be edited. Create a new declaration.");
        }
        else
        {
            declaration = new EmployeeTaxDeclarationV2
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                TaxPeriodCode = request.TaxPeriodCode.Trim(),
                TaxRegimeCode = request.TaxRegimeCode.Trim(),
                Status = "Draft",
                CreatedBy = actorUserId,
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeeTaxDeclarationsV2.Add(declaration);
            await db.SaveChangesAsync(ct);
        }

        var items = await db.EmployeeTaxDeclarationItemsV2
            .Where(row => !row.IsDeleted && row.DeclarationId == declaration.Id)
            .ToListAsync(ct);
        foreach (var item in items) item.IsDeleted = true;

        foreach (var item in request.Items)
        {
            db.EmployeeTaxDeclarationItemsV2.Add(new EmployeeTaxDeclarationItemV2
            {
                PublicId = Guid.NewGuid(),
                DeclarationId = declaration.Id,
                CategoryCode = item.CategoryCode.Trim().ToUpperInvariant(),
                DeclaredAmount = item.DeclaredAmount,
                ApprovedAmount = null,
                Status = "Declared",
                CreatedDate = DateTime.UtcNow
            });
        }

        if (request.Submit)
        {
            declaration.Status = "Submitted";
            declaration.SubmittedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return await MapDeclarationAsync(declaration.PublicId, ct);
    }

    public async Task<EmployeeTaxDeclarationV2Dto> ReviewDeclarationAsync(Guid declarationPublicId, bool approve, string? notes, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var declaration = await db.EmployeeTaxDeclarationsV2
            .FirstOrDefaultAsync(row => !row.IsDeleted && row.PublicId == declarationPublicId && row.CompanyId == companyId, ct)
            ?? throw new InvalidOperationException("Declaration not found.");
        if (declaration.Status != "Submitted")
            throw new InvalidOperationException("Only Submitted declarations can be reviewed.");
        if (declaration.CreatedBy == actorUserId)
            throw new InvalidOperationException("Maker-checker: submitter cannot approve their own declaration.");

        declaration.Status = approve ? "Approved" : "Rejected";
        declaration.ReviewedBy = actorUserId;
        declaration.ReviewedAt = DateTime.UtcNow;
        declaration.ReviewNotes = notes;

        var items = await db.EmployeeTaxDeclarationItemsV2
            .Where(row => !row.IsDeleted && row.DeclarationId == declaration.Id)
            .ToListAsync(ct);
        foreach (var item in items)
        {
            if (approve)
            {
                item.ApprovedAmount = item.DeclaredAmount;
                item.Status = "Approved";
            }
            else
            {
                item.ApprovedAmount = null;
                item.Status = "Rejected";
            }
        }

        await db.SaveChangesAsync(ct);
        return await MapDeclarationAsync(declaration.PublicId, ct);
    }

    public async Task<EmployeePreviousEmployerDto> UpsertPreviousEmployerAsync(EmployeePreviousEmployerUpsert request, long actorUserId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        if (request.TaxableSalary < 0 || request.TaxDeducted < 0)
            throw new InvalidOperationException("Previous employer amounts cannot be negative.");
        if (request.TaxDeducted > request.TaxableSalary)
            throw new InvalidOperationException("Previous employer tax deducted cannot exceed taxable salary.");

        var row = await db.EmployeePreviousEmployerTaxesV2.FirstOrDefaultAsync(
            item => !item.IsDeleted && item.CompanyId == companyId && item.EmployeeId == request.EmployeeId
                    && item.TaxPeriodCode == request.TaxPeriodCode && item.EmployerName == request.EmployerName.Trim(), ct);

        if (row is null)
        {
            row = new EmployeePreviousEmployerTaxV2
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                EmployeeId = request.EmployeeId,
                TaxPeriodCode = request.TaxPeriodCode.Trim(),
                EmployerName = request.EmployerName.Trim(),
                CreatedDate = DateTime.UtcNow
            };
            db.EmployeePreviousEmployerTaxesV2.Add(row);
        }

        row.TaxableSalary = request.TaxableSalary;
        row.TaxDeducted = request.TaxDeducted;
        row.EvidenceRef = request.EvidenceRef;
        row.Status = request.Approve ? "Approved" : "Submitted";
        if (request.Approve)
        {
            row.ApprovedBy = actorUserId;
            row.ApprovedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return new EmployeePreviousEmployerDto
        {
            PublicId = row.PublicId,
            EmployeeId = row.EmployeeId,
            TaxPeriodCode = row.TaxPeriodCode,
            EmployerName = row.EmployerName,
            TaxableSalary = row.TaxableSalary,
            TaxDeducted = row.TaxDeducted,
            Status = row.Status
        };
    }

    public async Task<IReadOnlyList<IndiaShadowComparisonResult>> ListShadowAsync(long? employeeId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var query = db.IndiaTaxShadowComparisons.AsNoTracking()
            .Where(row => !row.IsDeleted && row.CompanyId == companyId);
        if (employeeId is long id)
            query = query.Where(row => row.EmployeeId == id);

        return await query.OrderByDescending(row => row.CreatedDate).Take(100)
            .Select(row => new IndiaShadowComparisonResult(
                row.PublicId, row.EmployeeId, row.TaxPeriodCode, row.PeriodStart, row.PeriodEnd,
                row.V1PeriodWithholding, row.V2PeriodWithholding, row.DifferenceAmount, row.DifferencePercent,
                row.Explanation ?? "", row.RuleSetVersionPublicId, row.ValidationStatus, null))
            .ToListAsync(ct);
    }

    async Task PersistSnapshotAsync(long companyId, IndiaTaxPreviewRequest request, IndiaSalaryTaxResult result, CancellationToken ct)
    {
        db.IndiaTaxCalculationSnapshotsV2.Add(new IndiaTaxCalculationSnapshotV2
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            EmployeeId = request.EmployeeId,
            TaxPeriodCode = result.TaxPeriodCode,
            PeriodStart = request.PeriodStart,
            PeriodEnd = request.PeriodEnd,
            RuleSetVersionPublicId = result.RuleSetVersionPublicId,
            TaxRegimeCode = result.TaxRegimeCode,
            IsPreview = true,
            PeriodWithholding = result.PeriodWithholding,
            AnnualLiability = result.AnnualLiability,
            TraceJson = JsonSerializer.Serialize(result.Trace, JsonOptions),
            ResultJson = JsonSerializer.Serialize(result, JsonOptions),
            CreatedDate = DateTime.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    async Task<EmployeeTaxDeclarationV2Dto> MapDeclarationAsync(Guid publicId, CancellationToken ct)
    {
        var companyId = scope.CompanyId;
        var declaration = await db.EmployeeTaxDeclarationsV2.AsNoTracking()
            .FirstAsync(row => row.PublicId == publicId && row.CompanyId == companyId, ct);
        var items = await db.EmployeeTaxDeclarationItemsV2.AsNoTracking()
            .Where(row => !row.IsDeleted && row.DeclarationId == declaration.Id)
            .Select(row => new IndiaDeclarationItemDto
            {
                CategoryCode = row.CategoryCode,
                DeclaredAmount = row.DeclaredAmount,
                ApprovedAmount = row.ApprovedAmount,
                Status = row.Status
            })
            .ToListAsync(ct);
        return new EmployeeTaxDeclarationV2Dto
        {
            PublicId = declaration.PublicId,
            EmployeeId = declaration.EmployeeId,
            TaxPeriodCode = declaration.TaxPeriodCode,
            TaxRegimeCode = declaration.TaxRegimeCode,
            Status = declaration.Status,
            Items = items
        };
    }

    async Task<GlobalTaxRuleSetVersion> LoadOwnedVersionTrackedAsync(Guid versionPublicId, long companyId, CancellationToken ct)
    {
        var id = await (
            from v in db.GlobalTaxRuleSetVersions.AsNoTracking()
            join s in db.GlobalTaxRuleSets.AsNoTracking() on v.GlobalTaxRuleSetId equals s.Id
            where !v.IsDeleted && !s.IsDeleted && v.PublicId == versionPublicId && s.CompanyId == companyId
            select v.Id).FirstOrDefaultAsync(ct);
        if (id == 0) throw new InvalidOperationException("RuleSet version not found for this company.");
        return await db.GlobalTaxRuleSetVersions.FirstAsync(row => row.Id == id, ct);
    }

    static IndiaSalaryTaxInput MapPreview(IndiaTaxPreviewRequest request, long companyId, IndiaTaxRuleSetConfig config) =>
        new(
            companyId,
            request.EmployeeId,
            request.PeriodStart,
            request.PeriodEnd,
            request.TaxRegimeElection,
            request.ElectionIsValid,
            request.Components.Select(row => new IndiaComponentAmount(row.ComponentCode, row.Amount, row.TreatmentCode, row.TaxablePercent)).ToList(),
            request.CommittedYtdTaxable,
            request.CommittedYtdWithheld,
            request.PreviousEmployerTaxable,
            request.PreviousEmployerTaxDeducted,
            request.DeclarationItems.Select(row => new IndiaDeclarationItemInput(row.CategoryCode, row.DeclaredAmount, row.ApprovedAmount, row.Status)).ToList(),
            config,
            IsPreview: true,
            request.RemainingPaymentsAfterCurrent);

    static string BuildShadowExplanation(decimal v1, IndiaSalaryTaxResult v2, string? v1Note, decimal diff)
    {
        if (v2.IsBlocked)
            return $"V2 blocked: {string.Join("; ", v2.ValidationErrors)}. V1 amount {v1:0.00} retained for evidence only. Difference is not an automatic defect.";
        if (Math.Abs(diff) < 0.01m)
            return $"V1 and V2 period withholding match ({v1:0.00}). {v1Note}".Trim();
        return $"Difference {diff:0.00} (V2 {v2.PeriodWithholding:0.00} vs V1 {v1:0.00}). "
               + $"V2 uses RuleSet {v2.RuleSetRevision}/{v2.TaxRegimeCode}, framework {v2.LegalFrameworkCode}, component taxable map, "
               + $"std deduction {v2.StandardDeductionApplied:0.00}, approved deductions {v2.ApprovedDeductionsApplied:0.00}. "
               + "A difference is not automatically a defect — engines may use different legal frameworks or configurations. "
               + (v1Note ?? "");
    }

    static IReadOnlyList<IndiaSurchargeTier> ParseSurcharge(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try
        {
            return JsonSerializer.Deserialize<List<IndiaSurchargeTier>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    static IndiaMarginalReliefConfig? ParseMarginalRelief(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            return JsonSerializer.Deserialize<IndiaMarginalReliefConfig>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }
}
