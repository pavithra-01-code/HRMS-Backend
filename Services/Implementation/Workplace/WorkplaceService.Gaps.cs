using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Workplace;
using Hrms.Services.Implementation.Employees;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Workplace;

public sealed partial class WorkplaceService
{
    public async Task<PagedResult<LoanRowDto>> LoansAsync(bool approvals, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.Loans.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (approvals)
        {
            if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve loans.");
            query = query.Where(row => row.Status == "Pending");
            if (!actor.IsOps)
            {
                var context = await team.ResolveAsync(cancellationToken);
                query = query.Where(row => context.ReportIds.Contains(row.EmployeeId));
            }
        }
        else if (!actor.IsOps)
        {
            if (actor.EmployeeId is not long selfId) return Empty<LoanRowDto>();
            query = query.Where(row => row.EmployeeId == selfId);
        }
        var rows = await query.OrderByDescending(row => row.CreatedDate)
            .Select(row => new LoanRowDto
            {
                Id = row.PublicId.ToString(),
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                LoanType = row.LoanType,
                PrincipalAmount = row.PrincipalAmount,
                MonthlyInstallment = row.MonthlyInstallment,
                OutstandingBalance = row.OutstandingBalance,
                TenureMonths = row.TenureMonths,
                Status = row.Status,
                StartDate = row.StartDate
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<LoanRowDto> CreateLoanAsync(LoanWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        if (dto.PrincipalAmount <= 0 || dto.TenureMonths <= 0) throw new ProfileRuleException("Amount and tenure are required.");
        var row = new Loan
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            EmployeeId = employeeId,
            LoanType = string.IsNullOrWhiteSpace(dto.LoanType) ? "Personal" : dto.LoanType.Trim(),
            PrincipalAmount = dto.PrincipalAmount,
            InterestRate = 0,
            TenureMonths = dto.TenureMonths,
            MonthlyInstallment = Math.Round(dto.PrincipalAmount / dto.TenureMonths, 2),
            StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = "Pending",
            OutstandingBalance = dto.PrincipalAmount,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.Loans.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await LoansAsync(false, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<LoanRowDto> DecideLoanAsync(Guid id, bool approve, ExpenseDecisionDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve loans.");
        var row = await db.Loans.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Loan not found.");
        if (row.Status != "Pending") throw new ProfileRuleException("Only pending loans can be decided.");
        if (!actor.IsOps)
        {
            var context = await team.ResolveAsync(cancellationToken);
            if (!context.CanManage(row.EmployeeId)) throw new ProfileRuleException("This loan is not in your team.");
        }
        row.Status = approve ? "Approved" : "Rejected";
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await LoansAsync(false, cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<PagedResult<TaxDeclarationRowDto>> TaxDeclarationsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.TaxDeclarations.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (!actor.IsOps)
        {
            if (actor.EmployeeId is not long selfId) return Empty<TaxDeclarationRowDto>();
            query = query.Where(row => row.EmployeeId == selfId);
        }
        var rows = await query.OrderByDescending(row => row.CreatedDate)
            .Select(row => new TaxDeclarationRowDto
            {
                Id = row.PublicId.ToString(),
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                FinancialYear = row.FinancialYear,
                RegimeType = row.RegimeType,
                DeclaredAmount = row.DeclaredAmount,
                ApprovedAmount = row.ApprovedAmount,
                Status = row.Status,
                ProofSubmitted = row.ProofSubmitted
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<TaxDeclarationRowDto> SaveTaxDeclarationAsync(TaxDeclarationWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        if (dto.DeclaredAmount < 0) throw new ProfileRuleException("Declared amount is invalid.");
        var now = DateTime.UtcNow;
        var fyStartYear = now.Month >= 4 ? now.Year : now.Year - 1;
        var year = $"{fyStartYear}-{(fyStartYear + 1) % 100:00}";
        var row = await db.TaxDeclarations.FirstOrDefaultAsync(item =>
            item.CompanyId == actor.CompanyId && item.EmployeeId == employeeId && item.FinancialYear == year && !item.IsDeleted, cancellationToken);
        if (row is null)
        {
            row = new TaxDeclaration
            {
                PublicId = Guid.NewGuid(),
                CompanyId = actor.CompanyId,
                EmployeeId = employeeId,
                FinancialYear = year,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = actor.UserId
            };
            db.TaxDeclarations.Add(row);
        }
        row.RegimeType = dto.RegimeType is "New" ? "New" : "Old";
        row.DeclaredAmount = dto.DeclaredAmount;
        row.ProofSubmitted = dto.ProofSubmitted;
        row.Status = "Submitted";
        row.SubmittedDate = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await TaxDeclarationsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<TaxDeclarationRowDto> ApproveTaxDeclarationAsync(Guid id, decimal? approvedAmount, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (!actor.IsOps && !actor.CanApprove)
            throw new ProfileRuleException("You cannot approve tax declarations.");
        var row = await db.TaxDeclarations.FirstOrDefaultAsync(item =>
            item.PublicId == id && item.CompanyId == actor.CompanyId && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Tax declaration was not found.");
        row.ApprovedAmount = approvedAmount ?? row.DeclaredAmount;
        row.Status = row.ApprovedAmount < row.DeclaredAmount ? "PartiallyApproved" : "Approved";
        row.ApprovedDate = DateTime.UtcNow;
        row.ApprovedByUserId = actor.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await TaxDeclarationsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<OvertimeRowDto>> OvertimeAsync(bool approvals, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.OvertimeRequests.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (approvals)
        {
            if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve overtime.");
            query = query.Where(row => row.Status == "Pending");
            if (!actor.IsOps)
            {
                var context = await team.ResolveAsync(cancellationToken);
                query = query.Where(row => context.ReportIds.Contains(row.EmployeeId));
            }
        }
        else if (!actor.IsOps)
        {
            if (actor.EmployeeId is not long selfId) return Empty<OvertimeRowDto>();
            query = query.Where(row => row.EmployeeId == selfId);
        }
        var rows = await query.OrderByDescending(row => row.CreatedDate)
            .Select(row => new OvertimeRowDto
            {
                Id = row.PublicId.ToString(),
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                AttendanceDate = row.AttendanceDate,
                RequestedHours = row.RequestedHours,
                ApprovedHours = row.ApprovedHours,
                Reason = row.Reason,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<OvertimeRowDto> CreateOvertimeAsync(OvertimeWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        if (dto.RequestedHours <= 0) throw new ProfileRuleException("Hours must be greater than zero.");
        var row = new OvertimeRequest
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            EmployeeId = employeeId,
            AttendanceDate = dto.AttendanceDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.AttendanceDate,
            RequestedHours = dto.RequestedHours,
            Reason = string.IsNullOrWhiteSpace(dto.Reason) ? "Overtime" : dto.Reason.Trim(),
            Status = "Pending",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.OvertimeRequests.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await OvertimeAsync(false, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<OvertimeRowDto> DecideOvertimeAsync(Guid id, bool approve, ExpenseDecisionDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve overtime.");
        var row = await db.OvertimeRequests.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Overtime request not found.");
        if (row.Status != "Pending") throw new ProfileRuleException("Only pending overtime can be decided.");
        if (!actor.IsOps)
        {
            var context = await team.ResolveAsync(cancellationToken);
            if (!context.CanManage(row.EmployeeId)) throw new ProfileRuleException("This request is not in your team.");
        }
        row.Status = approve ? "Approved" : "Rejected";
        row.ApprovedHours = approve ? row.RequestedHours : 0;
        row.ReviewRemarks = dto.Reason;
        row.ReviewedByUserId = actor.UserId;
        row.ReviewedDate = DateTime.UtcNow;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await OvertimeAsync(false, cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<PagedResult<IncentiveRowDto>> IncentivesAsync(bool approvals, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (approvals && !actor.CanApprove) throw new ProfileRuleException("You cannot approve incentives.");
        var query = db.Bonus.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (approvals) query = query.Where(row => row.Status == "Pending");
        var rows = await query.OrderByDescending(row => row.CreatedDate)
            .Select(row => new IncentiveRowDto
            {
                Id = row.PublicId.ToString(),
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                BonusType = row.BonusType,
                Amount = row.Amount,
                BonusDate = row.BonusDate,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<IncentiveRowDto> DecideIncentiveAsync(Guid id, bool approve, ExpenseDecisionDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve incentives.");
        var row = await db.Bonus.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Incentive not found.");
        row.Status = approve ? "Approved" : "Rejected";
        row.Remarks = dto.Reason;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await IncentivesAsync(false, cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<PagedResult<InterviewRowDto>> InterviewsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.Interviews.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.ScheduledDate)
            .Select(row => new InterviewRowDto
            {
                Id = row.PublicId.ToString(),
                CandidateName = row.Candidate.FirstName + " " + row.Candidate.LastName,
                InterviewRound = row.InterviewRound,
                ScheduledDate = row.ScheduledDate,
                InterviewType = row.InterviewType,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<InterviewRowDto> CreateInterviewAsync(InterviewWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var candidate = await db.Candidates.FirstOrDefaultAsync(row => row.PublicId.ToString() == dto.CandidateId, cancellationToken)
            ?? throw new ProfileRuleException("Select a candidate.");
        var row = new Interview
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            CandidateId = candidate.Id,
            InterviewRound = Math.Max(1, dto.InterviewRound),
            ScheduledDate = dto.ScheduledDate == default ? DateTime.UtcNow.AddDays(1) : dto.ScheduledDate,
            InterviewType = string.IsNullOrWhiteSpace(dto.InterviewType) ? "Technical" : dto.InterviewType,
            Status = "Scheduled",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.Interviews.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await InterviewsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<OfferRowDto>> OffersAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.OfferLetters.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .Select(row => new OfferRowDto
            {
                Id = row.PublicId.ToString(),
                OfferNumber = row.OfferNumber,
                CandidateName = row.Candidate != null ? row.Candidate.FirstName + " " + row.Candidate.LastName : "—",
                OfferedSalary = row.OfferedSalary,
                OfferDate = row.OfferDate,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<OfferRowDto> CreateOfferAsync(OfferWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (dto.OfferedSalary <= 0) throw new ProfileRuleException("Offered salary is required.");
        var candidate = await db.Candidates.FirstOrDefaultAsync(row => row.PublicId.ToString() == dto.CandidateId, cancellationToken)
            ?? throw new ProfileRuleException("Select a candidate.");
        var count = await db.OfferLetters.CountAsync(row => row.CompanyId == actor.CompanyId, cancellationToken);
        var row = new OfferLetter
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            CandidateId = candidate.Id,
            OfferNumber = $"OFF-{DateTime.UtcNow.Year}-{count + 1:000}",
            OfferDate = DateOnly.FromDateTime(DateTime.UtcNow),
            JoinDate = dto.JoinDate,
            OfferedSalary = dto.OfferedSalary,
            Status = "Issued",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.OfferLetters.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await OffersAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<CandidateDocumentRowDto>> CandidateDocumentsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.CandidateDocuments.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .Select(row => new CandidateDocumentRowDto
            {
                Id = row.PublicId.ToString(),
                CandidateName = row.Candidate.FirstName + " " + row.Candidate.LastName,
                DocumentType = row.DocumentType,
                DocumentName = row.DocumentName,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<CandidateDocumentRowDto> CreateCandidateDocumentAsync(CandidateDocumentWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var candidate = await db.Candidates.FirstOrDefaultAsync(row => row.PublicId.ToString() == dto.CandidateId, cancellationToken)
            ?? throw new ProfileRuleException("Select a candidate.");
        var row = new CandidateDocument
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            CandidateId = candidate.Id,
            DocumentType = string.IsNullOrWhiteSpace(dto.DocumentType) ? "Resume" : dto.DocumentType.Trim(),
            DocumentName = dto.DocumentName?.Trim(),
            Status = "Received",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.CandidateDocuments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await CandidateDocumentsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<KnowledgeArticleRowDto>> KnowledgeBaseAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.KnowledgeBaseArticles.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (!actor.IsOps) query = query.Where(row => row.IsActive && row.Status == "Published");
        var rows = await query.OrderByDescending(row => row.CreatedDate)
            .Select(row => new KnowledgeArticleRowDto
            {
                Id = row.PublicId.ToString(),
                Title = row.Title,
                Category = row.Category,
                Content = row.Content,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<KnowledgeArticleRowDto> SaveKnowledgeArticleAsync(KnowledgeArticleWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Content))
            throw new ProfileRuleException("Title and content are required.");
        var row = new KnowledgeBaseArticle
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Title = dto.Title.Trim(),
            Category = string.IsNullOrWhiteSpace(dto.Category) ? "General" : dto.Category.Trim(),
            Content = dto.Content.Trim(),
            Status = "Published",
            IsActive = true,
            PublishedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.KnowledgeBaseArticles.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await KnowledgeBaseAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<AppraisalRowDto>> AppraisalsAsync(bool teamView, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.Appraisals.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (teamView)
        {
            if (!actor.CanApprove) throw new ProfileRuleException("You cannot view team appraisals.");
            if (!actor.IsOps)
            {
                var context = await team.ResolveAsync(cancellationToken);
                query = query.Where(row => context.ReportIds.Contains(row.EmployeeId));
            }
        }
        else if (!actor.IsOps)
        {
            if (actor.EmployeeId is not long selfId) return Empty<AppraisalRowDto>();
            query = query.Where(row => row.EmployeeId == selfId);
        }
        var rows = await query.OrderByDescending(row => row.CreatedDate)
            .Select(row => new AppraisalRowDto
            {
                Id = row.PublicId.ToString(),
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                ReviewPeriodStart = row.ReviewPeriodStart,
                ReviewPeriodEnd = row.ReviewPeriodEnd,
                SelfAssessment = row.SelfAssessment,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<AppraisalRowDto> SaveAppraisalAsync(AppraisalWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        var year = DateTime.UtcNow.Year;
        var row = await db.Appraisals.FirstOrDefaultAsync(item =>
            item.CompanyId == actor.CompanyId && item.EmployeeId == employeeId && item.ReviewPeriodStart.Year == year && !item.IsDeleted, cancellationToken);
        if (row is null)
        {
            row = new Appraisal
            {
                PublicId = Guid.NewGuid(),
                CompanyId = actor.CompanyId,
                EmployeeId = employeeId,
                ReviewPeriodStart = new DateOnly(year, 4, 1),
                ReviewPeriodEnd = new DateOnly(year + 1, 3, 31),
                Status = "InProgress",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = actor.UserId
            };
            db.Appraisals.Add(row);
        }
        row.SelfAssessment = dto.SelfAssessment?.Trim();
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await AppraisalsAsync(false, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<SmsTemplateRowDto>> SmsTemplatesAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.SmsTemplates.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new SmsTemplateRowDto
            {
                Id = row.PublicId.ToString(),
                Code = row.Code,
                Name = row.Name,
                Body = row.Body,
                Module = row.Module,
                IsActive = row.IsActive
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<SmsTemplateRowDto> SaveSmsTemplateAsync(SmsTemplateWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Body))
            throw new ProfileRuleException("Name and body are required.");
        var row = new SmsTemplate
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Code = string.IsNullOrWhiteSpace(dto.Code) ? $"SMS-{DateTime.UtcNow:yyyyMMddHHmm}" : dto.Code.Trim(),
            Name = dto.Name.Trim(),
            Body = dto.Body.Trim(),
            Module = dto.Module?.Trim(),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.SmsTemplates.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await SmsTemplatesAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<TrainingRowDto> AssignTrainingAsync(Guid id, TrainingAssignDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (!actor.CanApprove) throw new ProfileRuleException("You cannot assign training.");
        var program = await db.TrainingPrograms.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Training program not found.");
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId.ToString() == dto.EmployeeId, cancellationToken)
            ?? throw new ProfileRuleException("Select an employee.");
        if (!actor.IsOps)
        {
            var context = await team.ResolveAsync(cancellationToken);
            if (!context.CanManage(employee.Id)) throw new ProfileRuleException("This employee is not in your team.");
        }
        if (await db.TrainingEnrollments.AnyAsync(row => row.TrainingProgramId == program.Id && row.EmployeeId == employee.Id && !row.IsDeleted, cancellationToken))
            throw new ProfileRuleException("Already assigned.");
        db.TrainingEnrollments.Add(new TrainingEnrollment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            EmployeeId = employee.Id,
            TrainingProgramId = program.Id,
            AssignedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = "Assigned",
            EnrollmentType = "Assigned",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return (await TrainingAsync(cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<PagedResult<SurveyResultRowDto>> SurveyResultsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var surveys = await db.Surveys.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted).ToListAsync(cancellationToken);
        var counts = await db.SurveyResponses.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .GroupBy(row => row.SurveyId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
        return Page(surveys.Select(row => new SurveyResultRowDto
        {
            Id = row.PublicId.ToString(),
            Title = row.Title,
            Status = row.Status,
            Responses = counts.GetValueOrDefault(row.Id)
        }).ToList());
    }

    public async Task<HelpdeskReportDto> HelpdeskReportsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.HelpDeskTickets.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .GroupBy(row => row.Status)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);
        return new HelpdeskReportDto
        {
            Open = rows.FirstOrDefault(row => row.Key == "Open")?.Count ?? 0,
            InProgress = rows.FirstOrDefault(row => row.Key == "InProgress")?.Count ?? 0,
            Resolved = rows.FirstOrDefault(row => row.Key == "Resolved")?.Count ?? 0,
            Closed = rows.FirstOrDefault(row => row.Key == "Closed")?.Count ?? 0
        };
    }

    public async Task<PagedResult<PayrollPolicyRowDto>> PayrollPoliciesAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.PayrollPolicies.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new PayrollPolicyRowDto
            {
                Id = row.PublicId.ToString(),
                Code = row.Code,
                Name = row.Name,
                PayFrequency = row.PayFrequency,
                IsActive = row.IsActive
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<PayrollPolicyRowDto> SavePayrollPolicyAsync(PayrollPolicyWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new ProfileRuleException("Policy name is required.");
        var row = new PayrollPolicy
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Code = string.IsNullOrWhiteSpace(dto.Code) ? $"POL-{DateTime.UtcNow:yyyyMMddHHmm}" : dto.Code.Trim(),
            Name = dto.Name.Trim(),
            CurrencyCode = "INR",
            PayFrequency = string.IsNullOrWhiteSpace(dto.PayFrequency) ? "Monthly" : dto.PayFrequency,
            PayrollDayMethod = "FixedDay",
            RoundingMode = "Nearest",
            RoundingPrecision = 0,
            EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.PayrollPolicies.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await PayrollPoliciesAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<StatutoryRuleRowDto>> StatutoryRulesAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.PayrollStatutoryRules.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId)
            .OrderBy(row => row.Name)
            .Select(row => new StatutoryRuleRowDto
            {
                Id = row.PublicId.ToString(),
                RuleCode = row.RuleCode,
                Name = row.Name,
                RuleType = row.RuleType,
                EffectiveFrom = row.EffectiveFrom
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<StatutoryRuleRowDto> SaveStatutoryRuleAsync(StatutoryRuleWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new ProfileRuleException("Rule name is required.");
        var row = new PayrollStatutoryRule
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            RuleCode = string.IsNullOrWhiteSpace(dto.RuleCode) ? $"STAT-{DateTime.UtcNow:yyyyMMddHHmm}" : dto.RuleCode.Trim(),
            Name = dto.Name.Trim(),
            RuleType = string.IsNullOrWhiteSpace(dto.RuleType) ? "PF" : dto.RuleType.Trim(),
            EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId,
            IsActive = true
        };
        db.PayrollStatutoryRules.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await StatutoryRulesAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<BiometricDeviceRowDto>> BiometricDevicesAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.BiometricDevices.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.DeviceName)
            .Select(row => new BiometricDeviceRowDto
            {
                Id = row.PublicId.ToString(),
                DeviceCode = row.DeviceCode,
                DeviceName = row.DeviceName,
                Vendor = row.Vendor,
                Status = row.Status,
                Location = row.Location,
                LastSeenAt = row.LastSeenAt
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<BiometricDeviceRowDto> SaveBiometricDeviceAsync(BiometricDeviceWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.DeviceName)) throw new ProfileRuleException("Device name is required.");
        var plainKey = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        var row = new BiometricDevice
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            DeviceCode = string.IsNullOrWhiteSpace(dto.DeviceCode) ? $"BIO-{DateTime.UtcNow:yyyyMMddHHmm}" : dto.DeviceCode.Trim(),
            DeviceName = dto.DeviceName.Trim(),
            Vendor = string.IsNullOrWhiteSpace(dto.Vendor) ? "Generic" : dto.Vendor.Trim(),
            Location = string.IsNullOrWhiteSpace(dto.Location) ? null : dto.Location.Trim(),
            DeviceIp = string.IsNullOrWhiteSpace(dto.DeviceIp) ? null : dto.DeviceIp.Trim(),
            AllowedIpList = string.IsNullOrWhiteSpace(dto.AllowedIpList) ? null : dto.AllowedIpList.Trim(),
            TimeZoneId = string.IsNullOrWhiteSpace(dto.TimeZoneId) ? "India Standard Time" : dto.TimeZoneId.Trim(),
            ApiKeyHash = BCrypt.Net.BCrypt.HashPassword(plainKey),
            Status = "Active",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.BiometricDevices.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        var saved = (await BiometricDevicesAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
        saved.ApiKey = plainKey;
        return saved;
    }

    public async Task<PagedResult<ApprovalWorkflowRowDto>> ApprovalWorkflowsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.ApprovalWorkflows.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new ApprovalWorkflowRowDto
            {
                Id = row.PublicId.ToString(),
                Name = row.Name,
                EntityType = row.EntityType,
                Description = row.Description,
                IsDefault = row.IsDefault,
                IsActive = row.IsActive,
                Steps = row.ApprovalSteps.Count(step => !step.IsDeleted)
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<ApprovalWorkflowRowDto> SaveApprovalWorkflowAsync(ApprovalWorkflowWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new ProfileRuleException("Workflow name is required.");
        var row = new ApprovalWorkflow
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Name = dto.Name.Trim(),
            EntityType = string.IsNullOrWhiteSpace(dto.EntityType) ? "Leave" : dto.EntityType.Trim(),
            Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim(),
            IsDefault = false,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.ApprovalWorkflows.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await ApprovalWorkflowsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<IntegrationRowDto>> IntegrationsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.Integrations.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new IntegrationRowDto
            {
                Id = row.PublicId.ToString(),
                Name = row.Name,
                IntegrationType = row.IntegrationType,
                Provider = row.Provider,
                IsActive = row.IsActive,
                LastSyncDate = row.LastSyncDate
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<IntegrationRowDto> SaveIntegrationAsync(IntegrationWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new ProfileRuleException("Integration name is required.");
        var row = new Integration
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Name = dto.Name.Trim(),
            IntegrationType = string.IsNullOrWhiteSpace(dto.IntegrationType) ? "Generic" : dto.IntegrationType.Trim(),
            Provider = string.IsNullOrWhiteSpace(dto.Provider) ? null : dto.Provider.Trim(),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.Integrations.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await IntegrationsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<PayrollProfileRowDto>> PayrollProfilesAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await (
            from profile in db.EmployeePayrollProfiles.AsNoTracking()
            join employee in db.Employees.AsNoTracking() on profile.EmployeeId equals employee.Id
            join policy in db.PayrollPolicies.AsNoTracking() on profile.PayrollPolicyId equals policy.Id into policies
            from policy in policies.DefaultIfEmpty()
            where profile.CompanyId == actor.CompanyId && !profile.IsDeleted
            orderby employee.FirstName, employee.LastName
            select new PayrollProfileRowDto
            {
                Id = profile.PublicId.ToString(),
                EmployeeName = (employee.FirstName + " " + employee.LastName).Trim(),
                CurrencyCode = profile.CurrencyCode,
                ReadinessStatus = profile.ReadinessStatus,
                MissingRequirements = profile.MissingRequirements,
                PolicyName = policy != null ? policy.Name : null
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<PayrollSecurityStatusDto> PayrollSecurityAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var row = await db.PayrollSecuritySettings.AsNoTracking()
            .Where(item => item.CompanyId == actor.CompanyId && !item.IsDeleted && item.IsActive)
            .OrderByDescending(item => item.ModifiedDate ?? item.CreatedDate)
            .Select(item => new { item.CreatedDate, item.ModifiedDate })
            .FirstOrDefaultAsync(cancellationToken);
        return new PayrollSecurityStatusDto
        {
            Configured = row != null,
            LastModified = row?.ModifiedDate ?? row?.CreatedDate
        };
    }

    public async Task<PagedResult<WorkCalendarRowDto>> WorkCalendarsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.WorkCalendars.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.Name)
            .Select(row => new WorkCalendarRowDto
            {
                Id = row.PublicId.ToString(),
                Name = row.Name,
                Location = row.Location,
                EffectiveFrom = row.EffectiveFrom,
                EffectiveTo = row.EffectiveTo,
                TimeZoneId = row.TimeZoneId,
                IsActive = row.IsActive
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<WorkCalendarRowDto> SaveWorkCalendarAsync(WorkCalendarWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new ProfileRuleException("Calendar name is required.");
        var from = dto.EffectiveFrom ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var row = new WorkCalendar
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Name = dto.Name.Trim(),
            Location = string.IsNullOrWhiteSpace(dto.Location) ? null : dto.Location.Trim(),
            EffectiveFrom = from,
            EffectiveTo = dto.EffectiveTo ?? from.AddYears(1),
            TimeZoneId = "Asia/Kolkata",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.WorkCalendars.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await WorkCalendarsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<PayComponentRowDto>> PayComponentsAsync(string? type, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var query = db.PayrollComponents.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (!string.IsNullOrWhiteSpace(type))
            query = query.Where(row => row.ComponentType == type);
        var rows = await query.OrderBy(row => row.DisplayOrder).ThenBy(row => row.Name)
            .Select(row => new PayComponentRowDto
            {
                Id = row.PublicId.ToString(),
                Code = row.Code,
                Name = row.Name,
                ComponentType = row.ComponentType,
                IsActive = row.IsActive
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<PayComponentRowDto> SavePayComponentAsync(PayComponentWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Name)) throw new ProfileRuleException("Component name is required.");
        var type = string.IsNullOrWhiteSpace(dto.ComponentType) ? "Allowance" : dto.ComponentType.Trim();
        if (type is not ("Allowance" or "Deduction"))
            throw new ProfileRuleException("Component type must be Allowance or Deduction.");
        var row = new PayrollComponent
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Code = string.IsNullOrWhiteSpace(dto.Code) ? $"{type[..3].ToUpperInvariant()}-{DateTime.UtcNow:yyyyMMddHHmm}" : dto.Code.Trim(),
            Name = dto.Name.Trim(),
            ComponentType = type,
            FormulaType = "Fixed",
            EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow),
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.PayrollComponents.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await PayComponentsAsync(type, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }
}
