using System.Text.Json;
using Hrms.Constant;
using Hrms.DBContext;
using Hrms.Entities;
using Hrms.Models.Common;
using Hrms.Models.System;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.SystemDesk;

public sealed class SystemMasterService(HrmsDbContext db, ICurrentUserService currentUser) : ISystemMasterService
{
    public const string ScheduledTrigger = "ScheduledDailyEmail";
    static readonly TriggerOptionDto[] Triggers =
    [
        new("LateCheckIn", "Late Check-In", "Attendance"),
        new("MissingCheckout", "Missing Check-out", "Attendance"),
        new("AbsentMarked", "Absent Marked", "Attendance"),
        new("LeaveSubmitted", "Leave Submitted", "Leave"),
        new("LeaveApproved", "Leave Approved", "Leave"),
        new("LeaveRejected", "Leave Rejected", "Leave"),
        new("Birthday", "Birthday", "Employee"),
        new("WorkAnniversary", "Work Anniversary", "Employee"),
        new("ProbationEnding", "Probation Ending", "Employee"),
        new("PayrollProcessed", "Payroll Processed", "Payroll"),
        new(ScheduledTrigger, "Daily scheduled email", "Scheduled")
    ];

    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<SystemLookupsDto> GetLookupsAsync(CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var templateRows = await db.EmailTemplates.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.Name).Select(row => new { row.PublicId, row.Name }).ToListAsync(cancellationToken);
        var roleRows = await db.Roles.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.Name).Select(row => new { row.PublicId, row.Name }).ToListAsync(cancellationToken);
        var departmentRows = await db.Departments.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.Code).Select(row => new { row.PublicId, row.Name, row.Code }).ToListAsync(cancellationToken);
        var employeeRows = await db.Employees.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.EmployeeCode).Select(row => new { row.PublicId, row.EmployeeCode, row.FirstName, row.LastName }).ToListAsync(cancellationToken);
        var templates = templateRows.Select(row => new SystemLookupDto(row.PublicId.ToString(), row.Name)).ToList();
        var roles = roleRows.Select(row => new SystemLookupDto(row.PublicId.ToString(), row.Name)).ToList();
        var departments = departmentRows.Select(row => new SystemLookupDto(row.PublicId.ToString(), row.Name, row.Code)).ToList();
        var employees = employeeRows.Select(row => new SystemLookupDto(row.PublicId.ToString(), row.FirstName + " " + row.LastName, row.EmployeeCode)).ToList();
        var designationRows = await db.Designations.AsNoTracking().Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderBy(row => row.Name).Select(row => new SystemLookupDto(row.PublicId.ToString(), row.Name)).ToListAsync(cancellationToken);
        var organizations = await db.Companies.IgnoreQueryFilters().AsNoTracking().Where(row => !row.IsDeleted)
            .OrderBy(row => row.Name).Select(row => new SystemLookupDto(row.PublicId.ToString(), row.Name, row.Code)).ToListAsync(cancellationToken);
        return new SystemLookupsDto(templates, roles, departments, employees, Triggers, designationRows, organizations);
    }

    public async Task<PagedResult<EmailTemplateRowDto>> SearchTemplatesAsync(SystemListFilter request, CancellationToken cancellationToken)
    {
        var query = db.EmailTemplates.AsNoTracking().Where(row => row.CompanyId == CompanyId);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Name.Contains(term) || row.Subject.Contains(term) || row.Code.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(row => row.Name).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new EmailTemplateRowDto(row.PublicId, row.Name, row.Subject, row.IsActive)).ToListAsync(cancellationToken);
        return PagedResult<EmailTemplateRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<EmailTemplateDetailDto> GetTemplateAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireTemplateAsync(id, cancellationToken);
        return Map(row);
    }

    public async Task<EmailTemplateDetailDto> SaveTemplateAsync(Guid? id, SaveEmailTemplateDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var name = Required(dto.Name, "Name");
        var subject = Required(dto.Subject, "Subject");
        var body = Required(dto.Body, "HTML body");
        EmailTemplate row;
        if (id is Guid publicId)
        {
            row = await RequireTemplateAsync(publicId, cancellationToken);
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
        }
        else
        {
            var code = await UniqueCodeAsync(name, cancellationToken);
            row = new EmailTemplate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                Code = code,
                Module = "General",
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.EmailTemplates.Add(row);
        }
        row.Name = name;
        row.Subject = subject;
        row.BodyHtml = body;
        row.IsActive = dto.IsActive;
        await db.SaveChangesAsync(cancellationToken);
        return Map(row);
    }

    public async Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireTemplateAsync(id, cancellationToken);
        if (await db.NotificationRules.AnyAsync(rule => rule.EmailTemplateId == row.Id, cancellationToken))
            throw new InvalidOperationException("This template is used by a notification rule.");
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<NotificationRuleRowDto>> SearchRulesAsync(SystemListFilter request, CancellationToken cancellationToken)
    {
        var query = db.NotificationRules.AsNoTracking().Where(row => row.CompanyId == CompanyId);
        if (ActiveOf(request.Status) is bool active) query = query.Where(row => row.IsActive == active);
        if (string.Equals(request.Type, "Scheduled", StringComparison.OrdinalIgnoreCase)) query = query.Where(row => row.TriggerCode == ScheduledTrigger);
        else if (string.Equals(request.Type, "Event", StringComparison.OrdinalIgnoreCase)) query = query.Where(row => row.TriggerCode != ScheduledTrigger);
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            query = query.Where(row => row.Name.Contains(term) || row.TriggerCode.Contains(term));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderBy(row => row.Name).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var templateIds = page.Select(row => row.EmailTemplateId).Distinct().ToList();
        var ruleIds = page.Select(row => row.Id).ToList();
        var templates = await db.EmailTemplates.AsNoTracking().Where(row => templateIds.Contains(row.Id)).ToDictionaryAsync(row => row.Id, row => row.Name, cancellationToken);
        var counts = await db.NotificationRuleRecipients.AsNoTracking().Where(row => ruleIds.Contains(row.NotificationRuleId))
            .GroupBy(row => row.NotificationRuleId).Select(group => new { group.Key, Count = group.Count() }).ToListAsync(cancellationToken);
        var countByRule = counts.ToDictionary(row => row.Key, row => row.Count);
        var items = page.Select(row => new NotificationRuleRowDto(
            row.PublicId, row.Name, row.TriggerCode, TriggerLabel(row.TriggerCode), RunAt(row.ScheduleJson),
            templates.GetValueOrDefault(row.EmailTemplateId), countByRule.GetValueOrDefault(row.Id), row.IsActive)).ToList();
        return PagedResult<NotificationRuleRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    public async Task<NotificationRuleDetailDto> GetRuleAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await RequireRuleAsync(id, cancellationToken);
        var recipients = await RecipientsAsync(row.Id, cancellationToken);
        return new NotificationRuleDetailDto(row.PublicId, row.Name, row.TriggerCode, row.EmailTemplate.PublicId, RunAt(row.ScheduleJson), row.IsActive, recipients);
    }

    public async Task<NotificationRuleDetailDto> SaveRuleAsync(Guid? id, SaveNotificationRuleDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var name = Required(dto.Name, "Rule name");
        var trigger = Triggers.FirstOrDefault(row => row.Code == dto.TriggerCode) ?? throw new InvalidOperationException("Select an event trigger.");
        var template = await db.EmailTemplates.FirstOrDefaultAsync(row => row.PublicId == dto.EmailTemplateId && row.CompanyId == CompanyId, cancellationToken)
            ?? throw new KeyNotFoundException("Email template was not found.");
        var recipients = dto.Recipients ?? [];
        if (recipients.Count == 0) throw new InvalidOperationException("Name, template and at least one recipient are required.");
        var scheduled = trigger.Code == ScheduledTrigger;
        if (scheduled && string.IsNullOrWhiteSpace(dto.RunAtLocalTime)) throw new InvalidOperationException("Send time is required for scheduled rules.");

        NotificationRule row;
        if (id is Guid publicId)
        {
            row = await RequireRuleAsync(publicId, cancellationToken);
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
        }
        else
        {
            row = new NotificationRule
            {
                PublicId = Guid.NewGuid(),
                CompanyId = CompanyId,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.NotificationRules.Add(row);
        }
        row.Name = name;
        row.TriggerCode = trigger.Code;
        row.EmailTemplateId = template.Id;
        row.MinLateMinutes = 0;
        row.IsActive = dto.IsActive;
        row.ScheduleJson = scheduled ? JsonSerializer.Serialize(new { runAt = dto.RunAtLocalTime!.Trim()[..Math.Min(5, dto.RunAtLocalTime.Trim().Length)] }) : null;
        await db.SaveChangesAsync(cancellationToken);
        await ReplaceRecipientsAsync(row, recipients, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return new NotificationRuleDetailDto(row.PublicId, row.Name, row.TriggerCode, template.PublicId, RunAt(row.ScheduleJson), row.IsActive, await RecipientsAsync(row.Id, cancellationToken));
    }

    public async Task DeleteRuleAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireRuleAsync(id, cancellationToken);
        row.IsDeleted = true;
        row.IsActive = false;
        row.DeletedDate = DateTime.UtcNow;
        row.DeletedBy = currentUser.UserId;
        var recipients = await db.NotificationRuleRecipients.Where(item => item.NotificationRuleId == row.Id).ToListAsync(cancellationToken);
        foreach (var recipient in recipients)
        {
            recipient.IsDeleted = true;
            recipient.DeletedDate = DateTime.UtcNow;
            recipient.DeletedBy = currentUser.UserId;
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<string> SendTestEmailAsync(TestEmailDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var email = Required(dto.ToEmail, "Email address");
        db.NotificationSendLogs.Add(new NotificationSendLog
        {
            CompanyId = CompanyId,
            TriggerCode = "TestEmail",
            ToEmail = email,
            Subject = "Aetram HRMS test email",
            Status = "Queued",
            ErrorMessage = "Mail delivery is not configured on this server. The request was recorded.",
            SentAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return "Test email was recorded. Mail delivery is not configured on this server.";
    }

    public async Task<string> SendRuleNowAsync(Guid id, CancellationToken cancellationToken)
    {
        RequireWrite();
        var row = await RequireRuleAsync(id, cancellationToken);
        if (!row.IsActive || row.TriggerCode != ScheduledTrigger) throw new InvalidOperationException("Only an active scheduled rule can be sent now.");
        db.NotificationSendLogs.Add(new NotificationSendLog
        {
            CompanyId = CompanyId,
            NotificationRuleId = row.Id,
            TriggerCode = row.TriggerCode,
            RelatedEntityPublicId = row.PublicId,
            ToEmail = "rule-recipients",
            Subject = row.EmailTemplate.Subject,
            Status = "Queued",
            ErrorMessage = "Mail delivery is not configured on this server. The send was recorded.",
            SentAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        });
        await db.SaveChangesAsync(cancellationToken);
        return "Send recorded. Mail delivery is not configured on this server.";
    }

    public async Task<PagedResult<AuditLogRowDto>> SearchAuditAsync(SystemListFilter request, CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var query = db.AuditLogs.AsNoTracking().Where(row => row.CompanyId == companyId);
        if (request.DateFrom is DateOnly from) query = query.Where(row => row.CreatedDate >= from.ToDateTime(TimeOnly.MinValue));
        if (request.DateTo is DateOnly to) query = query.Where(row => row.CreatedDate < to.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (!string.IsNullOrWhiteSpace(request.Module))
        {
            var module = request.Module.Trim();
            query = query.Where(row => row.EntityName == module);
        }
        if (!string.IsNullOrWhiteSpace(request.Action))
        {
            var action = request.Action.Trim();
            query = query.Where(row => row.Action == action);
        }
        if (request.UserId is Guid userPublicId)
        {
            var userId = await db.Users.AsNoTracking()
                .Where(row => row.PublicId == userPublicId && row.CompanyId == companyId)
                .Select(row => (long?)row.Id)
                .FirstOrDefaultAsync(cancellationToken);
            query = userId is null ? query.Where(_ => false) : query.Where(row => row.UserId == userId);
        }
        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var term = request.SearchTerm.Trim();
            var userIds = await db.Users.AsNoTracking().Where(row => row.CompanyId == companyId && (row.FirstName.Contains(term) || row.LastName.Contains(term) || row.Email.Contains(term)))
                .Select(row => row.Id).ToListAsync(cancellationToken);
            query = query.Where(row => row.EntityName.Contains(term) || row.Action.Contains(term) || row.EntityKey.Contains(term)
                || (row.IpAddress != null && row.IpAddress.Contains(term))
                || (row.UserId != null && userIds.Contains(row.UserId.Value)));
        }
        var total = await query.CountAsync(cancellationToken);
        var page = await query.OrderByDescending(row => row.CreatedDate).Skip((request.PageNumber - 1) * request.PageSize).Take(request.PageSize).ToListAsync(cancellationToken);
        var ids = page.Where(row => row.UserId != null).Select(row => row.UserId!.Value).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(row => ids.Contains(row.Id))
            .Select(row => new { row.Id, row.PublicId, Name = row.FirstName + " " + row.LastName })
            .ToListAsync(cancellationToken);
        var byId = users.ToDictionary(row => row.Id);
        var items = page.Select(row =>
        {
            string? userName = null;
            string? userId = null;
            if (row.UserId is long uid && byId.TryGetValue(uid, out var user))
            {
                userName = user.Name;
                userId = user.PublicId.ToString();
            }
            return new AuditLogRowDto(
                row.CreatedDate,
                userName,
                userId,
                row.EntityName,
                row.Action,
                Detail(row),
                row.IpAddress);
        }).ToList();
        return PagedResult<AuditLogRowDto>.Create(items, total, request.PageNumber, request.PageSize);
    }

    async Task ReplaceRecipientsAsync(NotificationRule rule, IReadOnlyList<RecipientDto> recipients, CancellationToken cancellationToken)
    {
        var existing = await db.NotificationRuleRecipients.Where(row => row.NotificationRuleId == rule.Id).ToListAsync(cancellationToken);
        db.NotificationRuleRecipients.RemoveRange(existing);
        foreach (var recipient in recipients)
        {
            var mapped = await MapRecipientAsync(recipient, cancellationToken);
            db.NotificationRuleRecipients.Add(new NotificationRuleRecipient
            {
                PublicId = Guid.NewGuid(),
                CompanyId = rule.CompanyId,
                NotificationRuleId = rule.Id,
                RecipientType = mapped.Type,
                RoleId = mapped.RoleId,
                Email = mapped.Email,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            });
        }
    }

    async Task<(string Type, long? RoleId, string? Email)> MapRecipientAsync(RecipientDto recipient, CancellationToken cancellationToken)
    {
        var type = recipient.Type?.Trim() ?? "";
        if (type is "Self") return ("Employee", null, null);
        if (type is "ReportingManager") return ("Manager", null, null);
        if (type is "Role")
        {
            if (!Guid.TryParse(recipient.TargetId, out var roleId)) throw new InvalidOperationException("Select a role for the recipient.");
            var role = await db.Roles.AsNoTracking().FirstOrDefaultAsync(row => row.PublicId == roleId && row.CompanyId == CompanyId, cancellationToken)
                ?? throw new KeyNotFoundException("Role was not found.");
            return ("Role", role.Id, null);
        }
        if (type is "Employee")
        {
            if (!Guid.TryParse(recipient.TargetId, out var employeeId)) throw new InvalidOperationException("Select an employee for the recipient.");
            var email = await db.Employees.AsNoTracking().Where(row => row.PublicId == employeeId && row.CompanyId == CompanyId).Select(row => row.WorkEmail ?? row.PersonalEmail).FirstOrDefaultAsync(cancellationToken)
                ?? throw new KeyNotFoundException("Employee was not found.");
            if (string.IsNullOrWhiteSpace(email)) throw new InvalidOperationException("The selected employee has no email address.");
            return ("Employee", null, email);
        }
        if (type is "Department")
        {
            if (!Guid.TryParse(recipient.TargetId, out var departmentId)) throw new InvalidOperationException("Select a department for the recipient.");
            var exists = await db.Departments.AsNoTracking().AnyAsync(row => row.PublicId == departmentId && row.CompanyId == CompanyId, cancellationToken);
            if (!exists) throw new KeyNotFoundException("Department was not found.");
            return ("Email", null, "department:" + departmentId);
        }
        if (type is "Designation")
        {
            if (!Guid.TryParse(recipient.TargetId, out var designationId)) throw new InvalidOperationException("Select a designation for the recipient.");
            var exists = await db.Designations.AsNoTracking().AnyAsync(row => row.PublicId == designationId && row.CompanyId == CompanyId, cancellationToken);
            if (!exists) throw new KeyNotFoundException("Designation was not found.");
            return ("Email", null, "designation:" + designationId);
        }
        if (type is "Organization")
        {
            if (!Guid.TryParse(recipient.TargetId, out var organizationId)) throw new InvalidOperationException("Select an organization for the recipient.");
            var exists = await db.Companies.AsNoTracking().AnyAsync(row => row.PublicId == organizationId && !row.IsDeleted, cancellationToken);
            if (!exists) throw new KeyNotFoundException("Organization was not found.");
            return ("Email", null, "organization:" + organizationId);
        }
        throw new InvalidOperationException("Recipient type is not supported.");
    }

    async Task<IReadOnlyList<RecipientDto>> RecipientsAsync(long ruleId, CancellationToken cancellationToken)
    {
        var rows = await db.NotificationRuleRecipients.AsNoTracking().Where(row => row.NotificationRuleId == ruleId).ToListAsync(cancellationToken);
        var result = new List<RecipientDto>();
        foreach (var row in rows)
        {
            if (row.RecipientType == "Manager") result.Add(new RecipientDto("ReportingManager", null, "Reporting Manager"));
            else if (row.RecipientType == "Role" && row.RoleId is long roleId)
            {
                var role = await db.Roles.AsNoTracking().Where(item => item.Id == roleId).Select(item => new { item.PublicId, item.Name }).FirstOrDefaultAsync(cancellationToken);
                result.Add(new RecipientDto("Role", role?.PublicId.ToString(), role?.Name));
            }
            else if (row.RecipientType == "Employee" && string.IsNullOrWhiteSpace(row.Email)) result.Add(new RecipientDto("Self", null, "Employee (self)"));
            else if (row.RecipientType == "Employee")
            {
                var employee = await db.Employees.AsNoTracking().Where(item => item.CompanyId == CompanyId && (item.WorkEmail == row.Email || item.PersonalEmail == row.Email))
                    .Select(item => new { item.PublicId, Name = item.FirstName + " " + item.LastName }).FirstOrDefaultAsync(cancellationToken);
                result.Add(new RecipientDto("Employee", employee?.PublicId.ToString(), employee?.Name ?? row.Email));
            }
            else if (row.Email is not null && row.Email.StartsWith("department:", StringComparison.OrdinalIgnoreCase) && Guid.TryParse(row.Email["department:".Length..], out var departmentId))
            {
                var department = await db.Departments.AsNoTracking().Where(item => item.PublicId == departmentId).Select(item => item.Code + " - " + item.Name).FirstOrDefaultAsync(cancellationToken);
                result.Add(new RecipientDto("Department", departmentId.ToString(), department));
            }
            else if (row.Email is not null && row.Email.StartsWith("designation:", StringComparison.OrdinalIgnoreCase) && Guid.TryParse(row.Email["designation:".Length..], out var designationId))
            {
                var designation = await db.Designations.AsNoTracking().Where(item => item.PublicId == designationId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken);
                result.Add(new RecipientDto("Designation", designationId.ToString(), designation));
            }
            else if (row.Email is not null && row.Email.StartsWith("organization:", StringComparison.OrdinalIgnoreCase) && Guid.TryParse(row.Email["organization:".Length..], out var organizationId))
            {
                var organization = await db.Companies.IgnoreQueryFilters().AsNoTracking().Where(item => item.PublicId == organizationId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken);
                result.Add(new RecipientDto("Organization", organizationId.ToString(), organization));
            }
        }
        return result;
    }

    async Task<EmailTemplate> RequireTemplateAsync(Guid id, CancellationToken cancellationToken) =>
        await db.EmailTemplates.FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken)
        ?? throw new KeyNotFoundException("Email template was not found.");

    async Task<NotificationRule> RequireRuleAsync(Guid id, CancellationToken cancellationToken) =>
        await db.NotificationRules.Include(row => row.EmailTemplate).FirstOrDefaultAsync(row => row.PublicId == id && row.CompanyId == CompanyId, cancellationToken)
        ?? throw new KeyNotFoundException("Notification rule was not found.");

    async Task<string> UniqueCodeAsync(string name, CancellationToken cancellationToken)
    {
        var stem = new string(name.ToUpperInvariant().Where(char.IsLetterOrDigit).Take(40).ToArray());
        if (string.IsNullOrWhiteSpace(stem)) stem = "TEMPLATE";
        var code = stem;
        var suffix = 2;
        while (await db.EmailTemplates.AnyAsync(row => row.CompanyId == CompanyId && row.Code == code, cancellationToken))
            code = stem + suffix++;
        return code.Length <= 60 ? code : code[..60];
    }

    public const string EmailLookSettingKey = "system.email-look";

    static readonly EmailLookDto DefaultEmailLook = new(
        Brand: "AETRAM",
        LogoBase64: null,
        SupportUrl: "mailto:support@aetramtrades.com",
        SupportLabel: "customer support",
        NoteText: "This is an automated message. Please do not reply to this email.",
        SampleBody: "333789\n\nThis verification code is valid for 10 minutes. Please do not share this code with anyone. If you did not request this verification, contact our customer support immediately.",
        FooterTitle: "Stay connected!",
        FacebookUrl: "#",
        InstagramUrl: "#",
        XUrl: "#",
        LinkedInUrl: "#");

    public async Task<EmailLookDto> GetEmailLookAsync(CancellationToken cancellationToken)
    {
        var row = await db.Settings.AsNoTracking()
            .FirstOrDefaultAsync(item => item.CompanyId == CompanyId && item.SettingKey == EmailLookSettingKey && !item.IsDeleted, cancellationToken);
        if (row?.SettingValue is null || string.IsNullOrWhiteSpace(row.SettingValue))
            return DefaultEmailLook;
        try
        {
            return JsonSerializer.Deserialize<EmailLookDto>(row.SettingValue, JsonOptions) ?? DefaultEmailLook;
        }
        catch
        {
            return DefaultEmailLook;
        }
    }

    public async Task<EmailLookDto> SaveEmailLookAsync(SaveEmailLookDto dto, CancellationToken cancellationToken)
    {
        RequireWrite();
        var look = new EmailLookDto(
            Brand: string.IsNullOrWhiteSpace(dto.Brand) ? DefaultEmailLook.Brand : dto.Brand.Trim(),
            LogoBase64: string.IsNullOrWhiteSpace(dto.LogoBase64) ? null : dto.LogoBase64.Trim(),
            SupportUrl: string.IsNullOrWhiteSpace(dto.SupportUrl) ? DefaultEmailLook.SupportUrl : dto.SupportUrl.Trim(),
            SupportLabel: string.IsNullOrWhiteSpace(dto.SupportLabel) ? DefaultEmailLook.SupportLabel : dto.SupportLabel.Trim(),
            NoteText: string.IsNullOrWhiteSpace(dto.NoteText) ? DefaultEmailLook.NoteText : dto.NoteText.Trim(),
            SampleBody: string.IsNullOrWhiteSpace(dto.SampleBody) ? DefaultEmailLook.SampleBody : dto.SampleBody.Trim(),
            FooterTitle: string.IsNullOrWhiteSpace(dto.FooterTitle) ? DefaultEmailLook.FooterTitle : dto.FooterTitle.Trim(),
            FacebookUrl: string.IsNullOrWhiteSpace(dto.FacebookUrl) ? "#" : dto.FacebookUrl.Trim(),
            InstagramUrl: string.IsNullOrWhiteSpace(dto.InstagramUrl) ? "#" : dto.InstagramUrl.Trim(),
            XUrl: string.IsNullOrWhiteSpace(dto.XUrl) ? "#" : dto.XUrl.Trim(),
            LinkedInUrl: string.IsNullOrWhiteSpace(dto.LinkedInUrl) ? "#" : dto.LinkedInUrl.Trim());

        var json = JsonSerializer.Serialize(look, JsonOptions);
        var row = await db.Settings
            .FirstOrDefaultAsync(item => item.CompanyId == CompanyId && item.SettingKey == EmailLookSettingKey && !item.IsDeleted, cancellationToken);
        if (row is null)
        {
            row = new Setting
            {
                CompanyId = CompanyId,
                SettingKey = EmailLookSettingKey,
                SettingValue = json,
                ValueType = "Json",
                Description = "Company email header, details and footer look",
                IsEncrypted = false,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId,
                IsDeleted = false,
                IsActive = true
            };
            db.Settings.Add(row);
        }
        else
        {
            row.SettingValue = json;
            row.ValueType = "Json";
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
            row.IsActive = true;
        }

        await db.SaveChangesAsync(cancellationToken);
        return look;
    }

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    static EmailTemplateDetailDto Map(EmailTemplate row) => new(row.PublicId, row.Code, row.Name, row.Subject, row.BodyHtml, row.IsActive);

    static string TriggerLabel(string code) => Triggers.FirstOrDefault(row => row.Code == code)?.Name ?? code;

    static string? RunAt(string? scheduleJson)
    {
        if (string.IsNullOrWhiteSpace(scheduleJson)) return null;
        try { return JsonDocument.Parse(scheduleJson).RootElement.TryGetProperty("runAt", out var value) ? value.GetString() : null; }
        catch { return null; }
    }

    static string? Detail(AuditLog row)
    {
        var text = row.NewValues ?? row.OldValues;
        if (string.IsNullOrWhiteSpace(text)) return row.EntityKey;
        return text.Length > 180 ? text[..180] + "…" : text;
    }

    void RequireWrite()
    {
        if (!currentUser.IsSystemAdmin && !currentUser.Permissions.Contains(Permissions.Settings.Edit))
            throw new InvalidOperationException("You cannot change system records.");
    }

    static bool? ActiveOf(string? status) =>
        string.IsNullOrWhiteSpace(status) ? null : status.Equals("Active", StringComparison.OrdinalIgnoreCase) ? true : status.Equals("Inactive", StringComparison.OrdinalIgnoreCase) ? false : null;

    static string Required(string? value, string label)
    {
        var text = value?.Trim();
        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException($"{label} is required.");
        return text;
    }
}
