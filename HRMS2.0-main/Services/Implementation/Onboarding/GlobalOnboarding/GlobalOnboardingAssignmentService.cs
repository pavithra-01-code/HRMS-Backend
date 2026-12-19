#nullable enable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Entities.GlobalOnboarding;
using Hrms.Models.Onboarding;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public interface IGlobalOnboardingAssignmentService
{
    Task<GobPagedCandidatesDto> ListCandidatesAsync(GobAssignmentCandidateFilterDto filter, CancellationToken cancellationToken = default);
    Task<GobAssignmentCountsDto> GetCountsAsync(CancellationToken cancellationToken = default);
    Task<GobAssignmentFacetsDto> GetFacetsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GobEligiblePackDto>> GetEligiblePacksAsync(long candidateId, CancellationToken cancellationToken = default);
    Task<GobAssignmentPreviewDto> PreviewAssignmentAsync(GobAssignmentPreviewRequestDto request, CancellationToken cancellationToken = default);
    Task<GobAssignmentDetailDto> AssignPackAsync(AssignGobPackRequestDto request, CancellationToken cancellationToken = default);
    Task<GobAssignmentDetailDto> DirectInviteAsync(DirectInviteGobRequestDto request, CancellationToken cancellationToken = default);
    Task<BulkValidateGobAssignmentResponseDto> BulkValidateAsync(BulkValidateGobAssignmentRequestDto request, CancellationToken cancellationToken = default);
    Task<BulkAssignGobResponseDto> BulkAssignAsync(BulkAssignGobPackRequestDto request, CancellationToken cancellationToken = default);
    Task<GobAssignmentDetailDto> GetAssignmentDetailAsync(Guid assignmentId, CancellationToken cancellationToken = default);
    Task<GobAssignmentDetailDto> ReassignPackAsync(Guid assignmentId, ReassignGobPackRequestDto request, CancellationToken cancellationToken = default);
    Task<GobAssignmentDetailDto> CancelAssignmentAsync(Guid assignmentId, CancelGobAssignmentRequestDto request, CancellationToken cancellationToken = default);
    Task<GobAssignmentDetailDto> HoldAssignmentAsync(Guid assignmentId, HoldGobAssignmentRequestDto request, CancellationToken cancellationToken = default);
    Task<GobAssignmentDetailDto> ResumeAssignmentAsync(Guid assignmentId, CancellationToken cancellationToken = default);
    Task<GobInvitationResultDto> SendInvitationAsync(Guid assignmentId, bool isResend, CancellationToken cancellationToken = default);
    Task<GobInvitationResultDto> ExtendInvitationExpiryAsync(Guid assignmentId, ExtendGobInvitationExpiryRequestDto request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<GobAuditLogDto>> GetAssignmentAuditAsync(Guid assignmentId, CancellationToken cancellationToken = default);
    Task<GobTrackerResponseDto> GetTrackerAsync(string? status, string? countryCode, string? search, CancellationToken cancellationToken = default);
}

public sealed class GlobalOnboardingAssignmentService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    IEmailSender emailSender,
    IConfiguration configuration,
    ILogger<GlobalOnboardingAssignmentService> logger) : IGlobalOnboardingAssignmentService
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    private static readonly HashSet<string> IneligibleCandidateStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Rejected", "Withdrawn", "Disqualified", "Blacklisted", "Archived",
    };

    private static readonly HashSet<string> ActiveAssignmentStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Assigned", "InvitationSent", "InProgress", "Submitted", "OnHold",
    };

    private static string ResolveDisplayAssignmentStatus(string assignmentStatus, string? invitationStatus)
    {
        if (invitationStatus is not null
            && invitationStatus.Equals("PackageSubmitted", StringComparison.OrdinalIgnoreCase)
            && !assignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)
            && !assignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)
            && !assignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase))
        {
            return "Submitted";
        }

        return assignmentStatus;
    }

    private const string InviteBrandLogoContentId = "aetram-logo";
    private static readonly object InviteBrandLogoGate = new();
    private static byte[]? _inviteBrandLogoBytes;

    /// <summary>
    /// Inline Aetram mark above the Welcome header (cid embed so Gmail shows it).
    /// </summary>
    private static (string LogoHtml, IReadOnlyList<EmailAttachment> Attachments) BuildInviteBrandLogoMarkup()
    {
        var bytes = TryLoadInviteBrandLogoBytes();
        if (bytes is null || bytes.Length == 0)
            return (string.Empty, Array.Empty<EmailAttachment>());

        var html =
            $"""
            <div style="margin:0 0 14px 0;">
              <img src="cid:{InviteBrandLogoContentId}" alt="Aetram" width="168" height="40"
                   style="display:block;width:168px;max-width:60%;height:auto;border:0;outline:none;text-decoration:none;" />
            </div>
            """;

        return (
            html,
            [
                new EmailAttachment(
                    "aetram-logo.png",
                    "image/png",
                    bytes,
                    InviteBrandLogoContentId),
            ]);
    }

    private static byte[]? TryLoadInviteBrandLogoBytes()
    {
        if (_inviteBrandLogoBytes is { Length: > 0 })
            return _inviteBrandLogoBytes;

        lock (InviteBrandLogoGate)
        {
            if (_inviteBrandLogoBytes is { Length: > 0 })
                return _inviteBrandLogoBytes;

            var candidates = new[]
            {
                Path.Combine(AppContext.BaseDirectory, "Constant", "brand", "aetram-logo.png"),
                Path.Combine(Directory.GetCurrentDirectory(), "Constant", "brand", "aetram-logo.png"),
                Path.Combine(AppContext.BaseDirectory, "brand", "aetram-logo.png"),
            };

            foreach (var path in candidates)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    _inviteBrandLogoBytes = File.ReadAllBytes(path);
                    return _inviteBrandLogoBytes;
                }
                catch
                {
                    // try next path
                }
            }

            return null;
        }
    }

    private async Task<long> ResolveCompanyIdAsync(CancellationToken cancellationToken)
    {
        if (currentUser.CompanyId is long cid && cid > 0)
            return cid;

        var fallback = await db.Companies
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => !c.IsDeleted && c.IsActive)
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (fallback <= 0)
            throw new InvalidOperationException("No active company context is available for Global Onboarding.");

        return fallback;
    }

    private async Task<string> ResolveActorNameAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is long uid && uid > 0)
        {
            var user = await db.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(u => u.Id == uid)
                .Select(u => u.Email)
                .FirstOrDefaultAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(user)) return user!;
        }
        return "HR Admin";
    }

    public async Task<GobPagedCandidatesDto> ListCandidatesAsync(
        GobAssignmentCandidateFilterDto filter,
        CancellationToken cancellationToken = default)
    {
        var allRows = await LoadCandidateRowsAsync(cancellationToken);
        var counts = ComputeCounts(allRows);

        IEnumerable<GobAssignmentCandidateRowDto> query = allRows;

        // Status Tab filter
        if (!string.IsNullOrWhiteSpace(filter.Tab) && !string.Equals(filter.Tab, "all", StringComparison.OrdinalIgnoreCase))
        {
            query = filter.Tab.Trim().ToLowerInvariant() switch
            {
                "offeraccepted" or "offer_accepted" or "offer-accepted" => query.Where(r =>
                    r.OfferStatus.Equals("Accepted", StringComparison.OrdinalIgnoreCase) && r.IsEligible),
                "unassigned" or "notassigned" or "not_assigned" => query.Where(r =>
                    r.AssignmentStatus.Equals("Unassigned", StringComparison.OrdinalIgnoreCase)),
                "assigned" => query.Where(r =>
                    r.AssignmentStatus.Equals("Assigned", StringComparison.OrdinalIgnoreCase) ||
                    r.AssignmentStatus.Equals("InvitationSent", StringComparison.OrdinalIgnoreCase)),
                "inprogress" or "in_progress" or "in-progress" => query.Where(r =>
                    r.AssignmentStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)
                    || r.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)),
                "submitted" => query.Where(r =>
                    r.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)),
                "completed" => query.Where(r =>
                    r.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)),
                "onhold" or "on_hold" or "on-hold" => query.Where(r =>
                    r.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase)),
                "cancelled" => query.Where(r =>
                    r.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)),
                _ => query,
            };
        }

        if (filter.CompanyId.HasValue)
            query = query.Where(r => r.CompanyId == filter.CompanyId.Value);

        if (!string.IsNullOrWhiteSpace(filter.CountryCode))
            query = query.Where(r => r.CountryCode.Equals(filter.CountryCode.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.LegalEntity))
            query = query.Where(r => string.Equals(r.LegalEntity, filter.LegalEntity.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.Department))
            query = query.Where(r => string.Equals(r.Department, filter.Department.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.JobRole))
            query = query.Where(r => string.Equals(r.JobRole, filter.JobRole.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.EmployeeType))
            query = query.Where(r => string.Equals(r.EmployeeType, filter.EmployeeType.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.Location))
            query = query.Where(r => string.Equals(r.WorkLocation, filter.Location.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.PackName))
            query = query.Where(r => string.Equals(r.AssignedPackName, filter.PackName.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(filter.AssignmentStatus))
        {
            var st = filter.AssignmentStatus.Trim();
            query = query.Where(r => r.AssignmentStatus.Equals(st, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var q = filter.Search.Trim();
            query = query.Where(r =>
                r.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Email.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.CandidateCode.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Position.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (r.RequisitionCode?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.AssignedPackName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.AssignedPackCode?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var desc = string.Equals(filter.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        query = (filter.SortBy?.Trim().ToLowerInvariant()) switch
        {
            "candidate" or "name" => desc ? query.OrderByDescending(r => r.FullName) : query.OrderBy(r => r.FullName),
            "position" => desc ? query.OrderByDescending(r => r.Position) : query.OrderBy(r => r.Position),
            "country" => desc ? query.OrderByDescending(r => r.CountryName) : query.OrderBy(r => r.CountryName),
            "status" => desc ? query.OrderByDescending(r => r.AssignmentStatus) : query.OrderBy(r => r.AssignmentStatus),
            "progress" => desc ? query.OrderByDescending(r => r.ProgressPercent) : query.OrderBy(r => r.ProgressPercent),
            "assigneddate" => desc ? query.OrderByDescending(r => r.AssignedAtUtc) : query.OrderBy(r => r.AssignedAtUtc),
            _ => query.OrderByDescending(r => r.AssignedAtUtc.HasValue).ThenByDescending(r => r.AssignedAtUtc).ThenByDescending(r => r.CandidateId),
        };

        var filtered = query.ToList();
        var pageSize = Math.Clamp(filter.PageSize, 5, 100);
        var page = Math.Max(1, filter.Page);
        var items = filtered.Skip((page - 1) * pageSize).Take(pageSize).ToList();

        return new GobPagedCandidatesDto(items, filtered.Count, page, pageSize, counts);
    }

    public async Task<GobAssignmentCountsDto> GetCountsAsync(CancellationToken cancellationToken = default)
    {
        var allRows = await LoadCandidateRowsAsync(cancellationToken);
        return ComputeCounts(allRows);
    }

    public async Task<GobAssignmentFacetsDto> GetFacetsAsync(CancellationToken cancellationToken = default)
    {
        var allRows = await LoadCandidateRowsAsync(cancellationToken);

        var companies = allRows
            .GroupBy(r => new { r.CompanyId, r.CompanyName })
            .Select(g => new GobFilterOptionDto(g.Key.CompanyId.ToString(), g.Key.CompanyName))
            .OrderBy(x => x.Label)
            .ToList();

        var countries = allRows
            .GroupBy(r => new { r.CountryCode, r.CountryName })
            .Select(g => new GobFilterOptionDto(g.Key.CountryCode, g.Key.CountryName))
            .OrderBy(x => x.Label)
            .ToList();

        var legalEntities = allRows.Select(r => r.LegalEntity).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).Cast<string>().ToList();
        var departments = allRows.Select(r => r.Department).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).Cast<string>().ToList();
        var jobRoles = allRows.Select(r => r.JobRole).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).Cast<string>().ToList();
        var employeeTypes = allRows.Select(r => r.EmployeeType).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).Cast<string>().ToList();
        var locations = allRows.Select(r => r.WorkLocation).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).Cast<string>().ToList();
        var packs = allRows.Select(r => r.AssignedPackName).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x).Cast<string>().ToList();

        var statuses = new[] { "Unassigned", "Assigned", "InvitationSent", "InProgress", "Submitted", "Completed", "OnHold", "Cancelled" };

        return new GobAssignmentFacetsDto(companies, countries, legalEntities, departments, jobRoles, employeeTypes, locations, packs, statuses);
    }

    public async Task<IReadOnlyList<GobEligiblePackDto>> GetEligiblePacksAsync(
        long candidateId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var candidateRow = (await LoadCandidateRowsAsync(cancellationToken, candidateId))
            .FirstOrDefault(c => c.CandidateId == candidateId)
            ?? throw new KeyNotFoundException("Candidate not found in your company.");

        // Project summary fields only — never load Stage ConfigJson (was timing out Assign Pack drawer).
        var publishedPacks = await db.GobOnboardingConfigurations
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId && !c.IsDeleted && c.Status == "Published")
            .OrderByDescending(c => c.PublishedAtUtc)
            .Select(c => new
            {
                c.PublicId,
                c.Code,
                c.Name,
                c.Description,
                c.CountryCode,
                c.CountryName,
                c.LegalEntityName,
                c.DepartmentScope,
                c.EmployeeTypeScope,
                c.JobRoleScope,
                c.WorkLocationScope,
                c.IsDefault,
                c.PublishedAtUtc,
                TotalStages = c.Stages.Count(s => !s.IsDeleted),
                EnabledStages = c.Stages.Count(s => !s.IsDeleted && s.IsEnabled),
                MandatoryStages = c.Stages.Count(s => !s.IsDeleted && s.IsEnabled && s.IsMandatory),
                ConditionalStages = c.Stages.Count(s => !s.IsDeleted && s.IsEnabled && s.IsConditional),
                LatestVersion = c.Versions
                    .Where(v => !v.IsDeleted)
                    .OrderByDescending(v => v.VersionNumber)
                    .Select(v => new { v.PublicId, v.VersionNumber, v.PublishedAtUtc })
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var results = new List<GobEligiblePackDto>();
        foreach (var pack in publishedPacks)
        {
            if (pack.LatestVersion is null) continue;

            var (score, reasons) = ScorePackMatch(
                pack.CountryCode,
                pack.CountryName,
                pack.LegalEntityName,
                pack.EmployeeTypeScope,
                pack.DepartmentScope,
                pack.IsDefault,
                candidateRow);

            results.Add(new GobEligiblePackDto(
                pack.PublicId,
                pack.LatestVersion.PublicId,
                pack.Code,
                pack.Name,
                pack.Description,
                NormalizeCountryCode(pack.CountryCode),
                pack.CountryName,
                pack.LegalEntityName,
                pack.DepartmentScope,
                pack.EmployeeTypeScope,
                pack.JobRoleScope,
                pack.WorkLocationScope,
                pack.LatestVersion.VersionNumber,
                pack.TotalStages,
                pack.EnabledStages,
                pack.MandatoryStages,
                pack.ConditionalStages,
                pack.LatestVersion.PublishedAtUtc != default
                    ? pack.LatestVersion.PublishedAtUtc
                    : pack.PublishedAtUtc,
                false,
                score,
                reasons));
        }

        // Prefer country match first, then score, then newest publish.
        var ordered = results
            .OrderByDescending(p => p.CountryCode.Equals(candidateRow.CountryCode, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(p => p.MatchScore)
            .ThenByDescending(p => p.PublishedAtUtc)
            .ToList();

        var recommended = ordered.FirstOrDefault(p =>
            p.CountryCode.Equals(candidateRow.CountryCode, StringComparison.OrdinalIgnoreCase) && p.MatchScore > 0)
            ?? ordered.FirstOrDefault(p => p.MatchScore > 0);

        if (recommended is not null)
        {
            var idx = ordered.FindIndex(p => p.ConfigurationId == recommended.ConfigurationId);
            if (idx >= 0)
                ordered[idx] = ordered[idx] with { IsRecommended = true };
        }

        return ordered;
    }

    public async Task<GobAssignmentPreviewDto> PreviewAssignmentAsync(
        GobAssignmentPreviewRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var candidateRow = (await LoadCandidateRowsAsync(cancellationToken, request.CandidateId))
            .FirstOrDefault(c => c.CandidateId == request.CandidateId)
            ?? throw new KeyNotFoundException("Candidate not found in your company.");

        var (pack, version) = await RequirePublishedPackAsync(companyId, request.ConfigurationId, cancellationToken);
        var (errors, warnings) = ValidateCandidateForPack(candidateRow, pack, allowActiveReassign: false);

        var previewStages = BuildPreviewStages(pack);

        return new GobAssignmentPreviewDto(
            errors.Count == 0,
            errors,
            warnings,
            candidateRow.CandidateId,
            candidateRow.FullName,
            candidateRow.Email,
            candidateRow.CountryCode,
            candidateRow.CountryName,
            pack.PublicId,
            version.PublicId,
            pack.Name,
            pack.Code,
            version.VersionNumber,
            version.PublishedAtUtc,
            previewStages.Count,
            previewStages.Count(s => s.IsMandatory),
            previewStages.Count(s => s.IsConditional),
            previewStages);
    }

    public async Task<GobAssignmentDetailDto> AssignPackAsync(
        AssignGobPackRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var candidateRow = (await LoadCandidateRowsAsync(cancellationToken, request.CandidateId))
            .FirstOrDefault(c => c.CandidateId == request.CandidateId)
            ?? throw new KeyNotFoundException("Candidate not found in your company.");

        var (pack, version) = await RequirePublishedPackAsync(companyId, request.ConfigurationId, cancellationToken);
        var (errors, _) = ValidateCandidateForPack(candidateRow, pack, allowActiveReassign: false);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        var assignment = await CreateAssignmentSnapshotAsync(companyId, candidateRow, pack, version, request.EffectiveFromDate, cancellationToken);

        db.GobAuditLogs.Add(new GobAuditLog
        {
            CompanyId = companyId,
            ConfigurationId = pack.Id,
            Action = "AssignmentCreated",
            ActorUserId = currentUser.UserId,
            ActorName = await ResolveActorNameAsync(cancellationToken),
            Summary = $"Assigned published pack '{pack.Name}' v{version.VersionNumber}.0 to {candidateRow.FullName} ({candidateRow.Email}).",
            DetailsJson = JsonSerializer.Serialize(new
            {
                assignmentId = assignment.PublicId,
                candidateId = candidateRow.CandidateId,
                packCode = pack.Code,
                versionNumber = version.VersionNumber,
                notes = request.Notes,
            }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);

        if (request.SendInvitation)
        {
            await SendInvitationAsync(assignment.PublicId, isResend: false, cancellationToken);
        }

        return await GetAssignmentDetailAsync(assignment.PublicId, cancellationToken);
    }

    public async Task<BulkValidateGobAssignmentResponseDto> BulkValidateAsync(
        BulkValidateGobAssignmentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var (pack, version) = await RequirePublishedPackAsync(companyId, request.ConfigurationId, cancellationToken);
        var allRows = (await LoadCandidateRowsAsync(cancellationToken))
            .ToDictionary(r => r.CandidateId);

        var results = new List<BulkValidateGobCandidateResultDto>();
        foreach (var candId in request.CandidateIds.Distinct())
        {
            if (!allRows.TryGetValue(candId, out var row))
            {
                results.Add(new BulkValidateGobCandidateResultDto(
                    candId, $"Candidate #{candId}", "", "", false,
                    ["Candidate not found or outside your company scope."], []));
                continue;
            }

            var (errors, warnings) = ValidateCandidateForPack(row, pack, allowActiveReassign: false);
            results.Add(new BulkValidateGobCandidateResultDto(
                row.CandidateId, row.FullName, row.Email, row.CountryCode,
                errors.Count == 0, errors, warnings));
        }

        return new BulkValidateGobAssignmentResponseDto(
            pack.PublicId,
            pack.Name,
            version.VersionNumber,
            results.Count(r => r.IsEligible),
            results.Count(r => !r.IsEligible),
            results);
    }

    public async Task<GobAssignmentDetailDto> DirectInviteAsync(
        DirectInviteGobRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            throw new InvalidOperationException("Candidate First Name and Last Name are required.");
        if (string.IsNullOrWhiteSpace(request.Email) || !request.Email.Contains('@'))
            throw new InvalidOperationException("A valid candidate email address is required.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var (pack, version) = await RequirePublishedPackAsync(companyId, request.ConfigurationId, cancellationToken);

        var normalizedEmail = request.Email.Trim();
        var existingCandidate = await db.Candidates
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(c =>
                c.CompanyId == companyId &&
                !c.IsDeleted &&
                c.Email.ToLower() == normalizedEmail.ToLower(),
                cancellationToken);

        var now = DateTime.UtcNow;
        if (existingCandidate is null)
        {
            existingCandidate = new Candidate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = normalizedEmail,
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                Source = "DirectOnboardingInvite",
                Status = "OfferAccepted",
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? "Created via Global Onboarding Direct Invite." : request.Notes.Trim(),
                CreatedDate = now,
                CreatedBy = currentUser.UserId,
            };
            db.Candidates.Add(existingCandidate);
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            // Ensure no active assignment already exists for this candidate
            var hasActive = await db.GobCandidateAssignments
                .IgnoreQueryFilters()
                .AnyAsync(a =>
                    a.CompanyId == companyId &&
                    a.CandidateId == existingCandidate.Id &&
                    !a.IsDeleted &&
                    a.AssignmentStatus != "Cancelled",
                    cancellationToken);
            if (hasActive)
                throw new InvalidOperationException($"Candidate '{existingCandidate.Email}' already has an active Global Onboarding assignment.");

            if (!string.IsNullOrWhiteSpace(request.Phone) && string.IsNullOrWhiteSpace(existingCandidate.Phone))
                existingCandidate.Phone = request.Phone.Trim();
            if (string.Equals(existingCandidate.Status, "New", StringComparison.OrdinalIgnoreCase)
                || string.Equals(existingCandidate.Status, "Applied", StringComparison.OrdinalIgnoreCase)
                || string.Equals(existingCandidate.Status, "Offer Accepted", StringComparison.OrdinalIgnoreCase))
                existingCandidate.Status = "OfferAccepted";
            existingCandidate.ModifiedDate = now;
            await db.SaveChangesAsync(cancellationToken);
        }

        var rows = await LoadCandidateRowsAsync(cancellationToken, existingCandidate.Id);
        var candidateRow = rows.FirstOrDefault(r => r.CandidateId == existingCandidate.Id)
            ?? throw new InvalidOperationException("Unable to load newly created candidate for pack assignment.");

        // Apply direct-invite overrides onto the snapshot context
        var enrichedRow = candidateRow with
        {
            Position = string.IsNullOrWhiteSpace(request.Position) ? candidateRow.Position : request.Position.Trim(),
            JobRole = string.IsNullOrWhiteSpace(request.Position) ? candidateRow.JobRole : request.Position.Trim(),
            Department = string.IsNullOrWhiteSpace(request.Department) ? candidateRow.Department : request.Department.Trim(),
            WorkLocation = string.IsNullOrWhiteSpace(request.WorkLocation) ? candidateRow.WorkLocation : request.WorkLocation.Trim(),
            EmployeeType = string.IsNullOrWhiteSpace(request.EmployeeType) ? (candidateRow.EmployeeType ?? "Full-time") : request.EmployeeType.Trim(),
            OfferStatus = "Accepted",
        };

        var created = await CreateAssignmentSnapshotAsync(companyId, enrichedRow, pack, version, request.EffectiveFromDate, cancellationToken);
        if (request.SendInvitation)
        {
            await SendInvitationAsync(created.PublicId, isResend: false, cancellationToken);
        }

        return await GetAssignmentDetailAsync(created.PublicId, cancellationToken);
    }

    public async Task<BulkAssignGobResponseDto> BulkAssignAsync(
        BulkAssignGobPackRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var (pack, version) = await RequirePublishedPackAsync(companyId, request.ConfigurationId, cancellationToken);
        var allRows = (await LoadCandidateRowsAsync(cancellationToken))
            .ToDictionary(r => r.CandidateId);

        var items = new List<BulkAssignGobResultItemDto>();

        foreach (var candId in request.CandidateIds.Distinct())
        {
            if (!allRows.TryGetValue(candId, out var row))
            {
                items.Add(new BulkAssignGobResultItemDto(candId, $"Candidate #{candId}", false, null, "Candidate not found."));
                continue;
            }

            var (errors, _) = ValidateCandidateForPack(row, pack, allowActiveReassign: false);
            if (errors.Count > 0)
            {
                items.Add(new BulkAssignGobResultItemDto(candId, row.FullName, false, null, string.Join(" ", errors)));
                continue;
            }

            try
            {
                var created = await CreateAssignmentSnapshotAsync(companyId, row, pack, version, request.EffectiveFromDate, cancellationToken);
                if (request.SendInvitation)
                {
                    await SendInvitationAsync(created.PublicId, isResend: false, cancellationToken);
                }
                items.Add(new BulkAssignGobResultItemDto(candId, row.FullName, true, created.PublicId, null));
            }
            catch (Exception ex)
            {
                items.Add(new BulkAssignGobResultItemDto(candId, row.FullName, false, null, ex.Message));
            }
        }

        var succeeded = items.Count(i => i.Succeeded);
        if (succeeded > 0)
        {
            db.GobAuditLogs.Add(new GobAuditLog
            {
                CompanyId = companyId,
                ConfigurationId = pack.Id,
                Action = "BulkAssignment",
                ActorUserId = currentUser.UserId,
                ActorName = await ResolveActorNameAsync(cancellationToken),
                Summary = $"Bulk assigned '{pack.Name}' v{version.VersionNumber}.0 to {succeeded} candidate(s) ({items.Count - succeeded} skipped).",
                DetailsJson = JsonSerializer.Serialize(new { packCode = pack.Code, versionNumber = version.VersionNumber, succeeded, failed = items.Count - succeeded }, JsonOpts),
                CreatedDate = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return new BulkAssignGobResponseDto(succeeded, items.Count - succeeded, items);
    }

    public async Task<GobAssignmentDetailDto> GetAssignmentDetailAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var assignment = await db.GobCandidateAssignments
            .AsNoTracking()
            .Include(a => a.Stages.OrderBy(s => s.StageOrder))
            .FirstOrDefaultAsync(a => a.CompanyId == companyId && a.PublicId == assignmentId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Candidate assignment not found.");

        var candRow = (await LoadCandidateRowsAsync(cancellationToken, assignment.CandidateId))
            .FirstOrDefault(c => c.CandidateId == assignment.CandidateId);

        var configPublicId = await db.GobOnboardingConfigurations
            .AsNoTracking()
            .Where(c => c.Id == assignment.ConfigurationId)
            .Select(c => c.PublicId)
            .FirstOrDefaultAsync(cancellationToken);

        var versionPublicId = await db.GobConfigurationVersions
            .AsNoTracking()
            .Where(v => v.Id == assignment.PublishedVersionId)
            .Select(v => v.PublicId)
            .FirstOrDefaultAsync(cancellationToken);

        var auditEntries = await GetAssignmentAuditAsync(assignmentId, cancellationToken);

        // Collapse duplicate stage-code rows in the journey snapshot (keep Induction Kit stage).
        var timelineStages = assignment.Stages
            .Where(s => s.IsApplicable)
            .GroupBy(s => s.StageCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(s => s.Id).First())
            .OrderBy(s => s.StageOrder)
            .ToList();

        var applicableStages = timelineStages;
        var completedStages = applicableStages.Count(GlobalOnboardingRuntimeHelpers.IsStageDone);
        var progressPct = applicableStages.Count == 0 ? 0 : (int)Math.Round(completedStages * 100.0 / applicableStages.Count);

        return new GobAssignmentDetailDto(
            assignment.PublicId,
            assignment.CandidateId,
            candRow?.FullName ?? $"Candidate #{assignment.CandidateId}",
            candRow?.Email ?? "",
            candRow?.Position ?? assignment.JobRole ?? "—",
            candRow?.CompanyName ?? "Company",
            assignment.CountryCode,
            assignment.CountryName,
            assignment.LegalEntityName,
            assignment.DepartmentName,
            assignment.EmployeeType,
            configPublicId,
            versionPublicId,
            assignment.PackNameSnapshot,
            assignment.PackCodeSnapshot,
            assignment.PackVersionNumber,
            ResolveDisplayAssignmentStatus(assignment.AssignmentStatus, assignment.InvitationStatus),
            assignment.InvitationStatus,
            assignment.InvitationSentAtUtc,
            assignment.InvitationExpiresAtUtc,
            assignment.InvitationAttempts,
            assignment.LastInvitationError,
            assignment.AssignedAtUtc,
            assignment.EffectiveFromDate,
            assignment.AssignedByName,
            assignment.StartedAtUtc,
            assignment.HeldAtUtc,
            assignment.HoldReason,
            assignment.CompletedAtUtc,
            assignment.CancelledAtUtc,
            assignment.CancellationReason,
            completedStages,
            applicableStages.Count,
            progressPct,
            timelineStages.Select((s, idx) => new GobAssignmentStageDetailDto(
                s.PublicId,
                s.StageCode,
                s.StageNameSnapshot,
                s.StageType,
                s.IconKey,
                idx + 1,
                s.IsApplicable,
                s.IsMandatory,
                s.IsConditional,
                s.ConditionSummary,
                s.StageOwner,
                s.StageStatus,
                s.StartedAtUtc,
                s.SubmittedAtUtc,
                s.ReviewedAtUtc,
                s.CompletedAtUtc)).ToList(),
            auditEntries);
    }

    public async Task<GobAssignmentDetailDto> ReassignPackAsync(
        Guid assignmentId,
        ReassignGobPackRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new InvalidOperationException("A reason is required to reassign an onboarding pack.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var existing = await db.GobCandidateAssignments
            .FirstOrDefaultAsync(a => a.CompanyId == companyId && a.PublicId == assignmentId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Existing assignment not found.");

        if (existing.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Cannot reassign a completed onboarding workflow.");

        var candRow = (await LoadCandidateRowsAsync(cancellationToken, existing.CandidateId))
            .FirstOrDefault(c => c.CandidateId == existing.CandidateId)
            ?? throw new KeyNotFoundException("Candidate not found.");

        var (newPack, newVersion) = await RequirePublishedPackAsync(companyId, request.NewConfigurationId, cancellationToken);
        var (errors, _) = ValidateCandidateForPack(candRow, newPack, allowActiveReassign: true);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(" ", errors));

        // Soft-cancel old assignment cleanly while preserving its immutable history
        existing.AssignmentStatus = "Cancelled";
        existing.CancelledAtUtc = DateTime.UtcNow;
        existing.CancelledByUserId = currentUser.UserId;
        existing.CancellationReason = $"Reassigned to '{newPack.Name}' v{newVersion.VersionNumber}.0: {request.Reason.Trim()}";
        existing.ModifiedDate = DateTime.UtcNow;

        var replacement = await CreateAssignmentSnapshotAsync(companyId, candRow, newPack, newVersion, existing.EffectiveFromDate, cancellationToken);
        existing.SupersededByAssignmentId = replacement.Id;

        db.GobAuditLogs.Add(new GobAuditLog
        {
            CompanyId = companyId,
            ConfigurationId = newPack.Id,
            Action = "AssignmentReassigned",
            ActorUserId = currentUser.UserId,
            ActorName = await ResolveActorNameAsync(cancellationToken),
            Summary = $"Reassigned {candRow.FullName} from '{existing.PackNameSnapshot}' v{existing.PackVersionNumber}.0 to '{newPack.Name}' v{newVersion.VersionNumber}.0.",
            DetailsJson = JsonSerializer.Serialize(new
            {
                previousAssignmentId = existing.PublicId,
                assignmentId = replacement.PublicId,
                candidateId = candRow.CandidateId,
                reason = request.Reason.Trim(),
            }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);

        if (request.SendInvitation)
        {
            await SendInvitationAsync(replacement.PublicId, isResend: false, cancellationToken);
        }

        return await GetAssignmentDetailAsync(replacement.PublicId, cancellationToken);
    }

    public async Task<GobAssignmentDetailDto> CancelAssignmentAsync(
        Guid assignmentId,
        CancelGobAssignmentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new InvalidOperationException("Cancellation reason is required.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var existing = await db.GobCandidateAssignments
            .FirstOrDefaultAsync(a => a.CompanyId == companyId && a.PublicId == assignmentId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment not found.");

        if (existing.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Completed onboarding assignments cannot be cancelled.");
        if (existing.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Assignment is already cancelled.");

        existing.AssignmentStatus = "Cancelled";
        existing.CancelledAtUtc = DateTime.UtcNow;
        existing.CancelledByUserId = currentUser.UserId;
        existing.CancellationReason = request.Reason.Trim();
        existing.ModifiedDate = DateTime.UtcNow;

        db.GobAuditLogs.Add(new GobAuditLog
        {
            CompanyId = companyId,
            ConfigurationId = existing.ConfigurationId,
            Action = "AssignmentCancelled",
            ActorUserId = currentUser.UserId,
            ActorName = await ResolveActorNameAsync(cancellationToken),
            Summary = $"Cancelled assignment of '{existing.PackNameSnapshot}' v{existing.PackVersionNumber}.0. Reason: {request.Reason.Trim()}",
            DetailsJson = JsonSerializer.Serialize(new
            {
                assignmentId = existing.PublicId,
                candidateId = existing.CandidateId,
                reason = request.Reason.Trim(),
            }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetAssignmentDetailAsync(existing.PublicId, cancellationToken);
    }

    public async Task<GobAssignmentDetailDto> HoldAssignmentAsync(
        Guid assignmentId,
        HoldGobAssignmentRequestDto request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new InvalidOperationException("A reason is required to place an assignment on hold.");

        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var existing = await db.GobCandidateAssignments
            .FirstOrDefaultAsync(a => a.CompanyId == companyId && a.PublicId == assignmentId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment not found.");

        if (existing.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
            existing.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Cannot hold an assignment in '{existing.AssignmentStatus}' status.");

        existing.AssignmentStatus = "OnHold";
        existing.HeldAtUtc = DateTime.UtcNow;
        existing.HoldReason = request.Reason.Trim();
        existing.ModifiedDate = DateTime.UtcNow;

        db.GobAuditLogs.Add(new GobAuditLog
        {
            CompanyId = companyId,
            ConfigurationId = existing.ConfigurationId,
            Action = "AssignmentHeld",
            ActorUserId = currentUser.UserId,
            ActorName = await ResolveActorNameAsync(cancellationToken),
            Summary = $"Placed assignment '{existing.PackNameSnapshot}' v{existing.PackVersionNumber}.0 on hold. Reason: {request.Reason.Trim()}",
            DetailsJson = JsonSerializer.Serialize(new { assignmentId = existing.PublicId, candidateId = existing.CandidateId, reason = request.Reason.Trim() }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetAssignmentDetailAsync(existing.PublicId, cancellationToken);
    }

    public async Task<GobAssignmentDetailDto> ResumeAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var existing = await db.GobCandidateAssignments
            .FirstOrDefaultAsync(a => a.CompanyId == companyId && a.PublicId == assignmentId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment not found.");

        if (!existing.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Only assignments currently On Hold can be resumed.");

        existing.AssignmentStatus = existing.StartedAtUtc.HasValue
            ? "InProgress"
            : existing.InvitationSentAtUtc.HasValue
                ? "InvitationSent"
                : "Assigned";
        existing.HeldAtUtc = null;
        existing.HoldReason = null;
        existing.ModifiedDate = DateTime.UtcNow;

        db.GobAuditLogs.Add(new GobAuditLog
        {
            CompanyId = companyId,
            ConfigurationId = existing.ConfigurationId,
            Action = "AssignmentResumed",
            ActorUserId = currentUser.UserId,
            ActorName = await ResolveActorNameAsync(cancellationToken),
            Summary = $"Resumed assignment '{existing.PackNameSnapshot}' v{existing.PackVersionNumber}.0 ({existing.AssignmentStatus}).",
            DetailsJson = JsonSerializer.Serialize(new { assignmentId = existing.PublicId, candidateId = existing.CandidateId, status = existing.AssignmentStatus }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });

        await db.SaveChangesAsync(cancellationToken);
        return await GetAssignmentDetailAsync(existing.PublicId, cancellationToken);
    }

    public async Task<GobInvitationResultDto> ExtendInvitationExpiryAsync(
        Guid assignmentId,
        ExtendGobInvitationExpiryRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var days = Math.Clamp(request.ExtraDays, 1, 60);
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var existing = await db.GobCandidateAssignments
            .FirstOrDefaultAsync(a => a.CompanyId == companyId && a.PublicId == assignmentId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment not found.");

        if (existing.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) ||
            existing.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Cannot extend invitation expiry for '{existing.AssignmentStatus}' assignment.");

        var baseDate = existing.InvitationExpiresAtUtc.HasValue && existing.InvitationExpiresAtUtc.Value > DateTime.UtcNow
            ? existing.InvitationExpiresAtUtc.Value
            : DateTime.UtcNow;
        existing.InvitationExpiresAtUtc = baseDate.AddDays(days);
        existing.ModifiedDate = DateTime.UtcNow;

        db.GobAuditLogs.Add(new GobAuditLog
        {
            CompanyId = companyId,
            ConfigurationId = existing.ConfigurationId,
            Action = "InvitationExpiryExtended",
            ActorUserId = currentUser.UserId,
            ActorName = await ResolveActorNameAsync(cancellationToken),
            Summary = $"Extended onboarding invitation expiry by {days} day(s) to {existing.InvitationExpiresAtUtc:yyyy-MM-dd}.",
            DetailsJson = JsonSerializer.Serialize(new { assignmentId = existing.PublicId, extraDays = days, expiresAtUtc = existing.InvitationExpiresAtUtc }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });

        await db.SaveChangesAsync(cancellationToken);

        return new GobInvitationResultDto(
            existing.PublicId,
            existing.InvitationStatus,
            existing.InvitationSentAtUtc,
            existing.InvitationAttempts,
            true,
            $"Invitation expiry extended by {days} day(s) until {existing.InvitationExpiresAtUtc:dd MMM yyyy}.");
    }

    public async Task<GobTrackerResponseDto> GetTrackerAsync(
        string? status,
        string? countryCode,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var now = DateTime.UtcNow;

        var assignments = await db.GobCandidateAssignments
            .AsNoTracking()
            .Include(a => a.Stages.OrderBy(s => s.StageOrder))
            .Where(a => a.CompanyId == companyId && !a.IsDeleted && a.AssignmentStatus != "Cancelled")
            .OrderByDescending(a => a.AssignedAtUtc)
            .ToListAsync(cancellationToken);

        var candLookup = (await LoadCandidateRowsAsync(cancellationToken))
            .ToDictionary(c => c.CandidateId);

        var convertedEmployeeIds = assignments
            .Where(a => a.ConvertedEmployeeId.HasValue)
            .Select(a => a.ConvertedEmployeeId!.Value)
            .Distinct()
            .ToList();
        var convertedEmployees = convertedEmployeeIds.Count == 0
            ? new Dictionary<long, (Guid PublicId, string EmployeeCode)>()
            : await db.Employees
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(e => convertedEmployeeIds.Contains(e.Id))
                .Select(e => new { e.Id, e.PublicId, e.EmployeeCode })
                .ToDictionaryAsync(
                    e => e.Id,
                    e => (e.PublicId, e.EmployeeCode),
                    cancellationToken);

        var rows = new List<GobTrackerRowDto>(assignments.Count);
        foreach (var a in assignments)
        {
            candLookup.TryGetValue(a.CandidateId, out var cand);
            var applicable = a.Stages.Where(s => s.IsApplicable).OrderBy(s => s.StageOrder).ToList();
            // Count Submitted / UnderReview / Approved / Completed so HR Review inbox sees in-flight packs.
            static bool IsDone(GobCandidateAssignmentStage s) =>
                s.IsExceptionApproved ||
                s.StageStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase) ||
                s.StageStatus.Equals("UnderReview", StringComparison.OrdinalIgnoreCase) ||
                s.StageStatus.Equals("Approved", StringComparison.OrdinalIgnoreCase) ||
                s.StageStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) ||
                s.StageStatus.Equals("Resubmitted", StringComparison.OrdinalIgnoreCase) ||
                s.StageStatus.Equals("Exception", StringComparison.OrdinalIgnoreCase);
            var completed = applicable.Count(IsDone);
            var pct = applicable.Count == 0 ? 0 : (int)Math.Round(completed * 100.0 / applicable.Count);
            var currentStage = applicable.FirstOrDefault(s => !IsDone(s))?.StageNameSnapshot;
            var isOverdue = !a.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) &&
                            a.InvitationExpiresAtUtc.HasValue && a.InvitationExpiresAtUtc.Value < now;

            Guid? convertedPublicId = null;
            string? convertedCode = a.ConvertedEmployeeCode;
            if (a.ConvertedEmployeeId is long empId && convertedEmployees.TryGetValue(empId, out var empInfo))
            {
                convertedPublicId = empInfo.PublicId;
                if (string.IsNullOrWhiteSpace(convertedCode))
                    convertedCode = empInfo.EmployeeCode;
            }

            rows.Add(new GobTrackerRowDto(
                a.PublicId,
                a.CandidateId,
                cand?.CandidateCode ?? $"CAN-{a.CandidateId:D5}",
                cand?.FullName ?? $"Candidate #{a.CandidateId}",
                cand?.Email ?? "",
                cand?.Position ?? a.JobRole ?? "—",
                cand?.RequisitionCode,
                cand?.OfferNumber,
                a.CountryCode,
                a.CountryName,
                a.PackNameSnapshot,
                a.PackCodeSnapshot,
                a.PackVersionNumber,
                a.AssignmentStatus,
                a.InvitationStatus,
                a.InvitationSentAtUtc,
                a.InvitationExpiresAtUtc,
                a.AssignedAtUtc,
                a.EffectiveFromDate,
                a.ModifiedDate ?? a.AssignedAtUtc,
                a.CompletedAtUtc,
                currentStage,
                completed,
                applicable.Count,
                pct,
                isOverdue,
                convertedPublicId,
                convertedCode));
        }

        var summary = new GobTrackerSummaryDto(
            TotalTracked: rows.Count,
            Assigned: rows.Count(r => r.AssignmentStatus.Equals("Assigned", StringComparison.OrdinalIgnoreCase) || r.AssignmentStatus.Equals("InvitationSent", StringComparison.OrdinalIgnoreCase)),
            InProgress: rows.Count(r =>
                r.AssignmentStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)
                || r.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)
                || r.InvitationStatus.Equals("PackageSubmitted", StringComparison.OrdinalIgnoreCase)),
            OnHold: rows.Count(r => r.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase)),
            Completed: rows.Count(r => r.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)),
            Overdue: rows.Count(r => r.IsOverdue));

        IEnumerable<GobTrackerRowDto> filtered = rows.Select(r => r with
        {
            AssignmentStatus = ResolveDisplayAssignmentStatus(r.AssignmentStatus, r.InvitationStatus),
        });
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            filtered = status.Trim().ToLowerInvariant() switch
            {
                "assigned" => filtered.Where(r => r.AssignmentStatus.Equals("Assigned", StringComparison.OrdinalIgnoreCase) || r.AssignmentStatus.Equals("InvitationSent", StringComparison.OrdinalIgnoreCase)),
                "inprogress" or "in_progress" => filtered.Where(r =>
                    r.AssignmentStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)
                    || r.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)),
                "submitted" => filtered.Where(r => r.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)),
                "onhold" or "on_hold" => filtered.Where(r => r.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase)),
                "completed" => filtered.Where(r => r.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)),
                "overdue" => filtered.Where(r => r.IsOverdue),
                _ => filtered,
            };
        }

        if (!string.IsNullOrWhiteSpace(countryCode))
            filtered = filtered.Where(r => r.CountryCode.Equals(countryCode.Trim(), StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim();
            filtered = filtered.Where(r =>
                r.CandidateName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.CandidateEmail.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.PackName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (r.RequisitionCode?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.OfferNumber?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return new GobTrackerResponseDto(summary, filtered.ToList());
    }

    public async Task<GobInvitationResultDto> SendInvitationAsync(
        Guid assignmentId,
        bool isResend,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        // Load assignment alone (tracked) — stages are read AsNoTracking to avoid VersionNo concurrency
        // when invite/resend races with GetDetail or a double-click resend.
        var assignment = await db.GobCandidateAssignments
            .FirstOrDefaultAsync(a => a.CompanyId == companyId && a.PublicId == assignmentId && !a.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Assignment not found.");

        if (assignment.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) ||
            assignment.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Cannot send invitation for an assignment in '{assignment.AssignmentStatus}' status.");
        }

        var candidate = await db.Candidates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == assignment.CandidateId && c.CompanyId == companyId && !c.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Candidate record not found.");

        if (string.IsNullOrWhiteSpace(candidate.Email))
            throw new InvalidOperationException("Candidate does not have an email address configured.");

        var stageSnapshots = await db.GobCandidateAssignmentStages
            .AsNoTracking()
            .Where(s => s.AssignmentId == assignment.Id)
            .OrderBy(s => s.StageOrder)
            .ToListAsync(cancellationToken);

        // Generate cryptographically secure token; store ONLY SHA-256 hash
        var rawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var tokenHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

        assignment.InvitationTokenHash = tokenHash;
        assignment.InvitationExpiresAtUtc = DateTime.UtcNow.AddDays(7);
        assignment.InvitationAttempts += 1;
        assignment.ModifiedDate = DateTime.UtcNow;

        bool deliveredToProvider = false;
        string message;

        var portalPath = $"/global-onboarding/portal/{rawToken}";
        var publicBaseUrl = (configuration["App:PublicUrl"] ?? "http://localhost:5175").TrimEnd('/');
        var portalFullUrl = $"{publicBaseUrl}{portalPath}";

        if (!emailSender.IsConfigured)
        {
            assignment.InvitationStatus = "Failed";
            assignment.LastInvitationError = "SMTP email provider is not configured in this environment.";
            message = "Secure invitation token generated (copy the portal link below). SMTP email delivery is not configured in this environment.";
        }
        else
        {
            try
            {
                var companyName = await db.Companies
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Where(c => c.Id == companyId)
                    .Select(c => c.Name)
                    .FirstOrDefaultAsync(cancellationToken) ?? "HRMS";
                var expiryText = assignment.InvitationExpiresAtUtc?.ToString("dd MMM yyyy") ?? "7 days";
                // Distinct subject on resend so Gmail does not silently fold into an older conversation.
                var subject = isResend
                    ? $"Action Required: Complete Your Onboarding – {assignment.PackNameSnapshot} (Resent {DateTime.UtcNow:dd MMM HH:mm} UTC)"
                    : $"Action Required: Complete Your Onboarding – {assignment.PackNameSnapshot}";
                var documentChecklist = GlobalOnboardingRuntimeHelpers.BuildCandidateInviteDocumentChecklist(
                    assignment.CountryCode,
                    stageSnapshots);
                var journeySummary = GlobalOnboardingRuntimeHelpers.BuildInviteJourneySummary(stageSnapshots);
                var documentsHtml = GlobalOnboardingRuntimeHelpers.BuildInviteDocumentsHtml(documentChecklist);
                var (logoHtml, logoAttachments) = BuildInviteBrandLogoMarkup();
                var htmlBody = $"""
                    <div style="font-family:'Segoe UI',Arial,sans-serif;max-width:640px;margin:0 auto;background:#0f1115;color:#f3f4f6;border-radius:12px;overflow:hidden;border:1px solid #262a33;">
                      <div style="background:linear-gradient(135deg,#181c24,#11141a);padding:24px 28px;border-bottom:2px solid #d4af37;">
                        {logoHtml}
                        <div style="font-size:12px;letter-spacing:1.2px;text-transform:uppercase;color:#d4af37;font-weight:700;">{System.Net.WebUtility.HtmlEncode(companyName)} · Global Onboarding</div>
                        <h2 style="margin:8px 0 0;font-size:22px;color:#ffffff;">Welcome, {System.Net.WebUtility.HtmlEncode(candidate.FirstName)}!</h2>
                      </div>
                      <div style="padding:24px 28px;line-height:1.6;font-size:14px;color:#d1d5db;">
                        <p style="margin-top:0;">We are excited to welcome you! Your personalized onboarding journey has been prepared under <strong>{System.Net.WebUtility.HtmlEncode(assignment.PackNameSnapshot)}</strong> (v{assignment.PackVersionNumber}.0 · {System.Net.WebUtility.HtmlEncode(assignment.CountryName)}).</p>
                        <div style="background:#161a22;border:1px solid #2a303c;border-radius:8px;padding:14px 16px;margin:16px 0;font-size:13px;">
                          <div><strong>Onboarding Pack:</strong> {System.Net.WebUtility.HtmlEncode(assignment.PackNameSnapshot)}</div>
                          <div><strong>Country / Entity:</strong> {System.Net.WebUtility.HtmlEncode(assignment.CountryName)}</div>
                          <div><strong>Link Valid Until:</strong> {System.Net.WebUtility.HtmlEncode(expiryText)}</div>
                        </div>
                        <p>{journeySummary}</p>
                        {documentsHtml}
                        <p style="margin:24px 0;text-align:center;">
                          <a href="{System.Net.WebUtility.HtmlEncode(portalFullUrl)}" style="display:inline-block;background:#d4af37;color:#11141a;font-weight:700;text-decoration:none;padding:12px 26px;border-radius:8px;font-size:14px;">Open Candidate Onboarding Portal</a>
                        </p>
                        <p style="font-size:12px;color:#9ca3af;word-break:break-all;">If the button above does not open, copy and paste this secure link into your browser:<br/><a href="{System.Net.WebUtility.HtmlEncode(portalFullUrl)}" style="color:#e5c869;">{System.Net.WebUtility.HtmlEncode(portalFullUrl)}</a></p>
                      </div>
                    </div>
                    """;
                using var mailCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                mailCts.CancelAfter(TimeSpan.FromSeconds(12));
                await emailSender.SendAsync(candidate.Email, subject, htmlBody, logoAttachments, mailCts.Token);
                deliveredToProvider = true;
                assignment.InvitationStatus = isResend ? "Resent" : "Sent";
                assignment.InvitationSentAtUtc = DateTime.UtcNow;
                assignment.LastInvitationError = null;
                if (assignment.AssignmentStatus.Equals("Assigned", StringComparison.OrdinalIgnoreCase))
                    assignment.AssignmentStatus = "InvitationSent";
                message = isResend
                    ? $"Onboarding invitation resent to {candidate.Email}."
                    : $"Onboarding invitation sent to {candidate.Email}.";
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning("Global Onboarding invitation email timed out after 12s for assignment {AssignmentId}.", assignment.PublicId);
                assignment.InvitationStatus = "Failed";
                assignment.LastInvitationError = "SMTP server did not respond within 12 seconds.";
                message = "Candidate assigned and portal link generated, but SMTP timed out. Copy the portal link below or click Resend.";
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Global Onboarding invitation email failed for assignment {AssignmentId}.", assignment.PublicId);
                assignment.InvitationStatus = "Failed";
                assignment.LastInvitationError = ex.Message.Length > 380 ? ex.Message[..380] : ex.Message;
                message = $"Email delivery failed: {ex.Message}";
            }
        }

        db.GobAuditLogs.Add(new GobAuditLog
        {
            CompanyId = companyId,
            ConfigurationId = assignment.ConfigurationId,
            Action = isResend ? "InvitationResent" : "InvitationSent",
            ActorUserId = currentUser.UserId,
            ActorName = await ResolveActorNameAsync(cancellationToken),
            Summary = $"{(isResend ? "Resent" : "Sent")} onboarding invitation to {candidate.Email} ({assignment.InvitationStatus}).",
            DetailsJson = JsonSerializer.Serialize(new
            {
                assignmentId = assignment.PublicId,
                candidateId = assignment.CandidateId,
                status = assignment.InvitationStatus,
                attempts = assignment.InvitationAttempts,
            }, JsonOpts),
            CreatedDate = DateTime.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            // SMTP may already have accepted the message; persist invitation fields without the stale rowversion.
            logger.LogWarning(ex,
                "Concurrency while saving invitation for assignment {AssignmentId}; applying direct update.",
                assignment.PublicId);
            db.ChangeTracker.Clear();
            var sentAt = deliveredToProvider ? DateTime.UtcNow : assignment.InvitationSentAtUtc;
            var status = deliveredToProvider
                ? (isResend ? "Resent" : "Sent")
                : assignment.InvitationStatus;
            var expires = DateTime.UtcNow.AddDays(7);
            await db.GobCandidateAssignments
                .Where(a => a.Id == assignment.Id)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(a => a.InvitationTokenHash, tokenHash)
                    .SetProperty(a => a.InvitationExpiresAtUtc, expires)
                    .SetProperty(a => a.InvitationAttempts, a => a.InvitationAttempts + 1)
                    .SetProperty(a => a.InvitationStatus, status)
                    .SetProperty(a => a.InvitationSentAtUtc, sentAt)
                    .SetProperty(a => a.LastInvitationError, deliveredToProvider ? null : assignment.LastInvitationError)
                    .SetProperty(a => a.ModifiedDate, DateTime.UtcNow)
                    .SetProperty(a => a.AssignmentStatus,
                        a => a.AssignmentStatus == "Assigned" && deliveredToProvider ? "InvitationSent" : a.AssignmentStatus),
                    cancellationToken);
            assignment.InvitationTokenHash = tokenHash;
            assignment.InvitationExpiresAtUtc = expires;
            assignment.InvitationStatus = status;
            assignment.InvitationSentAtUtc = sentAt;
        }

        return new GobInvitationResultDto(
            assignment.PublicId,
            assignment.InvitationStatus,
            assignment.InvitationSentAtUtc,
            assignment.InvitationAttempts,
            deliveredToProvider,
            message,
            portalPath);
    }

    public async Task<IReadOnlyList<GobAuditLogDto>> GetAssignmentAuditAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);
        var token = assignmentId.ToString();

        var logs = await db.GobAuditLogs
            .AsNoTracking()
            .Where(l => l.CompanyId == companyId && l.DetailsJson != null && l.DetailsJson.Contains(token))
            .OrderByDescending(l => l.CreatedDate)
            .Take(50)
            .ToListAsync(cancellationToken);

        return logs.Select(l => new GobAuditLogDto(
            l.PublicId,
            l.Action,
            l.ActorName,
            l.Summary,
            l.CreatedDate)).ToList();
    }

    // ─── Internal Helpers ─────────────────────────────────────────────────────────────────────

    private async Task<List<GobAssignmentCandidateRowDto>> LoadCandidateRowsAsync(
        CancellationToken cancellationToken,
        long? candidateIdFilter = null)
    {
        var companyId = await ResolveCompanyIdAsync(cancellationToken);

        var candidatesQuery = db.Candidates
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Company)
            .Include(c => c.JobPosting!).ThenInclude(jp => jp.Department)
            .Include(c => c.JobPosting!).ThenInclude(jp => jp.Designation)
            .Include(c => c.JobPosting!).ThenInclude(jp => jp.Branch)
            .Include(c => c.OfferLetters.Where(o => !o.IsDeleted))
                .ThenInclude(o => o.Department)
            .Include(c => c.OfferLetters.Where(o => !o.IsDeleted))
                .ThenInclude(o => o.Designation)
            .Where(c => c.CompanyId == companyId && !c.IsDeleted && c.MergedIntoCandidateId == null);

        if (candidateIdFilter.HasValue)
            candidatesQuery = candidatesQuery.Where(c => c.Id == candidateIdFilter.Value);

        var candidates = await candidatesQuery
            .OrderByDescending(c => c.CreatedDate)
            .ToListAsync(cancellationToken);

        // Project only list fields — never Include Stages (StageSnapshotJson is huge and was timing out Assignments).
        var assignmentsQuery = db.GobCandidateAssignments
            .AsNoTracking()
            .Where(a => a.CompanyId == companyId && !a.IsDeleted);

        if (candidateIdFilter.HasValue)
            assignmentsQuery = assignmentsQuery.Where(a => a.CandidateId == candidateIdFilter.Value);

        var assignmentSummaries = await assignmentsQuery
            .OrderByDescending(a => a.AssignedAtUtc)
            .Select(a => new
            {
                a.CandidateId,
                a.PublicId,
                a.ConfigurationId,
                a.PackNameSnapshot,
                a.PackCodeSnapshot,
                a.PackVersionNumber,
                a.CountryCode,
                a.CountryName,
                a.AssignmentStatus,
                a.InvitationStatus,
                a.InvitationSentAtUtc,
                a.AssignedAtUtc,
                ApplicableCount = a.Stages.Count(s => s.IsApplicable),
                CompletedCount = a.Stages.Count(s =>
                    s.IsApplicable && (
                        s.StageStatus == "Completed"
                        || s.StageStatus == "Approved"
                        || s.StageStatus == "Submitted"
                        || s.StageStatus == "UnderReview"
                        || s.StageStatus == "Resubmitted"
                        || s.StageStatus == "Exception")),
            })
            .ToListAsync(cancellationToken);

        var configPublicIds = await db.GobOnboardingConfigurations
            .AsNoTracking()
            .Where(c => c.CompanyId == companyId)
            .ToDictionaryAsync(c => c.Id, c => c.PublicId, cancellationToken);

        var latestAssignmentByCandidate = assignmentSummaries
            .GroupBy(a => a.CandidateId)
            .ToDictionary(
                g => g.Key,
                g => g.FirstOrDefault(a => !a.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)) ?? g.First());

        var rows = new List<GobAssignmentCandidateRowDto>(candidates.Count);

        foreach (var cand in candidates)
        {
            var latestOffer = cand.OfferLetters.OrderByDescending(o => o.OfferDate).ThenByDescending(o => o.Id).FirstOrDefault();
            var fullName = $"{cand.FirstName} {cand.LastName}".Trim();
            var initials = BuildInitials(cand.FirstName, cand.LastName);
            var hiringCountryCode = NormalizeCountryCode(cand.JobPosting?.Branch?.CountryCode ?? cand.Company?.CountryCode);
            var hiringCountryName = ResolveCountryName(hiringCountryCode, cand.JobPosting?.Branch?.Country ?? cand.Company?.Country);
            var department = latestOffer?.Department?.Name ?? cand.JobPosting?.Department?.Name;
            var position = cand.JobPosting?.Title ?? latestOffer?.Designation?.Name ?? "General Applicant";
            var jobRole = latestOffer?.Designation?.Name ?? cand.JobPosting?.Designation?.Name ?? position;
            var employeeType = cand.JobPosting?.EmploymentType ?? "Full-Time";
            var workLocation = cand.JobPosting?.Branch?.City ?? cand.JobPosting?.Branch?.Name ?? cand.Company?.City;
            var legalEntity = cand.Company?.LegalName ?? cand.Company?.Name;
            var offerStatus = NormalizeOfferStatus(latestOffer?.Status, cand.Status);

            var (isEligible, eligibilityReason) = EvaluateCandidateEligibility(cand.Status, offerStatus);

            latestAssignmentByCandidate.TryGetValue(cand.Id, out var assignment);
            var hasActiveOrCompleted = assignment is not null && !assignment.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase);

            // Prefer pack/assignment country once a pack is assigned (UAE pack must show UAE, not hiring-company India).
            var countryCode = hasActiveOrCompleted && !string.IsNullOrWhiteSpace(assignment!.CountryCode)
                ? NormalizeCountryCode(assignment.CountryCode)
                : hiringCountryCode;
            var countryName = hasActiveOrCompleted && !string.IsNullOrWhiteSpace(assignment!.CountryName)
                ? assignment.CountryName
                : hiringCountryName;

            var applicableCount = hasActiveOrCompleted ? assignment!.ApplicableCount : 0;
            var completedCount = hasActiveOrCompleted ? assignment!.CompletedCount : 0;
            var progressPct = applicableCount == 0 ? 0 : (int)Math.Round(completedCount * 100.0 / applicableCount);

            Guid? assignedPackPublicId = null;
            if (hasActiveOrCompleted && configPublicIds.TryGetValue(assignment!.ConfigurationId, out var pid))
                assignedPackPublicId = pid;

            var displayAssignmentStatus = hasActiveOrCompleted
                ? ResolveDisplayAssignmentStatus(assignment!.AssignmentStatus, assignment.InvitationStatus)
                : (assignment?.AssignmentStatus ?? "Unassigned");

            rows.Add(new GobAssignmentCandidateRowDto(
                cand.Id,
                cand.PublicId,
                $"CAN-{cand.Id:D5}",
                fullName,
                initials,
                cand.Email,
                cand.Phone,
                position,
                cand.JobPosting?.JobCode,
                cand.CompanyId,
                cand.Company?.Name ?? "Company",
                legalEntity,
                countryCode,
                countryName,
                department,
                jobRole,
                employeeType,
                workLocation,
                cand.Status,
                offerStatus,
                latestOffer?.OfferNumber,
                latestOffer?.JoinDate,
                isEligible,
                eligibilityReason,
                hasActiveOrCompleted ? assignment!.PublicId : null,
                assignedPackPublicId,
                hasActiveOrCompleted ? assignment!.PackNameSnapshot : null,
                hasActiveOrCompleted ? assignment!.PackCodeSnapshot : null,
                hasActiveOrCompleted ? assignment!.PackVersionNumber : null,
                displayAssignmentStatus,
                hasActiveOrCompleted ? assignment!.InvitationStatus : null,
                hasActiveOrCompleted ? assignment!.InvitationSentAtUtc : null,
                completedCount,
                applicableCount,
                progressPct,
                hasActiveOrCompleted ? assignment!.AssignedAtUtc : null));
        }

        return rows;
    }

    private async Task<(GobOnboardingConfiguration Pack, GobConfigurationVersion Version)> RequirePublishedPackAsync(
        long companyId,
        Guid configurationPublicId,
        CancellationToken cancellationToken)
    {
        var pack = await db.GobOnboardingConfigurations
            .AsNoTracking()
            .Include(c => c.Stages.Where(s => !s.IsDeleted).OrderBy(s => s.SortOrder))
            .FirstOrDefaultAsync(c => c.CompanyId == companyId && c.PublicId == configurationPublicId && !c.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Onboarding pack not found.");

        if (!pack.Status.Equals("Published", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Only Published onboarding packs can be assigned. '{pack.Name}' is currently '{pack.Status}'.");

        var latestVersion = await db.GobConfigurationVersions
            .AsNoTracking()
            .Where(v => v.ConfigurationId == pack.Id && !v.IsDeleted)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException($"Published pack '{pack.Name}' has no published version snapshot.");

        return (pack, latestVersion);
    }

    private async Task<GobCandidateAssignment> CreateAssignmentSnapshotAsync(
        long companyId,
        GobAssignmentCandidateRowDto candidateRow,
        GobOnboardingConfiguration pack,
        GobConfigurationVersion version,
        DateOnly? effectiveFromDate,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var enabledStages = pack.Stages.Where(s => !s.IsDeleted && s.IsEnabled).OrderBy(s => s.SortOrder).ToList();

        var snapshotPayload = new
        {
            assignedAtUtc = now,
            configurationPublicId = pack.PublicId,
            publishedVersionPublicId = version.PublicId,
            packCode = pack.Code,
            packName = pack.Name,
            versionNumber = version.VersionNumber,
            countryCode = pack.CountryCode,
            countryName = pack.CountryName,
            candidate = new
            {
                candidateRow.CandidateId,
                candidateRow.CandidateCode,
                candidateRow.FullName,
                candidateRow.Email,
                candidateRow.Position,
                candidateRow.Department,
                candidateRow.EmployeeType,
                candidateRow.OfferStatus,
            },
            publishedSnapshotJson = version.SnapshotJson,
        };

        var assignment = new GobCandidateAssignment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CandidateId = candidateRow.CandidateId,
            ConfigurationId = pack.Id,
            PublishedVersionId = version.Id,
            PackNameSnapshot = pack.Name,
            PackCodeSnapshot = pack.Code,
            PackVersionNumber = version.VersionNumber,
            CountryCode = pack.CountryCode,
            CountryName = pack.CountryName,
            LegalEntityName = candidateRow.LegalEntity,
            DepartmentName = candidateRow.Department,
            JobRole = candidateRow.JobRole,
            EmployeeType = candidateRow.EmployeeType,
            WorkLocation = candidateRow.WorkLocation,
            AssignmentStatus = "Assigned",
            InvitationStatus = "NotSent",
            AssignmentSnapshotJson = JsonSerializer.Serialize(snapshotPayload, JsonOpts),
            AssignedAtUtc = now,
            EffectiveFromDate = effectiveFromDate ?? candidateRow.JoinDate ?? DateOnly.FromDateTime(now),
            AssignedByUserId = currentUser.UserId,
            AssignedByName = await ResolveActorNameAsync(cancellationToken),
            CreatedDate = now,
        };

        var candidateContext = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["Country"] = pack.CountryCode,
            ["CountryName"] = pack.CountryName,
            ["Company"] = candidateRow.CompanyName,
            ["Legal Entity"] = candidateRow.LegalEntity,
            ["Department"] = candidateRow.Department,
            ["Employee Type"] = candidateRow.EmployeeType,
            ["Employment Type"] = candidateRow.EmployeeType,
            ["Job Role"] = candidateRow.JobRole ?? candidateRow.Position,
            ["Work Location"] = candidateRow.WorkLocation,
            ["OfferStatus"] = candidateRow.OfferStatus,
        };

        int order = 1;
        foreach (var st in enabledStages)
        {
            var stageSnapshotJson = string.IsNullOrWhiteSpace(st.ConfigJson) || st.ConfigJson.Trim() == "{}"
                ? GlobalOnboardingStarterData.SerializeStarterConfig(pack.CountryCode, st.StageCode, st.Instructions)
                : st.ConfigJson;

            var parsedCfg = GlobalOnboardingRuntimeHelpers.ParseStageConfig(pack.CountryCode, new GobCandidateAssignmentStage
            {
                StageCode = st.StageCode,
                StageSnapshotJson = stageSnapshotJson,
            });
            bool hasConditions = st.IsConditional || (parsedCfg.Conditions?.Rules is { Count: > 0 });
            bool isApplicable = !hasConditions || GlobalOnboardingRuntimeHelpers.EvaluateConditions(parsedCfg.Conditions, candidateContext);

            assignment.Stages.Add(new GobCandidateAssignmentStage
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                StageCode = st.StageCode,
                StageNameSnapshot = st.Name,
                StageType = st.StageType,
                IconKey = st.IconKey,
                StageOrder = order++,
                IsApplicable = isApplicable,
                IsMandatory = st.IsMandatory,
                IsConditional = st.IsConditional,
                CandidateVisible = st.CandidateVisible,
                ConditionSummary = st.ConditionSummary,
                StageOwner = st.StageOwner,
                StageStatus = isApplicable ? "Pending" : "NotApplicable",
                StageSnapshotJson = stageSnapshotJson,
                CreatedDate = now,
            });
        }

        db.GobCandidateAssignments.Add(assignment);
        await db.SaveChangesAsync(cancellationToken);
        return assignment;
    }

    private static (List<string> Errors, List<string> Warnings) ValidateCandidateForPack(
        GobAssignmentCandidateRowDto candidate,
        GobOnboardingConfiguration pack,
        bool allowActiveReassign)
    {
        var errors = new List<string>();
        var warnings = new List<string>();

        if (!candidate.IsEligible)
            errors.Add(candidate.EligibilityReason ?? "Candidate is not eligible for onboarding pack assignment.");

        if (!allowActiveReassign && candidate.AssignmentId.HasValue && ActiveAssignmentStatuses.Contains(candidate.AssignmentStatus))
            errors.Add($"Candidate already has an active assignment ('{candidate.AssignedPackName}'). Use Reassign instead.");

        if (!allowActiveReassign && candidate.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase))
            errors.Add("Candidate has already completed onboarding.");

        if (!string.Equals(pack.CountryCode, "GLOBAL", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(pack.CountryCode, candidate.CountryCode, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"Pack country ({pack.CountryName}) differs from candidate hiring country ({candidate.CountryName}).");
        }

        if (!string.IsNullOrWhiteSpace(pack.EmployeeTypeScope) &&
            !string.IsNullOrWhiteSpace(candidate.EmployeeType) &&
            !pack.EmployeeTypeScope.Contains(candidate.EmployeeType, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"Pack employee type scope ({pack.EmployeeTypeScope}) differs from candidate ({candidate.EmployeeType}).");
        }

        if (!string.IsNullOrWhiteSpace(pack.DepartmentScope) &&
            !string.IsNullOrWhiteSpace(candidate.Department) &&
            !pack.DepartmentScope.Contains(candidate.Department, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add($"Pack department scope ({pack.DepartmentScope}) differs from candidate ({candidate.Department}).");
        }

        return (errors, warnings);
    }

    private static (int Score, List<string> Reasons) ScorePackMatch(
        string packCountryCode,
        string packCountryName,
        string? legalEntityName,
        string? employeeTypeScope,
        string? departmentScope,
        bool isDefault,
        GobAssignmentCandidateRowDto candidate)
    {
        int score = 0;
        var reasons = new List<string>();
        var normalizedPackCountry = NormalizeCountryCode(packCountryCode);

        if (normalizedPackCountry.Equals(candidate.CountryCode, StringComparison.OrdinalIgnoreCase))
        {
            score += 50;
            reasons.Add($"Matches hiring country ({packCountryName})");
        }
        else if (normalizedPackCountry.Equals("GLOBAL", StringComparison.OrdinalIgnoreCase))
        {
            score += 15;
            reasons.Add("Global universal template");
        }

        if (!string.IsNullOrWhiteSpace(legalEntityName) &&
            string.Equals(legalEntityName, candidate.LegalEntity, StringComparison.OrdinalIgnoreCase))
        {
            score += 20;
            reasons.Add($"Matches legal entity ({legalEntityName})");
        }

        if (!string.IsNullOrWhiteSpace(employeeTypeScope) &&
            !string.IsNullOrWhiteSpace(candidate.EmployeeType) &&
            employeeTypeScope.Contains(candidate.EmployeeType, StringComparison.OrdinalIgnoreCase))
        {
            score += 15;
            reasons.Add($"Matches employee type ({candidate.EmployeeType})");
        }

        if (!string.IsNullOrWhiteSpace(departmentScope) &&
            !string.IsNullOrWhiteSpace(candidate.Department) &&
            departmentScope.Contains(candidate.Department, StringComparison.OrdinalIgnoreCase))
        {
            score += 10;
            reasons.Add($"Matches department ({candidate.Department})");
        }

        if (isDefault)
        {
            score += 5;
            reasons.Add("Company default pack");
        }

        if (reasons.Count == 0)
            reasons.Add("Published pack available for manual selection");

        return (score, reasons);
    }

    private static List<GobAssignmentPreviewStageDto> BuildPreviewStages(GobOnboardingConfiguration pack)
    {
        var enabled = pack.Stages.Where(s => !s.IsDeleted && s.IsEnabled).OrderBy(s => s.SortOrder).ToList();
        var list = new List<GobAssignmentPreviewStageDto>(enabled.Count);
        int order = 1;
        foreach (var st in enabled)
        {
            int docCount = 0;
            int fieldCount = 0;
            if (!string.IsNullOrWhiteSpace(st.ConfigJson) && st.ConfigJson.Trim() != "{}")
            {
                try
                {
                    var cfg = JsonSerializer.Deserialize<GobStructuredStageConfigDto>(st.ConfigJson, JsonOpts);
                    docCount = cfg?.Documents?.Count ?? 0;
                    fieldCount = cfg?.FormFields?.Count ?? 0;
                }
                catch { /* non-fatal */ }
            }

            list.Add(new GobAssignmentPreviewStageDto(
                st.StageCode,
                st.Name,
                st.StageType,
                st.IconKey,
                order++,
                st.IsMandatory,
                st.IsConditional,
                st.ConditionSummary,
                st.StageOwner,
                docCount,
                fieldCount,
                st.CandidateVisible));
        }
        return list;
    }

    private static GobAssignmentCountsDto ComputeCounts(IReadOnlyList<GobAssignmentCandidateRowDto> rows) =>
        new(
            All: rows.Count,
            OfferAccepted: rows.Count(r => r.OfferStatus.Equals("Accepted", StringComparison.OrdinalIgnoreCase) && r.IsEligible),
            Unassigned: rows.Count(r => r.AssignmentStatus.Equals("Unassigned", StringComparison.OrdinalIgnoreCase)),
            Assigned: rows.Count(r =>
                r.AssignmentStatus.Equals("Assigned", StringComparison.OrdinalIgnoreCase) ||
                r.AssignmentStatus.Equals("InvitationSent", StringComparison.OrdinalIgnoreCase)),
            InProgress: rows.Count(r =>
                r.AssignmentStatus.Equals("InProgress", StringComparison.OrdinalIgnoreCase)
                || r.AssignmentStatus.Equals("Submitted", StringComparison.OrdinalIgnoreCase)),
            Completed: rows.Count(r => r.AssignmentStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase)),
            OnHold: rows.Count(r => r.AssignmentStatus.Equals("OnHold", StringComparison.OrdinalIgnoreCase)),
            Cancelled: rows.Count(r => r.AssignmentStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)));

    private static (bool IsEligible, string? Reason) EvaluateCandidateEligibility(string candidateStatus, string offerStatus)
    {
        if (IneligibleCandidateStatuses.Contains(candidateStatus))
            return (false, $"Candidate status '{candidateStatus}' is not eligible for onboarding assignment.");
        if (offerStatus.Equals("Rejected", StringComparison.OrdinalIgnoreCase) ||
            offerStatus.Equals("Withdrawn", StringComparison.OrdinalIgnoreCase))
            return (false, $"Offer status '{offerStatus}' is not eligible.");
        return (true, null);
    }

    private static bool IsOfferAcceptedCandidateStatus(string? candidateStatus)
    {
        if (string.IsNullOrWhiteSpace(candidateStatus)) return false;
        var normalized = candidateStatus.Trim().Replace(" ", "", StringComparison.Ordinal);
        return normalized.Equals("OfferAccepted", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("Hired", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeOfferStatus(string? offerStatus, string candidateStatus)
    {
        // Prefer candidate lifecycle: ATS Accept and Direct Invite both mark offer-accepted candidates.
        if (IsOfferAcceptedCandidateStatus(candidateStatus))
            return "Accepted";

        if (!string.IsNullOrWhiteSpace(offerStatus))
        {
            return offerStatus.Trim() switch
            {
                "Accepted" => "Accepted",
                "Sent" or "Issued" or "Extended" or "Released" => "Offer Sent",
                "Draft" or "Pending" => "Offer Pending",
                "Declined" or "Rejected" => "Rejected",
                "Withdrawn" => "Withdrawn",
                _ => offerStatus.Trim(),
            };
        }

        return candidateStatus;
    }

    private static string NormalizeCountryCode(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "IN";
        var upper = raw.Trim().ToUpperInvariant();
        return upper switch
        {
            "INDIA" or "IND" => "IN",
            "UAE" or "ARE" or "UNITED ARAB EMIRATES" => "AE",
            _ => upper.Length > 10 ? upper[..10] : upper,
        };
    }

    private static string ResolveCountryName(string code, string? rawName)
    {
        if (!string.IsNullOrWhiteSpace(rawName)) return rawName.Trim();
        return code.ToUpperInvariant() switch
        {
            "IN" => "India",
            "AE" => "UAE",
            "GB" or "UK" => "United Kingdom",
            "US" => "United States",
            "SG" => "Singapore",
            _ => code,
        };
    }

    private static string BuildInitials(string? first, string? last)
    {
        var f = string.IsNullOrWhiteSpace(first) ? "" : first.Trim()[0].ToString().ToUpperInvariant();
        var l = string.IsNullOrWhiteSpace(last) ? "" : last.Trim()[0].ToString().ToUpperInvariant();
        return string.IsNullOrEmpty(f + l) ? "CN" : f + l;
    }
}
