using System.Text.Json;
using Hrms.DBContext;
using Hrms.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

/// <summary>Seeds referral application configuration into the existing ATS config table.</summary>
public static class ReferralApplicationCatalog
{
    static readonly (string Category, string Code, string Name, string Payload, int Order)[] Seeds =
    [
        ("Source", ReferralApplicationRules.InternalReferralSourceCode, ReferralApplicationRules.InternalReferralSourceName, """{"requiresReferral":true}""", 5),
        ("ReferralInvitation", "EXPIRY", "Referral invitation expiry", """{"days":14}""", 1),
        ("CareerTerms", "TERMS", "Applicant terms", """{"version":"1","text":"By submitting this application you confirm the information is accurate and agree to the applicant privacy notice used for this hiring process."}""", 1),
        ("ApplicationQuestion", "WORK_AUTH", "Are you authorized to work in the country where this role is based?", """{"type":"yesno","required":true,"help":"Answer yes or no."}""", 1),
        ("ApplicationQuestion", "RELATIVE", "Do you have any relatives currently working in this organization?", """{"type":"yesno","required":true,"help":""}""", 2),
        ("ApplicationQuestion", "PREVIOUS_EMPLOYMENT", "Have you previously worked for this organization?", """{"type":"yesno","required":true,"help":""}""", 3),
        ("VoluntaryDisclosure", "GENDER", "Gender", """{"type":"select","required":false,"help":"Optional. You may choose Prefer not to say.","options":["Female","Male","Non-binary","Prefer not to say"]}""", 1),
        ("VoluntaryDisclosure", "DISABILITY", "Do you identify as a person with a disability?", """{"type":"select","required":false,"help":"Optional. This answer is not shown to the referring employee.","options":["Yes","No","Prefer not to say"]}""", 2)
    ];

    public static async Task EnsureAsync(HrmsDbContext db, long companyId, long? userId, CancellationToken cancellationToken)
    {
        var existing = await db.AtsConfigItems.IgnoreQueryFilters()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .Select(row => new { row.Category, row.Code })
            .ToListAsync(cancellationToken);
        var added = false;
        foreach (var seed in Seeds)
        {
            if (existing.Any(row => row.Category == seed.Category && row.Code == seed.Code)) continue;
            db.AtsConfigItems.Add(new AtsConfigItem
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Category = seed.Category,
                Code = seed.Code,
                Name = seed.Name,
                PayloadJson = seed.Payload,
                IsActive = true,
                SortOrder = seed.Order,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = userId
            });
            added = true;
        }
        if (added) await db.SaveChangesAsync(cancellationToken);
    }

    public static int ExpiryDays(IEnumerable<AtsConfigItem> rows)
    {
        var row = rows.FirstOrDefault(item => item.Category == "ReferralInvitation" && item.Code == "EXPIRY" && item.IsActive);
        if (row is null || string.IsNullOrWhiteSpace(row.PayloadJson)) return 14;
        try
        {
            using var json = JsonDocument.Parse(row.PayloadJson);
            if (json.RootElement.TryGetProperty("days", out var days) && days.TryGetInt32(out var value))
                return Math.Clamp(value, 1, 90);
        }
        catch (JsonException)
        {
            return 14;
        }
        return 14;
    }
}
