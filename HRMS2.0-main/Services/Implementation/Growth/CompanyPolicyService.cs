using Hrms.DBContext;
using Hrms.Models.Growth;
using Hrms.Services.Interface;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Growth;

public sealed class CompanyPolicyService(HrmsDbContext db, ICurrentUserService currentUser) : ICompanyPolicyService
{
    long CompanyId => currentUser.CompanyId ?? throw new InvalidOperationException("Company context is missing.");

    public async Task<CompanyPolicyDto> GetHandbookAsync(CancellationToken cancellationToken)
    {
        var companyId = CompanyId;
        var companyName = await db.Companies.AsNoTracking().Where(row => row.Id == companyId).Select(row => row.Name).FirstOrDefaultAsync(cancellationToken);
        var template = await db.CandidateOnboardingTemplates.AsNoTracking()
            .Where(row => row.CompanyId == companyId && row.IsActive)
            .OrderByDescending(row => row.IsDefault).ThenBy(row => row.Name)
            .Select(row => new { row.Id, row.Name, row.IsDefault })
            .FirstOrDefaultAsync(cancellationToken);
        if (template is null) return new CompanyPolicyDto(null, companyName, false, []);

        var links = await db.CandidateOnboardingTemplatePolicies.AsNoTracking()
            .Where(row => row.CandidateOnboardingTemplateId == template.Id)
            .OrderBy(row => row.SortOrder)
            .Select(row => row.CandidateOnboardingPolicyId)
            .ToListAsync(cancellationToken);
        var policies = await db.CandidateOnboardingPolicies.AsNoTracking()
            .Where(row => links.Contains(row.Id) && row.IsActive)
            .ToListAsync(cancellationToken);
        var order = links.Select((id, index) => (id, index)).ToDictionary(row => row.id, row => row.index);
        var sections = policies
            .OrderBy(row => order.GetValueOrDefault(row.Id))
            .Select(row => new PolicySectionDto(row.PublicId, row.Title, row.Category, row.PolicyVersion, row.EffectiveDate, row.IsMandatory, row.ContentHtml))
            .ToList();
        return new CompanyPolicyDto(template.Name, companyName, template.IsDefault, sections);
    }
}
