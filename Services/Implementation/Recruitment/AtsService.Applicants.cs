using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Hrms.Entities;
using Hrms.Models.Recruitment;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

public sealed partial class AtsService
{
    static readonly string[] ImportHeaders =
    [
        "Full Name", "Gender", "Mobile Number", "Email Address", "Total Experience", "Relevant Experience",
        "Current Company", "Current Designation", "Current CTC", "Expected CTC", "Notice Period",
        "Highest Qualification", "Skills", "Current Location", "Source", "Referring Employee ID", "Job ID", "Remarks"
    ];

    public async Task<AtsApplicantSummary> ApplicantSummaryAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var sources = await db.JobApplications.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .GroupBy(row => row.Source ?? "")
            .Select(group => new { Source = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        int Count(string name) => sources.Where(row => row.Source.Equals(name, StringComparison.OrdinalIgnoreCase)).Sum(row => row.Count);
        var total = sources.Sum(row => row.Count);
        return new AtsApplicantSummary(total, Count("Employee Referral") + Count("Referral"), Count("Career Page"), Count("Recruiter Upload"));
    }

    public async Task<AtsApplicantPage> ApplicantsAsync(
        string? search,
        string? source,
        string? stage,
        Guid? jobId,
        string? sort,
        bool desc,
        int page,
        int pageSize,
        CancellationToken cancellationToken,
        DateTime? from = null,
        DateTime? to = null,
        string? reachedStage = null,
        string? timelineStage = null)
    {
        var companyId = RequireCompany();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize <= 0 ? 25 : pageSize, 1, 200);
        var useReached = !string.IsNullOrWhiteSpace(reachedStage);
        var useTimeline = !string.IsNullOrWhiteSpace(timelineStage);
        var query =
            from app in db.JobApplications.AsNoTracking()
            join candidate in db.Candidates.AsNoTracking() on app.CandidateId equals candidate.Id
            join job in db.JobRequisitions.AsNoTracking() on app.JobRequisitionId equals job.Id
            where app.CompanyId == companyId && candidate.MergedIntoCandidateId == null
            select new { app, candidate, job };
        if (jobId is Guid jobPublic) query = query.Where(row => row.job.PublicId == jobPublic);
        if (!string.IsNullOrWhiteSpace(source)) query = query.Where(row => row.app.Source == source);
        // Funnel / timeline filters replace exact current-stage matching.
        if (!useReached && !useTimeline && !string.IsNullOrWhiteSpace(stage))
            query = query.Where(row => row.app.Stage == stage);
        if (from is DateTime start)
            query = query.Where(row => row.app.CreatedDate >= start);
        if (to is DateTime end)
            query = query.Where(row => row.app.CreatedDate < end);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(row =>
                row.candidate.Email.Contains(term)
                || row.candidate.FirstName.Contains(term)
                || row.candidate.LastName.Contains(term)
                || (row.candidate.Phone != null && row.candidate.Phone.Contains(term))
                || row.job.JobCode.Contains(term));
        }

        if (!useReached && !useTimeline)
        {
            var total = await query.CountAsync(cancellationToken);
            query = (sort?.ToLowerInvariant()) switch
            {
                "name" => desc
                    ? query.OrderByDescending(row => row.candidate.FirstName).ThenByDescending(row => row.candidate.LastName)
                    : query.OrderBy(row => row.candidate.FirstName).ThenBy(row => row.candidate.LastName),
                "job" or "jobcode" => desc ? query.OrderByDescending(row => row.job.JobCode) : query.OrderBy(row => row.job.JobCode),
                "experience" => desc
                    ? query.OrderByDescending(row => row.app.ExperienceYears ?? row.candidate.ExperienceYears)
                    : query.OrderBy(row => row.app.ExperienceYears ?? row.candidate.ExperienceYears),
                _ => desc ? query.OrderByDescending(row => row.app.CreatedDate) : query.OrderBy(row => row.app.CreatedDate)
            };
            var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
            var employeeNames = await ReferralNamesAsync(companyId, rows.Select(row => row.app.ReferringEmployeeCode), cancellationToken);
            return new AtsApplicantPage(rows.Select(row => MapApplicant(row.app, row.candidate, row.job, employeeNames)).ToList(), total, page, pageSize);
        }

        var material = await query.ToListAsync(cancellationToken);
        var appIds = material.Select(row => row.app.Id).ToList();
        var histories = appIds.Count == 0
            ? []
            : await db.ApplicationStageHistories.AsNoTracking()
                .Where(row => appIds.Contains(row.JobApplicationId))
                .OrderBy(row => row.CreatedDate)
                .ToListAsync(cancellationToken);

        if (useReached)
        {
            var target = NormalizeFunnelStage(reachedStage!);
            var pipeline = AtsWorkflow.DefaultStages;
            var targetIndex = StageIndex(pipeline, target);
            material = material.Where(row =>
            {
                if (targetIndex < 0) return false;
                var reached = StageIndex(pipeline, row.app.Stage);
                foreach (var history in histories.Where(item => item.JobApplicationId == row.app.Id))
                    reached = Math.Max(reached, StageIndex(pipeline, history.ToStage));
                return reached >= targetIndex;
            }).ToList();
        }

        if (useTimeline)
        {
            var pair = ResolveTimelinePair(timelineStage!);
            if (pair is null)
                material = [];
            else
            {
                material = material.Where(row =>
                    HasCompletedTimelineTransition(histories, row.app.Id, pair.Value.From, pair.Value.To)).ToList();
            }
        }

        material = (sort?.ToLowerInvariant()) switch
        {
            "name" => desc
                ? material.OrderByDescending(row => row.candidate.FirstName).ThenByDescending(row => row.candidate.LastName).ToList()
                : material.OrderBy(row => row.candidate.FirstName).ThenBy(row => row.candidate.LastName).ToList(),
            "job" or "jobcode" => desc
                ? material.OrderByDescending(row => row.job.JobCode).ToList()
                : material.OrderBy(row => row.job.JobCode).ToList(),
            "experience" => desc
                ? material.OrderByDescending(row => row.app.ExperienceYears ?? row.candidate.ExperienceYears).ToList()
                : material.OrderBy(row => row.app.ExperienceYears ?? row.candidate.ExperienceYears).ToList(),
            _ => desc
                ? material.OrderByDescending(row => row.app.CreatedDate).ToList()
                : material.OrderBy(row => row.app.CreatedDate).ToList(),
        };

        var filteredTotal = material.Count;
        var pageRows = material.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var names = await ReferralNamesAsync(companyId, pageRows.Select(row => row.app.ReferringEmployeeCode), cancellationToken);
        return new AtsApplicantPage(
            pageRows.Select(row => MapApplicant(row.app, row.candidate, row.job, names)).ToList(),
            filteredTotal,
            page,
            pageSize);
    }

    static string NormalizeFunnelStage(string value)
    {
        var stage = value.Trim();
        return stage.Equals("Joined", StringComparison.OrdinalIgnoreCase) ? "Hired" : stage;
    }

    static (string From, string To, string Label)? ResolveTimelinePair(string label)
    {
        var key = label.Trim();
        foreach (var pair in TimelinePairs)
        {
            if (pair.Label.Equals(key, StringComparison.OrdinalIgnoreCase))
                return pair;
        }
        return null;
    }

    static readonly (string From, string To, string Label)[] TimelinePairs =
    [
        ("Applied", "Screening", "Screening"),
        ("Screening", "L1 Interview", "L1 Interview"),
        ("L1 Interview", "L2 Interview", "L2 Interview"),
        ("L2 Interview", "HR Interview", "HR Interview"),
        ("HR Interview", "Documents", "Documents"),
        ("Documents", "Offer", "Offer Release"),
    ];

    static bool HasCompletedTimelineTransition(
        IReadOnlyList<ApplicationStageHistory> histories,
        long applicationId,
        string fromStage,
        string toStage)
    {
        var ordered = histories.Where(row => row.JobApplicationId == applicationId).OrderBy(row => row.CreatedDate).ToList();
        DateTime? fromAt = null;
        foreach (var row in ordered)
        {
            if (string.Equals(row.ToStage, fromStage, StringComparison.OrdinalIgnoreCase))
                fromAt = row.CreatedDate;
            if (fromAt is not null && string.Equals(row.ToStage, toStage, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public async Task<AtsApplicantRow> CreateApplicantAsync(AtsApplicantWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await ValidateApplicantWriteAsync(companyId, dto, cancellationToken);
        var candidate = await FindCandidateAsync(companyId, dto.Email, dto.Phone, cancellationToken);
        var createdCandidate = candidate is null;
        if (candidate is null)
        {
            candidate = new Candidate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                FirstName = dto.FirstName.Trim(),
                LastName = string.IsNullOrWhiteSpace(dto.LastName) ? "-" : dto.LastName.Trim(),
                Email = dto.Email.Trim(),
                Phone = NormalizePhone(dto.CountryCode, dto.Phone),
                ExperienceYears = dto.ExperienceYears,
                CurrentEmployer = dto.CurrentCompany,
                ExpectedSalary = dto.ExpectedCtc,
                Source = dto.Source,
                Status = "Active",
                Notes = dto.Remarks,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.Candidates.Add(candidate);
            await db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            ApplyCandidateMaster(candidate, dto);
            candidate.ModifiedDate = DateTime.UtcNow;
            candidate.ModifiedBy = currentUser.UserId;
        }

        var job = await RequireEligibleJobAsync(companyId, dto.JobId!.Value, cancellationToken);
        if (await db.JobApplications.AnyAsync(row => row.CompanyId == companyId && row.CandidateId == candidate.Id && row.JobRequisitionId == job.Id, cancellationToken))
            throw new InvalidOperationException("This candidate already has an application for that Job ID.");

        var application = new JobApplication
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CandidateId = candidate.Id,
            JobRequisitionId = job.Id,
            Stage = "Applied",
            Source = dto.Source,
            ReferringEmployeeCode = string.IsNullOrWhiteSpace(dto.ReferringEmployeeCode) ? null : dto.ReferringEmployeeCode.Trim(),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        ApplyApplicationFields(application, dto);
        db.JobApplications.Add(application);
        await db.SaveChangesAsync(cancellationToken);
        db.ApplicationStageHistories.Add(new ApplicationStageHistory
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            JobApplicationId = application.Id,
            ToStage = "Applied",
            Reason = createdCandidate ? "Created" : "Additional application",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await AuditAsync(companyId, "Applicant", application.PublicId, "Create", null, dto.Email, cancellationToken);
        var page = await ApplicantsAsync(candidate.Email, null, null, job.PublicId, null, true, 1, 1, cancellationToken);
        return page.Items.First();
    }

    public async Task<AtsApplicantRow> UpdateApplicantAsync(Guid applicationId, AtsApplicantWrite dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await ValidateApplicantWriteAsync(companyId, dto, cancellationToken, requireJob: false);
        var app = await db.JobApplications.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == applicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");
        var candidate = await db.Candidates.FirstAsync(row => row.Id == app.CandidateId, cancellationToken);
        ApplyCandidateMaster(candidate, dto);
        candidate.ModifiedDate = DateTime.UtcNow;
        candidate.ModifiedBy = currentUser.UserId;
        ApplyApplicationFields(app, dto);
        if (!string.IsNullOrWhiteSpace(dto.Source)) app.Source = dto.Source;
        if (dto.Source == "Employee Referral")
            app.ReferringEmployeeCode = dto.ReferringEmployeeCode?.Trim();
        app.ModifiedDate = DateTime.UtcNow;
        app.ModifiedBy = currentUser.UserId;
        if (dto.JobId is Guid jobPublic && jobPublic != Guid.Empty)
        {
            var job = await RequireEligibleJobAsync(companyId, jobPublic, cancellationToken);
            if (job.Id != app.JobRequisitionId)
            {
                if (await db.JobApplications.AnyAsync(row => row.CompanyId == companyId && row.CandidateId == candidate.Id && row.JobRequisitionId == job.Id && row.Id != app.Id, cancellationToken))
                    throw new InvalidOperationException("This candidate already has an application for that Job ID.");
                app.JobRequisitionId = job.Id;
            }
        }
        await AuditAsync(companyId, "Applicant", app.PublicId, "Update", null, dto.Email, cancellationToken);
        var page = await ApplicantsAsync(null, null, null, null, null, true, 1, 500, cancellationToken);
        return page.Items.First(row => row.ApplicationId == applicationId);
    }

    public async Task<AtsProfile> ProfileAsync(Guid applicationId, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var app = await db.JobApplications.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == applicationId, cancellationToken)
            ?? throw new KeyNotFoundException("Application not found.");
        var candidate = await db.Candidates.FirstAsync(row => row.Id == app.CandidateId, cancellationToken);
        var job = await db.JobRequisitions.FirstAsync(row => row.Id == app.JobRequisitionId, cancellationToken);
        var history = await db.ApplicationStageHistories.AsNoTracking()
            .Where(row => row.JobApplicationId == app.Id)
            .OrderBy(row => row.CreatedDate)
            .Select(row => new AtsHistoryRow(row.FromStage, row.ToStage, row.Reason, row.CreatedDate))
            .ToListAsync(cancellationToken);
        var interviews = await InterviewRowsAsync(companyId, app.Id, cancellationToken);
        var documents = await db.CandidateDocuments.AsNoTracking()
            .Where(row => row.CandidateId == candidate.Id)
            .Select(row => new AtsDocumentRow(
                row.PublicId, app.PublicId, candidate.FirstName + " " + candidate.LastName, candidate.Email,
                job.JobCode, job.Title, row.DocumentType, row.DocumentName, row.Status, row.Notes, false))
            .ToListAsync(cancellationToken);
        var offer = await db.OfferLetters.AsNoTracking()
            .Where(row => row.JobApplicationId == app.Id)
            .OrderByDescending(row => row.RevisionNumber)
            .FirstOrDefaultAsync(cancellationToken);
        var applications = await ApplicantsAsync(null, null, null, null, null, true, 1, 200, cancellationToken);
        var ownApps = applications.Items.Where(row => row.CandidateId == candidate.PublicId).ToList();
        var names = await ReferralNamesAsync(companyId, [app.ReferringEmployeeCode], cancellationToken);
        names.TryGetValue(app.ReferringEmployeeCode ?? "", out var referringName);
        return new AtsProfile(
            app.PublicId, candidate.PublicId, Name(candidate), candidate.Email, candidate.Phone, job.JobCode, job.Title,
            app.Stage, app.Source, app.Gender, app.Location, app.ExperienceYears ?? candidate.ExperienceYears, app.Skills,
            app.CurrentCtc, app.ExpectedCtc ?? candidate.ExpectedSalary, app.Remarks, candidate.ResumeFileId != null,
            app.ReferringEmployeeCode, referringName, app.CurrentCompany ?? candidate.CurrentEmployer, app.CurrentDesignation,
            app.RelevantExperienceYears, app.NoticePeriodDays, app.HighestQualification, app.Specialization,
            app.University, app.GraduationYear, app.SecondarySkills, app.TechnicalSkills, app.Certifications,
            app.PreviousEmployment, ownApps, history, interviews, documents,
            offer is null ? null : MapOffer(offer, Name(candidate), candidate.Email, job.JobCode, job.Title));
    }

    public async Task<AtsEmployeeResolve?> ResolveEmployeeAsync(string employeeCode, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var code = (employeeCode ?? "").Trim();
        if (code.Length == 0) return null;
        var employee = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive && row.EmployeeCode == code)
            .Select(row => new AtsEmployeeResolve(row.EmployeeCode, (row.FirstName + " " + row.LastName).Trim(), row.PublicId))
            .FirstOrDefaultAsync(cancellationToken);
        return employee;
    }

    public Task<byte[]> ApplicantImportTemplateAsync(CancellationToken cancellationToken)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("Candidates");
        for (var i = 0; i < ImportHeaders.Length; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.Value = ImportHeaders[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E79");
            cell.Style.Font.FontColor = XLColor.White;
        }
        var guide = workbook.AddWorksheet("Field Guide");
        guide.Cell(1, 1).Value = "Field";
        guide.Cell(1, 2).Value = "Required";
        guide.Cell(1, 3).Value = "Notes";
        var guideRows = new (string Field, string Required, string Notes)[]
        {
            ("Full Name", "Yes", "Candidate full name"),
            ("Email Address", "Yes", "Unique contact; reused when matching existing candidate"),
            ("Mobile Number", "Yes", "Digits; used for duplicate detection"),
            ("Total Experience", "Yes", "Years, decimal allowed (e.g. 3.5)"),
            ("Source", "Yes", "Recruiter Upload | Employee Referral | Career Page"),
            ("Job ID", "Yes", "Existing approved/open Job Code e.g. JOB-2026-001"),
            ("Referring Employee ID", "When Source=Employee Referral", "Must match Employee Master code"),
            ("Gender / CTC / Skills / Location", "No", "Optional enrichment fields"),
        };
        for (var i = 0; i < guideRows.Length; i++)
        {
            guide.Cell(i + 2, 1).Value = guideRows[i].Field;
            guide.Cell(i + 2, 2).Value = guideRows[i].Required;
            guide.Cell(i + 2, 3).Value = guideRows[i].Notes;
        }
        sheet.Columns().AdjustToContents();
        guide.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return Task.FromResult(stream.ToArray());
    }

    public async Task<AtsImportPreview> PreviewApplicantImportAsync(Stream file, string fileName, CancellationToken cancellationToken)
    {
        var rows = await ParseImportRowsAsync(file, fileName, cancellationToken);
        return ToPreview(rows);
    }

    public async Task<AtsImportResult> ImportApplicantsAsync(Stream file, string fileName, bool importValidOnly, CancellationToken cancellationToken)
    {
        var rows = await ParseImportRowsAsync(file, fileName, cancellationToken);
        return await CommitImportAsync(rows, importValidOnly, cancellationToken);
    }

    public async Task<AtsImportResult> ImportApplicantsAsync(string csv, CancellationToken cancellationToken)
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(csv ?? ""));
        var rows = await ParseImportRowsAsync(stream, "import.csv", cancellationToken);
        return await CommitImportAsync(rows, true, cancellationToken);
    }

    public async Task<AtsReferralSummary> ReferralSummaryAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var rows = await db.JobApplications.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Source != null
                && (row.Source == "Employee Referral" || row.Source == "Referral"))
            .Select(row => row.Stage)
            .ToListAsync(cancellationToken);
        var pending = rows.Count(stage => stage is "Applied" or "Screening");
        var shortlisted = rows.Count(stage => stage is "L1 Interview" or "L2 Interview" or "HR Interview" or "Documents" or "Offer");
        var rejected = rows.Count(stage => stage == "Rejected");
        var hired = rows.Count(stage => stage == "Hired");
        return new AtsReferralSummary(rows.Count, pending, shortlisted, rejected, hired);
    }

    public async Task<IReadOnlyList<AtsApplicantRow>> ReferralsAsync(
        string? search, string? stage, Guid? jobId, string? employeeCode, CancellationToken cancellationToken)
    {
        var page = await ApplicantsAsync(search, "Employee Referral", stage, jobId, null, true, 1, 200, cancellationToken);
        var rows = page.Items.ToList();
        var alsoReferral = await ApplicantsAsync(search, "Referral", stage, jobId, null, true, 1, 200, cancellationToken);
        rows.AddRange(alsoReferral.Items.Where(item => rows.All(existing => existing.ApplicationId != item.ApplicationId)));
        if (!string.IsNullOrWhiteSpace(employeeCode))
            rows = rows.Where(row => string.Equals(row.ReferringEmployeeCode, employeeCode.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
        return rows.OrderByDescending(row => row.AppliedOn).ToList();
    }

    public async Task<IReadOnlyList<AtsDuplicatePair>> DuplicatesAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var people = await db.Candidates.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.MergedIntoCandidateId == null)
            .Select(row => new { row.Id, row.PublicId, row.FirstName, row.LastName, row.Email, row.Phone, row.CreatedDate })
            .ToListAsync(cancellationToken);
        var appCounts = await db.JobApplications.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .GroupBy(row => row.CandidateId)
            .Select(group => new { CandidateId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.CandidateId, row => row.Count, cancellationToken);
        var dismissed = await db.AtsAudits.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.Category == "Duplicate" && row.Action == "Dismiss")
            .Select(row => row.UpdatedJson)
            .ToListAsync(cancellationToken);
        var dismissedKeys = new HashSet<string>(dismissed.Where(value => !string.IsNullOrWhiteSpace(value))!);
        var pairs = new List<AtsDuplicatePair>();
        for (var i = 0; i < people.Count; i++)
        {
            for (var j = i + 1; j < people.Count; j++)
            {
                var left = people[i];
                var right = people[j];
                var match = MatchType(left.Email, left.Phone, right.Email, right.Phone, left.FirstName, left.LastName, right.FirstName, right.LastName);
                if (match is null) continue;
                var key = PairKey(left.PublicId, right.PublicId);
                if (dismissedKeys.Contains(key)) continue;
                pairs.Add(new AtsDuplicatePair(
                    left.PublicId, $"{left.FirstName} {left.LastName}".Trim(), left.Email, left.Phone, left.CreatedDate, appCounts.GetValueOrDefault(left.Id),
                    right.PublicId, $"{right.FirstName} {right.LastName}".Trim(), right.Email, right.Phone, right.CreatedDate, appCounts.GetValueOrDefault(right.Id),
                    match, "Pending"));
            }
        }
        return pairs.OrderByDescending(row => row.CreatedA).Take(200).ToList();
    }

    public async Task MergeCandidatesAsync(AtsDuplicateMerge dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        if (dto.SurvivingCandidateId == dto.MergedCandidateId)
            throw new InvalidOperationException("Select two different candidates to merge.");
        var survivor = await db.Candidates.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == dto.SurvivingCandidateId, cancellationToken)
            ?? throw new KeyNotFoundException("Surviving candidate not found.");
        var merged = await db.Candidates.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == dto.MergedCandidateId, cancellationToken)
            ?? throw new KeyNotFoundException("Merged candidate not found.");
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        var apps = await db.JobApplications.Where(row => row.CandidateId == merged.Id).ToListAsync(cancellationToken);
        foreach (var app in apps)
        {
            var conflict = await db.JobApplications.AnyAsync(row =>
                row.CandidateId == survivor.Id && row.JobRequisitionId == app.JobRequisitionId && row.Id != app.Id, cancellationToken);
            if (conflict)
            {
                app.IsDeleted = true;
                app.DeletedDate = DateTime.UtcNow;
                app.DeletedBy = currentUser.UserId;
                continue;
            }
            app.CandidateId = survivor.Id;
            app.ModifiedDate = DateTime.UtcNow;
            app.ModifiedBy = currentUser.UserId;
        }
        var docs = await db.CandidateDocuments.Where(row => row.CandidateId == merged.Id).ToListAsync(cancellationToken);
        foreach (var doc in docs)
        {
            doc.CandidateId = survivor.Id;
            doc.ModifiedDate = DateTime.UtcNow;
            doc.ModifiedBy = currentUser.UserId;
        }
        if (survivor.ResumeFileId is null && merged.ResumeFileId is not null)
            survivor.ResumeFileId = merged.ResumeFileId;
        if (string.IsNullOrWhiteSpace(survivor.Phone) && !string.IsNullOrWhiteSpace(merged.Phone))
            survivor.Phone = merged.Phone;
        merged.MergedIntoCandidateId = survivor.Id;
        merged.Status = "Merged";
        merged.IsDeleted = true;
        merged.DeletedDate = DateTime.UtcNow;
        merged.DeletedBy = currentUser.UserId;
        merged.ModifiedDate = DateTime.UtcNow;
        merged.ModifiedBy = currentUser.UserId;
        await AuditAsync(companyId, "Duplicate", survivor.PublicId, "Merge", merged.PublicId.ToString(), survivor.PublicId.ToString(), cancellationToken);
        await tx.CommitAsync(cancellationToken);
    }

    public async Task DismissDuplicateAsync(AtsDuplicateDismiss dto, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        await AuditAsync(companyId, "Duplicate", dto.CandidateAId, "Dismiss", null, PairKey(dto.CandidateAId, dto.CandidateBId), cancellationToken);
    }

    public async Task UploadResumeAsync(Guid candidateId, IFormFile file, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        if (file is null || file.Length == 0) throw new InvalidOperationException("Resume file is required.");
        if (file.Length > 10 * 1024 * 1024) throw new InvalidOperationException("Resume must be 10 MB or smaller.");
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".pdf" or ".doc" or ".docx"))
            throw new InvalidOperationException("Resume must be PDF, DOC, or DOCX.");
        var candidate = await db.Candidates.FirstOrDefaultAsync(row => row.CompanyId == companyId && row.PublicId == candidateId, cancellationToken)
            ?? throw new KeyNotFoundException("Candidate not found.");
        var relative = Path.Combine("ats-resumes", $"{Guid.NewGuid():N}{extension}").Replace('\\', '/');
        var root = Path.Combine(env.ContentRootPath, "App_Data");
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using (var stream = File.Create(path))
            await file.CopyToAsync(stream, cancellationToken);
        var stored = new FileStorage
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            StorageMode = "Local",
            ObjectKey = relative,
            LocalRelativePath = relative,
            FileName = Path.GetFileName(file.FileName).Length <= 260 ? Path.GetFileName(file.FileName) : Path.GetFileName(file.FileName)[..260],
            ContentType = string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType,
            FileSizeBytes = file.Length,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
        db.FileStorages.Add(stored);
        await db.SaveChangesAsync(cancellationToken);
        candidate.ResumeFileId = stored.Id;
        candidate.ModifiedDate = DateTime.UtcNow;
        candidate.ModifiedBy = currentUser.UserId;
        db.CandidateDocuments.Add(new CandidateDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            CandidateId = candidate.Id,
            DocumentType = "Resume",
            DocumentName = stored.FileName,
            FileStorageId = stored.Id,
            Status = "Pending",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await AuditAsync(companyId, "Applicant", candidate.PublicId, "ResumeUpload", null, stored.FileName, cancellationToken);
    }

    async Task ValidateApplicantWriteAsync(long companyId, AtsApplicantWrite dto, CancellationToken cancellationToken, bool requireJob = true)
    {
        if (string.IsNullOrWhiteSpace(dto.Email)) throw new InvalidOperationException("Email is required.");
        if (string.IsNullOrWhiteSpace(dto.FirstName) && string.IsNullOrWhiteSpace(dto.LastName))
            throw new InvalidOperationException("Candidate name is required.");
        if (string.IsNullOrWhiteSpace(dto.Phone)) throw new InvalidOperationException("Mobile number is required.");
        if (dto.ExperienceYears is null && dto.ExperienceMonths is null)
            throw new InvalidOperationException("Total experience is required.");
        if (string.IsNullOrWhiteSpace(dto.Source)) throw new InvalidOperationException("Source is required.");
        if (requireJob && dto.JobId is null) throw new InvalidOperationException("Select a Job ID for this application.");
        if (dto.Source is "Employee Referral" or "Referral")
        {
            if (string.IsNullOrWhiteSpace(dto.ReferringEmployeeCode))
                throw new InvalidOperationException("Referring employee ID is required for employee referrals.");
            var employee = await ResolveEmployeeAsync(dto.ReferringEmployeeCode, cancellationToken);
            if (employee is null) throw new InvalidOperationException("Referring employee ID was not found in Employee Master.");
        }
        _ = companyId;
    }

    async Task<JobRequisition> RequireEligibleJobAsync(long companyId, Guid id, CancellationToken cancellationToken)
    {
        var job = await RequireJobAsync(companyId, id, cancellationToken);
        var blocked = new[] { "Draft", "Pending Approval", "Rejected", "Returned", "Closed" };
        if (blocked.Contains(job.Status, StringComparer.OrdinalIgnoreCase)
            || blocked.Contains(job.ApprovalStatus ?? "", StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Job {job.JobCode} is not eligible for new applicants (status: {job.Status}).");
        return job;
    }

    async Task<Dictionary<string, string>> ReferralNamesAsync(long companyId, IEnumerable<string?> codes, CancellationToken cancellationToken)
    {
        var wanted = codes.Where(code => !string.IsNullOrWhiteSpace(code)).Select(code => code!.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (wanted.Count == 0) return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var employees = await db.Employees.AsNoTracking()
            .Where(row => row.CompanyId == companyId && wanted.Contains(row.EmployeeCode))
            .Select(row => new { row.EmployeeCode, Name = (row.FirstName + " " + row.LastName).Trim() })
            .ToListAsync(cancellationToken);
        return employees.ToDictionary(row => row.EmployeeCode, row => row.Name, StringComparer.OrdinalIgnoreCase);
    }

    static AtsApplicantRow MapApplicant(JobApplication app, Candidate candidate, JobRequisition job, IReadOnlyDictionary<string, string> employeeNames)
    {
        employeeNames.TryGetValue(app.ReferringEmployeeCode ?? "", out var referringName);
        return new AtsApplicantRow(
            app.PublicId, candidate.PublicId, Name(candidate), candidate.Email, candidate.Phone,
            job.JobCode, job.Title, app.Stage, app.Source, app.ExperienceYears ?? candidate.ExperienceYears,
            app.Location, app.CreatedDate, app.ReferringEmployeeCode, referringName, candidate.ResumeFileId != null,
            app.Gender, app.CurrentCompany ?? candidate.CurrentEmployer, app.CurrentDesignation);
    }

    static void ApplyCandidateMaster(Candidate candidate, AtsApplicantWrite dto)
    {
        if (!string.IsNullOrWhiteSpace(dto.FirstName)) candidate.FirstName = dto.FirstName.Trim();
        if (!string.IsNullOrWhiteSpace(dto.LastName)) candidate.LastName = dto.LastName.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Phone)) candidate.Phone = NormalizePhone(dto.CountryCode, dto.Phone);
        if (dto.ExperienceYears is not null) candidate.ExperienceYears = dto.ExperienceYears;
        if (!string.IsNullOrWhiteSpace(dto.CurrentCompany)) candidate.CurrentEmployer = dto.CurrentCompany;
        if (dto.ExpectedCtc is not null) candidate.ExpectedSalary = dto.ExpectedCtc;
        if (!string.IsNullOrWhiteSpace(dto.Source)) candidate.Source = dto.Source;
        if (!string.IsNullOrWhiteSpace(dto.Remarks)) candidate.Notes = dto.Remarks;
    }

    static void ApplyApplicationFields(JobApplication application, AtsApplicantWrite dto)
    {
        application.Gender = dto.Gender;
        application.CountryCode = dto.CountryCode;
        application.Location = dto.Location;
        application.ExperienceYears = dto.ExperienceYears;
        application.ExperienceMonths = dto.ExperienceMonths;
        application.RelevantExperienceYears = dto.RelevantExperienceYears;
        application.CurrentDesignation = dto.CurrentDesignation;
        application.CurrentCompany = dto.CurrentCompany;
        application.CurrentCtc = dto.CurrentCtc;
        application.ExpectedCtc = dto.ExpectedCtc;
        application.NoticePeriodDays = dto.NoticePeriodDays;
        application.HighestQualification = dto.HighestQualification;
        application.Specialization = dto.Specialization;
        application.University = dto.University;
        application.GraduationYear = dto.GraduationYear;
        application.Skills = dto.Skills;
        application.SecondarySkills = dto.SecondarySkills;
        application.TechnicalSkills = dto.TechnicalSkills;
        application.Certifications = dto.Certifications;
        application.PreviousEmployment = dto.PreviousEmployment;
        application.Remarks = dto.Remarks;
    }

    static string? NormalizePhone(string? countryCode, string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return phone;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (!string.IsNullOrWhiteSpace(countryCode))
        {
            var code = new string(countryCode.Where(char.IsDigit).ToArray());
            if (code.Length > 0 && !digits.StartsWith(code, StringComparison.Ordinal))
                return $"+{code}{digits}";
        }
        return phone.Trim();
    }

    async Task<List<ParsedImportRow>> ParseImportRowsAsync(Stream file, string fileName, CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        List<Dictionary<string, string>> raw;
        if (extension is ".xlsx" or ".xlsm")
            raw = ReadExcelRows(file);
        else
            raw = ReadCsvRows(file);

        var jobs = await db.JobRequisitions.AsNoTracking()
            .Where(row => row.CompanyId == companyId)
            .Select(row => new { row.Id, row.PublicId, row.JobCode, row.Status, row.ApprovalStatus })
            .ToListAsync(cancellationToken);
        var jobByCode = jobs.ToDictionary(row => row.JobCode, row => row, StringComparer.OrdinalIgnoreCase);
        var people = await db.Candidates.AsNoTracking().Where(row => row.CompanyId == companyId).ToListAsync(cancellationToken);
        var result = new List<ParsedImportRow>();
        var rowNumber = 1;
        foreach (var map in raw)
        {
            rowNumber++;
            var fullName = Get(map, "Full Name", "FirstName", "Name");
            var email = Get(map, "Email Address", "Email");
            var mobile = Get(map, "Mobile Number", "Phone", "Mobile");
            var source = Get(map, "Source") ?? "Recruiter Upload";
            var jobCode = Get(map, "Job ID", "JobCode");
            var referring = Get(map, "Referring Employee ID", "ReferringEmployeeCode");
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(fullName)) errors.Add("Full Name is required.");
            if (string.IsNullOrWhiteSpace(email) || !email.Contains('@')) errors.Add("Valid email is required.");
            if (string.IsNullOrWhiteSpace(mobile)) errors.Add("Mobile number is required.");
            var experience = ParseDecimal(Get(map, "Total Experience", "ExperienceYears"));
            if (experience is null) errors.Add("Total Experience is required.");
            Guid? jobId = null;
            if (string.IsNullOrWhiteSpace(jobCode)) errors.Add("Job ID is required.");
            else if (!jobByCode.TryGetValue(jobCode.Trim(), out var job)) errors.Add($"Unknown Job ID '{jobCode}'.");
            else
            {
                jobId = job.PublicId;
                var blocked = new[] { "Draft", "Pending Approval", "Rejected", "Returned", "Closed" };
                if (blocked.Contains(job.Status, StringComparer.OrdinalIgnoreCase))
                    errors.Add($"Job {job.JobCode} is not eligible.");
            }
            if (source is "Employee Referral" or "Referral")
            {
                if (string.IsNullOrWhiteSpace(referring)) errors.Add("Referring Employee ID is required.");
                else if (await ResolveEmployeeAsync(referring, cancellationToken) is null)
                    errors.Add("Referring Employee ID was not found.");
            }
            var duplicate = people.Any(row => AtsWorkflow.IsDuplicateContact(email, mobile, row.Email, row.Phone));
            var sameJob = false;
            if (duplicate && jobId is Guid jobPublic)
            {
                var match = people.First(row => AtsWorkflow.IsDuplicateContact(email, mobile, row.Email, row.Phone));
                sameJob = await db.JobApplications.AnyAsync(row => row.CandidateId == match.Id && row.JobRequisitionId == jobs.First(j => j.PublicId == jobPublic).Id, cancellationToken);
                if (sameJob) errors.Add("Candidate already applied to this Job ID.");
            }
            var parts = (fullName ?? "").Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            result.Add(new ParsedImportRow(
                rowNumber,
                parts.ElementAtOrDefault(0) ?? "",
                parts.ElementAtOrDefault(1) ?? "",
                email?.Trim() ?? "",
                mobile,
                Get(map, "Gender"),
                Get(map, "Current Location", "Location"),
                experience,
                ParseDecimal(Get(map, "Relevant Experience")),
                Get(map, "Current Company"),
                Get(map, "Current Designation"),
                ParseDecimal(Get(map, "Current CTC")),
                ParseDecimal(Get(map, "Expected CTC")),
                ParseInt(Get(map, "Notice Period")),
                Get(map, "Highest Qualification"),
                Get(map, "Skills"),
                source,
                referring,
                jobId,
                jobCode,
                Get(map, "Remarks"),
                errors,
                duplicate || sameJob));
        }
        return result;
    }

    async Task<AtsImportResult> CommitImportAsync(List<ParsedImportRow> rows, bool importValidOnly, CancellationToken cancellationToken)
    {
        var created = 0;
        var reused = 0;
        var skipped = 0;
        var duplicates = 0;
        var errors = new List<string>();
        foreach (var row in rows)
        {
            if (row.Errors.Count > 0)
            {
                skipped++;
                errors.Add($"Row {row.RowNumber}: {string.Join("; ", row.Errors)}");
                continue;
            }
            if (row.IsDuplicate && importValidOnly)
            {
                // Still import when contact matches but job is new — CreateApplicant reuses master.
            }
            try
            {
                var existing = await FindCandidateAsync(RequireCompany(), row.Email, row.Mobile, cancellationToken);
                await CreateApplicantAsync(new AtsApplicantWrite(
                    row.FirstName, row.LastName, row.Email, row.Mobile, "+91", row.Gender, row.Location,
                    row.ExperienceYears, null, row.RelevantExperienceYears, row.Source, row.ReferringEmployeeCode, row.Remarks,
                    row.JobId, row.Skills, null, null, null, row.CurrentDesignation, row.CurrentCompany,
                    row.CurrentCtc, row.ExpectedCtc, row.NoticePeriodDays, row.HighestQualification, null, null, null, null), cancellationToken);
                if (existing is null) created++; else { reused++; if (row.IsDuplicate) duplicates++; }
            }
            catch (Exception ex)
            {
                skipped++;
                errors.Add($"Row {row.RowNumber}: {ex.Message}");
            }
        }
        await AuditAsync(RequireCompany(), "Import", Guid.NewGuid(), "ApplicantsImport", null,
            $"created={created};reused={reused};skipped={skipped}", cancellationToken);
        return new AtsImportResult(created, reused, skipped, duplicates, errors.Take(100).ToList(), ToPreview(rows).Rows);
    }

    static AtsImportPreview ToPreview(IReadOnlyList<ParsedImportRow> rows)
    {
        var mapped = rows.Select(row => new AtsImportPreviewRow(
            row.RowNumber,
            $"{row.FirstName} {row.LastName}".Trim(),
            row.Mobile,
            row.Email,
            row.JobCode,
            row.Source,
            row.Errors.Count == 0 ? (row.IsDuplicate ? "Duplicate" : "Valid") : "Invalid",
            row.Errors.Count == 0 ? null : string.Join("; ", row.Errors),
            row.IsDuplicate)).ToList();
        return new AtsImportPreview(
            mapped.Count,
            mapped.Count(row => row.Status is "Valid" or "Duplicate"),
            mapped.Count(row => row.Status == "Invalid"),
            mapped.Count(row => row.IsDuplicate),
            mapped);
    }

    static List<Dictionary<string, string>> ReadExcelRows(Stream file)
    {
        using var workbook = new XLWorkbook(file);
        var sheet = workbook.Worksheets.First();
        var headerRow = sheet.Row(1);
        var headers = new List<string>();
        for (var col = 1; col <= headerRow.LastCellUsed()?.Address.ColumnNumber; col++)
            headers.Add(headerRow.Cell(col).GetString().Trim());
        var rows = new List<Dictionary<string, string>>();
        var last = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= last; r++)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var empty = true;
            for (var c = 0; c < headers.Count; c++)
            {
                var value = sheet.Cell(r, c + 1).GetFormattedString()?.Trim() ?? "";
                if (value.Length > 0) empty = false;
                map[headers[c]] = value;
            }
            if (!empty) rows.Add(map);
        }
        return rows;
    }

    static List<Dictionary<string, string>> ReadCsvRows(Stream file)
    {
        using var reader = new StreamReader(file, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var headerLine = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(headerLine)) return [];
        var headers = SplitCsv(headerLine);
        var rows = new List<Dictionary<string, string>>();
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cells = SplitCsv(line);
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Count; i++)
                map[headers[i]] = i < cells.Count ? cells[i] : "";
            rows.Add(map);
        }
        return rows;
    }

    static List<string> SplitCsv(string line)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        foreach (var ch in line)
        {
            if (ch == '"') { inQuotes = !inQuotes; continue; }
            if (ch == ',' && !inQuotes) { result.Add(current.ToString().Trim()); current.Clear(); continue; }
            current.Append(ch);
        }
        result.Add(current.ToString().Trim());
        return result;
    }

    static string? Get(Dictionary<string, string> map, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (map.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }
        return null;
    }

    static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var number) ? number : null;

    static int? ParseInt(string? value) =>
        int.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var number) ? number : null;

    static string? MatchType(string? emailA, string? phoneA, string? emailB, string? phoneB, string firstA, string lastA, string firstB, string lastB)
    {
        var emailMatch = !string.IsNullOrWhiteSpace(emailA) && !string.IsNullOrWhiteSpace(emailB)
            && emailA.Trim().Equals(emailB.Trim(), StringComparison.OrdinalIgnoreCase);
        var phoneMatch = AtsWorkflow.IsDuplicateContact(null, phoneA, null, phoneB);
        if (emailMatch && phoneMatch) return "Email + Mobile";
        if (emailMatch) return "Email";
        if (phoneMatch) return "Mobile";
        var nameMatch = firstA.Trim().Equals(firstB.Trim(), StringComparison.OrdinalIgnoreCase)
            && lastA.Trim().Equals(lastB.Trim(), StringComparison.OrdinalIgnoreCase);
        if (nameMatch && (emailMatch || phoneMatch)) return "Name + Contact";
        return null;
    }

    static string PairKey(Guid a, Guid b)
    {
        var left = a.CompareTo(b) <= 0 ? a : b;
        var right = a.CompareTo(b) <= 0 ? b : a;
        return $"{left:D}|{right:D}";
    }

    sealed record ParsedImportRow(
        int RowNumber, string FirstName, string LastName, string Email, string? Mobile, string? Gender, string? Location,
        decimal? ExperienceYears, decimal? RelevantExperienceYears, string? CurrentCompany, string? CurrentDesignation,
        decimal? CurrentCtc, decimal? ExpectedCtc, int? NoticePeriodDays, string? HighestQualification, string? Skills,
        string? Source, string? ReferringEmployeeCode, Guid? JobId, string? JobCode, string? Remarks,
        List<string> Errors, bool IsDuplicate);
}
