using Hrms.Models.Common;
using Hrms.Models.System;

namespace Hrms.Services.Interface;

public interface ISystemMasterService
{
    Task<SystemLookupsDto> GetLookupsAsync(CancellationToken cancellationToken);
    Task<PagedResult<EmailTemplateRowDto>> SearchTemplatesAsync(SystemListFilter request, CancellationToken cancellationToken);
    Task<EmailTemplateDetailDto> GetTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<EmailTemplateDetailDto> SaveTemplateAsync(Guid? id, SaveEmailTemplateDto dto, CancellationToken cancellationToken);
    Task DeleteTemplateAsync(Guid id, CancellationToken cancellationToken);
    Task<EmailLookDto> GetEmailLookAsync(CancellationToken cancellationToken);
    Task<EmailLookDto> SaveEmailLookAsync(SaveEmailLookDto dto, CancellationToken cancellationToken);
    Task<PagedResult<NotificationRuleRowDto>> SearchRulesAsync(SystemListFilter request, CancellationToken cancellationToken);
    Task<NotificationRuleDetailDto> GetRuleAsync(Guid id, CancellationToken cancellationToken);
    Task<NotificationRuleDetailDto> SaveRuleAsync(Guid? id, SaveNotificationRuleDto dto, CancellationToken cancellationToken);
    Task DeleteRuleAsync(Guid id, CancellationToken cancellationToken);
    Task<string> SendTestEmailAsync(TestEmailDto dto, CancellationToken cancellationToken);
    Task<string> SendRuleNowAsync(Guid id, CancellationToken cancellationToken);
    Task<PagedResult<AuditLogRowDto>> SearchAuditAsync(SystemListFilter request, CancellationToken cancellationToken);
}
