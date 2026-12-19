using Hrms.Access;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.Workplace;
using Hrms.Services.Implementation.Employees;
using Hrms.Services.Implementation.Team;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Workplace;

public sealed partial class WorkplaceService(
    HrmsDbContext db,
    ICurrentUserService currentUser,
    CurrentEmployeeResolver employees,
    TeamContextResolver team) : IWorkplaceService
{
    public async Task<WorkplaceLookupsDto> LookupsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        return new WorkplaceLookupsDto
        {
            ExpenseCategories = await db.ExpenseCategories.AsNoTracking()
                .Where(row => row.CompanyId == actor.CompanyId && row.IsActive)
                .OrderBy(row => row.Name)
                .Select(row => new WorkplaceOptionDto { Id = row.PublicId.ToString(), Name = row.Name, Code = row.Code })
                .ToListAsync(cancellationToken),
            LookupCategories = await db.LookupCategories.AsNoTracking()
                .Where(row => row.CompanyId == actor.CompanyId && row.IsActive)
                .OrderBy(row => row.Name)
                .Select(row => new WorkplaceOptionDto { Id = row.PublicId.ToString(), Name = row.Name, Code = row.Code })
                .ToListAsync(cancellationToken),
            Employees = await db.Employees.AsNoTracking()
                .Where(row => row.CompanyId == actor.CompanyId && row.IsActive)
                .OrderBy(row => row.FirstName)
                .Select(row => new WorkplaceOptionDto { Id = row.PublicId.ToString(), Name = row.FirstName + " " + row.LastName, Code = row.EmployeeCode })
                .ToListAsync(cancellationToken),
            Shifts = await db.Shifts.AsNoTracking()
                .Where(row => row.CompanyId == actor.CompanyId)
                .OrderBy(row => row.Name)
                .Select(row => new WorkplaceOptionDto { Id = row.PublicId.ToString(), Name = row.Name })
                .ToListAsync(cancellationToken),
            Departments = await db.Departments.AsNoTracking()
                .Where(row => row.CompanyId == actor.CompanyId && row.IsActive)
                .OrderBy(row => row.Name)
                .Select(row => new WorkplaceOptionDto { Id = row.PublicId.ToString(), Name = row.Name, Code = row.Code })
                .ToListAsync(cancellationToken),
            Branches = await db.Branches.AsNoTracking()
                .Where(row => row.CompanyId == actor.CompanyId && row.IsActive)
                .OrderBy(row => row.Name)
                .Select(row => new WorkplaceOptionDto { Id = row.PublicId.ToString(), Name = row.Name, Code = row.Code })
                .ToListAsync(cancellationToken),
            ExpenseStatuses = ["Pending", "Approved", "PartiallyApproved", "Rejected", "Reimbursed"],
            TicketPriorities = ["Low", "Medium", "High", "Urgent"],
            TicketStatuses = ["Open", "InProgress", "Resolved", "Closed"]
        };
    }

    public async Task<PagedResult<ExpenseClaimRowDto>> ExpensesAsync(string? status, bool approvals, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.ExpenseClaims.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (approvals)
        {
            if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve expense claims.");
            query = query.Where(row => row.Status == "Pending");
            if (!actor.IsOps)
            {
                var context = await team.ResolveAsync(cancellationToken);
                query = query.Where(row => context.ReportIds.Contains(row.EmployeeId));
            }
        }
        else if (!actor.IsOps)
        {
            if (actor.EmployeeId is not long selfId) return Empty<ExpenseClaimRowDto>();
            query = query.Where(row => row.EmployeeId == selfId);
        }
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(row => row.Status == status);
        var rows = await query
            .OrderByDescending(row => row.CreatedDate)
            .Select(row => new ExpenseClaimRowDto
            {
                Id = row.PublicId.ToString(),
                ClaimNumber = row.ClaimNumber,
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                CategoryName = row.ExpenseCategory.Name,
                ExpenseDate = row.ExpenseDate,
                Amount = row.Amount,
                CurrencyCode = row.CurrencyCode,
                Description = row.Description,
                Status = row.Status,
                ApprovedAmount = row.ApprovedAmount,
                RejectionReason = row.RejectionReason
            })
            .ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<ExpenseClaimRowDto> CreateExpenseAsync(ExpenseClaimWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        if (dto.Amount <= 0) throw new ProfileRuleException("Amount must be greater than zero.");
        var category = await db.ExpenseCategories.FirstOrDefaultAsync(row => row.PublicId.ToString() == dto.CategoryId && row.CompanyId == actor.CompanyId, cancellationToken)
            ?? throw new ProfileRuleException("Select an expense category.");
        var year = DateTime.UtcNow.Year;
        var count = await db.ExpenseClaims.CountAsync(row => row.CompanyId == actor.CompanyId && row.CreatedDate.Year == year, cancellationToken);
        var row = new ExpenseClaim
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            EmployeeId = employeeId,
            ClaimNumber = $"EXP-{year}-{count + 1:0000}",
            ExpenseDate = dto.ExpenseDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.ExpenseDate,
            ExpenseCategoryId = category.Id,
            Amount = dto.Amount,
            CurrencyCode = "INR",
            Description = dto.Description?.Trim(),
            Status = "Pending",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.ExpenseClaims.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await ExpensesAsync(null, false, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public Task<ExpenseClaimRowDto> ApproveExpenseAsync(Guid id, ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        DecideExpenseAsync(id, true, dto, cancellationToken);

    public Task<ExpenseClaimRowDto> RejectExpenseAsync(Guid id, ExpenseDecisionDto dto, CancellationToken cancellationToken) =>
        DecideExpenseAsync(id, false, dto, cancellationToken);

    async Task<ExpenseClaimRowDto> DecideExpenseAsync(Guid id, bool approve, ExpenseDecisionDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (!actor.CanApprove) throw new ProfileRuleException("You cannot approve expense claims.");
        var row = await db.ExpenseClaims.FirstOrDefaultAsync(item => item.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Claim not found.");
        if (row.Status != "Pending") throw new ProfileRuleException("Only pending claims can be decided.");
        if (!actor.IsOps)
        {
            var context = await team.ResolveAsync(cancellationToken);
            if (!context.CanManage(row.EmployeeId)) throw new ProfileRuleException("This claim is not in your team.");
        }
        if (approve)
        {
            var amount = dto.ApprovedAmount ?? row.Amount;
            if (amount <= 0 || amount > row.Amount) throw new ProfileRuleException("Approved amount is invalid.");
            row.Status = amount < row.Amount ? "PartiallyApproved" : "Approved";
            row.ApprovedAmount = amount;
            row.ApprovedDate = DateTime.UtcNow;
            row.ApprovedByUserId = actor.UserId;
        }
        else
        {
            if (string.IsNullOrWhiteSpace(dto.Reason)) throw new ProfileRuleException("Rejection reason is required.");
            row.Status = "Rejected";
            row.RejectionReason = dto.Reason.Trim();
        }
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await ExpensesAsync(null, actor.IsOps || actor.CanApprove, cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<PagedResult<GoalRowDto>> GoalsAsync(bool teamView, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.Goals.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (teamView)
        {
            if (!actor.CanApprove) throw new ProfileRuleException("You cannot view team performance.");
            if (!actor.IsOps)
            {
                var context = await team.ResolveAsync(cancellationToken);
                query = query.Where(row => context.ReportIds.Contains(row.EmployeeId));
            }
        }
        else if (actor.EmployeeId is long selfId)
            query = query.Where(row => row.EmployeeId == selfId);
        var rows = await query.OrderBy(row => row.TargetDate).Select(row => new GoalRowDto
        {
            Id = row.PublicId.ToString(),
            EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
            Title = row.Title,
            Description = row.Description,
            TargetDate = row.TargetDate,
            Weight = row.Weight,
            ProgressPercent = row.ProgressPercent,
            Status = row.Status
        }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<GoalRowDto> SaveGoalAsync(Guid? id, GoalWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new ProfileRuleException("Goal title is required.");
        Goal row;
        if (id is Guid publicId)
        {
            row = await db.Goals.FirstOrDefaultAsync(item => item.PublicId == publicId, cancellationToken)
                ?? throw new KeyNotFoundException("Goal not found.");
            if (row.EmployeeId != employeeId && !actor.IsOps) throw new ProfileRuleException("You can only edit your goals.");
        }
        else
        {
            row = new Goal
            {
                PublicId = Guid.NewGuid(),
                CompanyId = actor.CompanyId,
                EmployeeId = employeeId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = actor.UserId
            };
            db.Goals.Add(row);
        }
        row.Title = dto.Title.Trim();
        row.Description = dto.Description?.Trim();
        row.TargetDate = dto.TargetDate == default ? DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(3)) : dto.TargetDate;
        row.Weight = dto.Weight;
        row.ProgressPercent = Math.Clamp(dto.ProgressPercent, 0, 100);
        row.Status = string.IsNullOrWhiteSpace(dto.Status) ? "InProgress" : dto.Status;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await GoalsAsync(false, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<TrainingRowDto>> TrainingAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var programs = await db.TrainingPrograms.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.StartDate)
            .ToListAsync(cancellationToken);
        var enrollments = actor.EmployeeId is long employeeId
            ? await db.TrainingEnrollments.AsNoTracking()
                .Where(row => row.EmployeeId == employeeId && !row.IsDeleted)
                .ToListAsync(cancellationToken)
            : [];
        var items = programs.Select(row =>
        {
            var enrollment = enrollments.FirstOrDefault(item => item.TrainingProgramId == row.Id);
            return new TrainingRowDto
            {
                Id = row.PublicId.ToString(),
                Code = row.Code,
                Title = row.Title,
                TrainingType = row.TrainingType,
                StartDate = row.StartDate,
                Status = row.Status,
                Enrolled = enrollment is not null,
                EnrollmentStatus = enrollment?.Status
            };
        }).ToList();
        return Page(items);
    }

    public async Task<TrainingRowDto> CreateTrainingAsync(TrainingWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new ProfileRuleException("Training title is required.");
        var count = await db.TrainingPrograms.CountAsync(row => row.CompanyId == actor.CompanyId, cancellationToken);
        var row = new TrainingProgram
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Code = $"TRN-{DateTime.UtcNow.Year}-{count + 1:000}",
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim(),
            TrainingType = string.IsNullOrWhiteSpace(dto.TrainingType) ? "Classroom" : dto.TrainingType,
            TrainingMode = "Offline",
            StartDate = dto.StartDate == default ? DateOnly.FromDateTime(DateTime.UtcNow) : dto.StartDate,
            Status = "Open",
            AttendanceThresholdPercent = 75,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.TrainingPrograms.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await TrainingAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<TrainingRowDto> EnrollAsync(Guid id, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        var program = await db.TrainingPrograms.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Training program not found.");
        if (await db.TrainingEnrollments.AnyAsync(row => row.TrainingProgramId == program.Id && row.EmployeeId == employeeId && !row.IsDeleted, cancellationToken))
            throw new ProfileRuleException("You are already enrolled.");
        db.TrainingEnrollments.Add(new TrainingEnrollment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            EmployeeId = employeeId,
            TrainingProgramId = program.Id,
            AssignedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            Status = "Assigned",
            EnrollmentType = "Self",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return (await TrainingAsync(cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<PagedResult<TicketRowDto>> TicketsAsync(bool all, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.HelpDeskTickets.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (!all || !actor.IsOps)
        {
            if (actor.EmployeeId is not long selfId) return Empty<TicketRowDto>();
            query = query.Where(row => row.EmployeeId == selfId);
        }
        var rows = await query.OrderByDescending(row => row.CreatedDate).ToListAsync(cancellationToken);
        var ids = rows.Select(row => row.Id).ToList();
        var comments = await db.HelpDeskTicketComments.AsNoTracking()
            .Where(row => ids.Contains(row.HelpDeskTicketId) && !row.IsDeleted)
            .OrderBy(row => row.CreatedDate)
            .ToListAsync(cancellationToken);
        var names = await db.Employees.AsNoTracking()
            .Where(row => rows.Select(item => item.EmployeeId).Contains(row.Id))
            .ToDictionaryAsync(row => row.Id, row => row.FirstName + " " + row.LastName, cancellationToken);
        var items = rows.Select(row => new TicketRowDto
        {
            Id = row.PublicId.ToString(),
            TicketNumber = row.TicketNumber,
            EmployeeName = names.GetValueOrDefault(row.EmployeeId, "—"),
            Category = row.Category,
            Subject = row.Subject,
            Description = row.Description,
            Priority = row.Priority,
            Status = row.Status,
            Comments = comments.Where(item => item.HelpDeskTicketId == row.Id).Select(item => new TicketCommentDto
            {
                Author = item.AuthorUserId == actor.UserId ? "You" : "Support",
                Text = item.CommentText,
                CreatedDate = item.CreatedDate
            }).ToList()
        }).ToList();
        return Page(items);
    }

    public async Task<TicketRowDto> CreateTicketAsync(TicketWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        if (string.IsNullOrWhiteSpace(dto.Subject)) throw new ProfileRuleException("Subject is required.");
        var count = await db.HelpDeskTickets.CountAsync(row => row.CompanyId == actor.CompanyId && row.CreatedDate.Year == DateTime.UtcNow.Year, cancellationToken);
        var row = new HelpDeskTicket
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            TicketNumber = $"HD-{DateTime.UtcNow.Year}-{count + 1:0000}",
            EmployeeId = employeeId,
            Category = string.IsNullOrWhiteSpace(dto.Category) ? "IT" : dto.Category.Trim(),
            Subject = dto.Subject.Trim(),
            Description = dto.Description?.Trim() ?? "",
            Priority = string.IsNullOrWhiteSpace(dto.Priority) ? "Medium" : dto.Priority,
            Status = "Open",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.HelpDeskTickets.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await TicketsAsync(false, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<TicketRowDto> CommentTicketAsync(Guid id, TicketCommentWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(dto.Text)) throw new ProfileRuleException("Comment is required.");
        var ticket = await db.HelpDeskTickets.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");
        db.HelpDeskTicketComments.Add(new HelpDeskTicketComment
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            HelpDeskTicketId = ticket.Id,
            AuthorEmployeeId = actor.EmployeeId,
            AuthorUserId = actor.UserId,
            CommentText = dto.Text.Trim(),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return (await TicketsAsync(actor.IsOps, cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<TicketRowDto> SetTicketStatusAsync(Guid id, TicketStatusDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var ticket = await db.HelpDeskTickets.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Ticket not found.");
        ticket.Status = dto.Status;
        ticket.ResolvedDate = dto.Status is "Resolved" or "Closed" ? DateTime.UtcNow : ticket.ResolvedDate;
        ticket.ClosedDate = dto.Status == "Closed" ? DateTime.UtcNow : ticket.ClosedDate;
        ticket.ModifiedDate = DateTime.UtcNow;
        ticket.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await TicketsAsync(true, cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<PagedResult<SurveyRowDto>> SurveysAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var surveys = await db.Surveys.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .ToListAsync(cancellationToken);
        var questions = await db.SurveyQuestions.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderBy(row => row.SortOrder)
            .ToListAsync(cancellationToken);
        var responses = actor.EmployeeId is long employeeId
            ? await db.SurveyResponses.AsNoTracking().Where(row => row.EmployeeId == employeeId && !row.IsDeleted).Select(row => row.SurveyId).ToListAsync(cancellationToken)
            : [];
        return Page(surveys.Select(row => new SurveyRowDto
        {
            Id = row.PublicId.ToString(),
            Title = row.Title,
            Description = row.Description,
            Status = row.Status,
            Responded = responses.Contains(row.Id),
            Questions = questions.Where(item => item.SurveyId == row.Id).Select(item => new SurveyQuestionDto
            {
                Id = item.PublicId.ToString(),
                Text = item.QuestionText,
                Type = item.QuestionType
            }).ToList()
        }).ToList());
    }

    public async Task<SurveyRowDto> CreateSurveyAsync(SurveyWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new ProfileRuleException("Survey title is required.");
        var row = new Survey
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim(),
            SurveyType = "Engagement",
            Status = "Open",
            AudienceType = "All",
            MinimumResponseThreshold = 1,
            PublishedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.Surveys.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await SurveysAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<SurveyRowDto> RespondSurveyAsync(Guid id, SurveyRespondDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        if (actor.EmployeeId is not long employeeId) throw new ProfileRuleException("Your user is not linked to an employee.");
        var survey = await db.Surveys.FirstOrDefaultAsync(row => row.PublicId == id, cancellationToken)
            ?? throw new KeyNotFoundException("Survey not found.");
        if (await db.SurveyResponses.AnyAsync(row => row.SurveyId == survey.Id && row.EmployeeId == employeeId && !row.IsDeleted, cancellationToken))
            throw new ProfileRuleException("You already responded.");
        db.SurveyResponses.Add(new SurveyResponse
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            SurveyId = survey.Id,
            EmployeeId = employeeId,
            Status = "Submitted",
            SubmittedDate = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return (await SurveysAsync(cancellationToken)).Items.First(item => item.Id == id.ToString());
    }

    public async Task<AnnouncementsListDto> AnnouncementsAsync(AnnouncementListFilter filter, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        filter ??= new AnnouncementListFilter();
        var now = DateTime.UtcNow;
        var query = db.Announcements.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (filter.PublishedOnly) query = query.Where(row => row.IsActive);

        var raw = await (
            from row in query
            join dept in db.Departments.AsNoTracking() on row.TargetDepartmentId equals dept.Id into depts
            from dept in depts.DefaultIfEmpty()
            join branch in db.Branches.AsNoTracking() on row.TargetBranchId equals branch.Id into branches
            from branch in branches.DefaultIfEmpty()
            orderby row.IsPinned descending, row.CreatedDate descending
            select new
            {
                row.PublicId,
                row.Title,
                row.Body,
                row.PublishFrom,
                row.PublishTo,
                row.IsPinned,
                row.IsActive,
                row.AudienceType,
                DepartmentId = dept != null ? dept.PublicId.ToString() : null,
                DepartmentName = dept != null ? dept.Name : null,
                BranchId = branch != null ? branch.PublicId.ToString() : null,
                BranchName = branch != null ? branch.Name : null
            }).ToListAsync(cancellationToken);

        var mapped = raw.Select(row => MapAnnouncement(
            row.PublicId,
            row.Title,
            row.Body,
            row.PublishFrom,
            row.PublishTo,
            row.IsPinned,
            row.IsActive,
            row.AudienceType,
            row.DepartmentId,
            row.DepartmentName,
            row.BranchId,
            row.BranchName,
            now)).ToList();

        var summary = new AnnouncementSummaryDto
        {
            Total = mapped.Count,
            Published = mapped.Count(item => item.Status == "Published"),
            Scheduled = mapped.Count(item => item.Status == "Scheduled"),
            Draft = mapped.Count(item => item.Status == "Draft")
        };

        IEnumerable<AnnouncementRowDto> filtered = mapped;
        if (!string.IsNullOrWhiteSpace(filter.Status))
            filtered = filtered.Where(item => string.Equals(item.Status, filter.Status.Trim(), StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(filter.Audience))
        {
            var audience = filter.Audience.Trim();
            filtered = filtered.Where(item =>
                string.Equals(item.AudienceType, audience, StringComparison.OrdinalIgnoreCase)
                || item.AudienceLabel.Contains(audience, StringComparison.OrdinalIgnoreCase));
        }
        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            filtered = filtered.Where(item =>
                item.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.Body.Contains(term, StringComparison.OrdinalIgnoreCase)
                || item.AudienceLabel.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToList();
        var pageNumber = Math.Max(1, filter.PageNumber);
        var pageSize = Math.Clamp(filter.PageSize <= 0 ? 50 : filter.PageSize, 1, 200);
        var page = list.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();
        return new AnnouncementsListDto
        {
            Items = page,
            TotalCount = list.Count,
            PageNumber = pageNumber,
            PageSize = pageSize,
            Summary = summary
        };
    }

    public async Task<AnnouncementRowDto> GetAnnouncementAsync(Guid id, CancellationToken cancellationToken)
    {
        var list = await AnnouncementsAsync(new AnnouncementListFilter { PageNumber = 1, PageSize = 500 }, cancellationToken);
        return list.Items.FirstOrDefault(item => item.Id == id.ToString())
            ?? throw new KeyNotFoundException("Announcement not found.");
    }

    public async Task<AnnouncementRowDto> SaveAnnouncementAsync(Guid? id, AnnouncementWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Body))
            throw new ProfileRuleException("Title and body are required.");

        var audienceType = string.IsNullOrWhiteSpace(dto.AudienceType) ? "All" : dto.AudienceType.Trim();
        if (!audienceType.Equals("All", StringComparison.OrdinalIgnoreCase)
            && !audienceType.Equals("Department", StringComparison.OrdinalIgnoreCase)
            && !audienceType.Equals("Branch", StringComparison.OrdinalIgnoreCase)
            && !audienceType.Equals("Location", StringComparison.OrdinalIgnoreCase))
            throw new ProfileRuleException("Audience must be All, Department, or Branch.");
        if (audienceType.Equals("Location", StringComparison.OrdinalIgnoreCase))
            audienceType = "Branch";

        long? departmentId = null;
        long? branchId = null;
        if (audienceType.Equals("Department", StringComparison.OrdinalIgnoreCase))
        {
            if (dto.TargetDepartmentId is null)
                throw new ProfileRuleException("Select a department for this audience.");
            departmentId = await db.Departments.AsNoTracking()
                .Where(row => row.PublicId == dto.TargetDepartmentId && row.CompanyId == actor.CompanyId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new ProfileRuleException("Department was not found.");
        }
        else if (audienceType.Equals("Branch", StringComparison.OrdinalIgnoreCase))
        {
            if (dto.TargetBranchId is null)
                throw new ProfileRuleException("Select a location/branch for this audience.");
            branchId = await db.Branches.AsNoTracking()
                .Where(row => row.PublicId == dto.TargetBranchId && row.CompanyId == actor.CompanyId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new ProfileRuleException("Branch was not found.");
        }

        var status = string.IsNullOrWhiteSpace(dto.Status) ? "Published" : dto.Status.Trim();
        var now = DateTime.UtcNow;
        DateTime? publishFrom = dto.PublishFrom;
        DateTime? publishTo = dto.PublishTo;
        var isActive = !status.Equals("Draft", StringComparison.OrdinalIgnoreCase);
        if (status.Equals("Published", StringComparison.OrdinalIgnoreCase))
            publishFrom ??= now;
        else if (status.Equals("Scheduled", StringComparison.OrdinalIgnoreCase))
        {
            if (publishFrom is null || publishFrom <= now)
                throw new ProfileRuleException("Scheduled announcements need a future publish date.");
            isActive = true;
        }
        else if (status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
        {
            isActive = false;
        }
        else
            throw new ProfileRuleException("Status must be Draft, Scheduled, or Published.");

        Announcement row;
        if (id is Guid publicId)
        {
            row = await db.Announcements.FirstOrDefaultAsync(
                    item => item.PublicId == publicId && item.CompanyId == actor.CompanyId && !item.IsDeleted,
                    cancellationToken)
                ?? throw new KeyNotFoundException("Announcement not found.");
        }
        else
        {
            row = new Announcement
            {
                PublicId = Guid.NewGuid(),
                CompanyId = actor.CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = actor.UserId
            };
            db.Announcements.Add(row);
        }

        row.Title = dto.Title.Trim();
        row.Body = dto.Body.Trim();
        row.IsPinned = dto.IsPinned;
        row.IsActive = isActive;
        row.AudienceType = audienceType;
        row.TargetDepartmentId = departmentId;
        row.TargetBranchId = branchId;
        row.PublishFrom = publishFrom;
        row.PublishTo = publishTo;
        row.PublishedByUserId = isActive ? actor.UserId : row.PublishedByUserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAnnouncementAsync(row.PublicId, cancellationToken);
    }

    public async Task DeleteAnnouncementAsync(Guid id, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var row = await db.Announcements.FirstOrDefaultAsync(
                item => item.PublicId == id && item.CompanyId == actor.CompanyId && !item.IsDeleted,
                cancellationToken)
            ?? throw new KeyNotFoundException("Announcement not found.");
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = actor.UserId;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    static AnnouncementRowDto MapAnnouncement(
        Guid publicId,
        string title,
        string body,
        DateTime? publishFrom,
        DateTime? publishTo,
        bool isPinned,
        bool isActive,
        string audienceType,
        string? departmentId,
        string? departmentName,
        string? branchId,
        string? branchName,
        DateTime utcNow)
    {
        var type = string.IsNullOrWhiteSpace(audienceType) ? "All" : audienceType;
        var label = type.Equals("Department", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(departmentName)
            ? $"Department: {departmentName}"
            : type.Equals("Branch", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(branchName)
                ? $"Location: {branchName}"
                : "All Employees";
        var status = !isActive
            ? "Draft"
            : publishFrom is DateTime from && from > utcNow
                ? "Scheduled"
                : "Published";
        return new AnnouncementRowDto
        {
            Id = publicId.ToString(),
            Title = title,
            Body = body,
            PublishFrom = publishFrom,
            PublishTo = publishTo,
            IsPinned = isPinned,
            IsActive = isActive,
            AudienceType = type,
            TargetDepartmentId = departmentId,
            TargetBranchId = branchId,
            AudienceLabel = label,
            Status = status
        };
    }

    public async Task<PagedResult<JobRowDto>> JobsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.JobPostings.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .Select(row => new JobRowDto
            {
                Id = row.PublicId.ToString(),
                JobCode = row.JobCode,
                Title = row.Title,
                EmploymentType = row.EmploymentType,
                Openings = row.Openings,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<JobRowDto> CreateJobAsync(JobWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.Title)) throw new ProfileRuleException("Job title is required.");
        var count = await db.JobPostings.CountAsync(row => row.CompanyId == actor.CompanyId, cancellationToken);
        var row = new JobPosting
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            JobCode = $"JOB-{DateTime.UtcNow.Year}-{count + 1:000}",
            Title = dto.Title.Trim(),
            EmploymentType = string.IsNullOrWhiteSpace(dto.EmploymentType) ? "FullTime" : dto.EmploymentType,
            Openings = Math.Max(1, dto.Openings),
            Description = dto.Description?.Trim(),
            Status = "Open",
            PostedDate = DateOnly.FromDateTime(DateTime.UtcNow),
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.JobPostings.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await JobsAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<CandidateRowDto>> CandidatesAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.Candidates.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.CreatedDate)
            .Select(row => new CandidateRowDto
            {
                Id = row.PublicId.ToString(),
                Name = row.FirstName + " " + row.LastName,
                Email = row.Email,
                JobTitle = row.JobPosting != null ? row.JobPosting.Title : null,
                Status = row.Status
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<CandidateRowDto> CreateCandidateAsync(CandidateWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        if (string.IsNullOrWhiteSpace(dto.FirstName) || string.IsNullOrWhiteSpace(dto.Email))
            throw new ProfileRuleException("Name and email are required.");
        long? jobId = null;
        if (Guid.TryParse(dto.JobId, out var jobPublicId))
            jobId = await db.JobPostings.Where(row => row.PublicId == jobPublicId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);
        var row = new Candidate
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            JobPostingId = jobId,
            FirstName = dto.FirstName.Trim(),
            LastName = (dto.LastName ?? "").Trim(),
            Email = dto.Email.Trim(),
            Status = "Applied",
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.Candidates.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await CandidatesAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<RosterRowDto>> RostersAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var rows = await db.Rosters.AsNoTracking()
            .Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted)
            .OrderByDescending(row => row.RosterDate)
            .Take(200)
            .Select(row => new RosterRowDto
            {
                Id = row.PublicId.ToString(),
                EmployeeName = row.Employee.FirstName + " " + row.Employee.LastName,
                RosterDate = row.RosterDate,
                ShiftName = row.Shift != null ? row.Shift.Name : null,
                IsWeekOff = row.IsWeekOff
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<RosterRowDto> SaveRosterAsync(RosterWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var employee = await db.Employees.FirstOrDefaultAsync(row => row.PublicId.ToString() == dto.EmployeeId, cancellationToken)
            ?? throw new ProfileRuleException("Select an employee.");
        long? shiftId = null;
        if (Guid.TryParse(dto.ShiftId, out var shiftPublicId))
            shiftId = await db.Shifts.Where(row => row.PublicId == shiftPublicId).Select(row => (long?)row.Id).FirstOrDefaultAsync(cancellationToken);
        var row = new Roster
        {
            PublicId = Guid.NewGuid(),
            CompanyId = actor.CompanyId,
            EmployeeId = employee.Id,
            RosterDate = dto.RosterDate,
            ShiftId = shiftId,
            IsWeekOff = dto.IsWeekOff,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = actor.UserId
        };
        db.Rosters.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        return (await RostersAsync(cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<PagedResult<LookupValueRowDto>> LookupValuesAsync(string? categoryId, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        var query = db.LookupValues.AsNoTracking().Where(row => row.CompanyId == actor.CompanyId && !row.IsDeleted);
        if (Guid.TryParse(categoryId, out var categoryPublicId))
            query = query.Where(row => row.LookupCategory.PublicId == categoryPublicId);
        var rows = await query.OrderBy(row => row.LookupCategory.Name).ThenBy(row => row.DisplayOrder)
            .Select(row => new LookupValueRowDto
            {
                Id = row.PublicId.ToString(),
                CategoryId = row.LookupCategory.PublicId.ToString(),
                CategoryName = row.LookupCategory.Name,
                Code = row.Code,
                Name = row.Name,
                DisplayOrder = row.DisplayOrder,
                IsActive = row.IsActive
            }).ToListAsync(cancellationToken);
        return Page(rows);
    }

    public async Task<LookupValueRowDto> SaveLookupValueAsync(Guid? id, LookupValueWriteDto dto, CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        var category = await db.LookupCategories.FirstOrDefaultAsync(row => row.PublicId.ToString() == dto.CategoryId, cancellationToken)
            ?? throw new ProfileRuleException("Select a lookup category.");
        LookupValue row;
        if (id is Guid publicId)
        {
            row = await db.LookupValues.FirstOrDefaultAsync(item => item.PublicId == publicId, cancellationToken)
                ?? throw new KeyNotFoundException("Lookup value not found.");
        }
        else
        {
            row = new LookupValue
            {
                PublicId = Guid.NewGuid(),
                CompanyId = actor.CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = actor.UserId
            };
            db.LookupValues.Add(row);
        }
        row.LookupCategoryId = category.Id;
        row.Code = dto.Code.Trim();
        row.Name = dto.Name.Trim();
        row.DisplayOrder = dto.DisplayOrder;
        row.IsActive = dto.IsActive;
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = actor.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return (await LookupValuesAsync(null, cancellationToken)).Items.First(item => item.Id == row.PublicId.ToString());
    }

    public async Task<WorkplaceReportDto> ReportsAsync(CancellationToken cancellationToken)
    {
        var actor = await ActorAsync(cancellationToken);
        RequireOps(actor);
        return new WorkplaceReportDto
        {
            Employees = await db.Employees.CountAsync(row => row.CompanyId == actor.CompanyId && row.IsActive, cancellationToken),
            PendingExpenses = await db.ExpenseClaims.CountAsync(row => row.CompanyId == actor.CompanyId && row.Status == "Pending" && !row.IsDeleted, cancellationToken),
            OpenTickets = await db.HelpDeskTickets.CountAsync(row => row.CompanyId == actor.CompanyId && row.Status != "Closed" && !row.IsDeleted, cancellationToken),
            OpenJobs = await db.JobPostings.CountAsync(row => row.CompanyId == actor.CompanyId && row.Status == "Open" && !row.IsDeleted, cancellationToken),
            ActiveSurveys = await db.Surveys.CountAsync(row => row.CompanyId == actor.CompanyId && row.Status == "Open" && !row.IsDeleted, cancellationToken),
            TrainingPrograms = await db.TrainingPrograms.CountAsync(row => row.CompanyId == actor.CompanyId && !row.IsDeleted, cancellationToken)
        };
    }

    async Task<Actor> ActorAsync(CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not long userId) throw new ProfileRuleException("Sign in again.");
        var employee = await employees.TryAsync(cancellationToken);
        var user = await db.Users.AsNoTracking().FirstAsync(row => row.Id == userId, cancellationToken);
        var companyId = employee?.CompanyId ?? user.CompanyId;
        var isOps = currentUser.IsSystemAdmin
            || currentUser.Roles.Any(role => AccessRules.PeopleSettingsNavRoles.Contains(role, StringComparer.OrdinalIgnoreCase));
        var canApprove = isOps || AccessRules.HasTeamManagementRole(currentUser.Roles);
        return new Actor(userId, companyId, employee?.Id, isOps, canApprove);
    }

    static void RequireOps(Actor actor)
    {
        if (!actor.IsOps) throw new ProfileRuleException("You do not have access to this page.");
    }

    static PagedResult<T> Page<T>(IReadOnlyList<T> items) => PagedResult<T>.Create(items, items.Count, 1, Math.Max(items.Count, 1));
    static PagedResult<T> Empty<T>() => PagedResult<T>.Create([], 0, 1, 20);

    sealed record Actor(long UserId, long CompanyId, long? EmployeeId, bool IsOps, bool CanApprove);
}
