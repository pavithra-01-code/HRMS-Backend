using System.Text.Json;
using Hrms.Entities;
using Hrms.Models.Recruitment;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Services.Implementation.Recruitment;

public sealed partial class AtsService
{
    static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task<IReadOnlyList<AtsOfferLetterTemplateCard>> OfferLetterTemplatesAsync(CancellationToken cancellationToken)
    {
        var companyId = await EnsureOfferLetterTemplatesAsync(cancellationToken);
        return await db.OfferLetterTemplates.AsNoTracking()
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .OrderByDescending(row => row.IsDefault)
            .ThenBy(row => row.Name)
            .Select(row => new AtsOfferLetterTemplateCard(
                row.PublicId, row.Code, row.Name, row.Description, row.LetterType, row.LayoutStyle, row.IsDefault, row.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task<AtsOfferLetterTemplateDetail> OfferLetterTemplateAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = await EnsureOfferLetterTemplatesAsync(cancellationToken);
        var row = await db.OfferLetterTemplates.AsNoTracking()
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == id && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Offer letter template was not found.");
        return MapOfferLetterTemplate(row);
    }

    public async Task<AtsOfferLetterTemplateDetail> SaveOfferLetterTemplateAsync(AtsOfferLetterTemplateSave dto, CancellationToken cancellationToken)
    {
        var companyId = await EnsureOfferLetterTemplatesAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(dto.Code) || string.IsNullOrWhiteSpace(dto.Name))
            throw new InvalidOperationException("Template code and name are required.");

        OfferLetterTemplate row;
        if (dto.TemplateId is Guid publicId)
        {
            row = await db.OfferLetterTemplates
                .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == publicId && !item.IsDeleted, cancellationToken)
                ?? throw new KeyNotFoundException("Offer letter template was not found.");
        }
        else
        {
            var code = dto.Code.Trim().ToUpperInvariant();
            if (await db.OfferLetterTemplates.AnyAsync(item => item.CompanyId == companyId && item.Code == code && !item.IsDeleted, cancellationToken))
                throw new InvalidOperationException("That template code already exists.");
            row = new OfferLetterTemplate
            {
                PublicId = Guid.NewGuid(),
                CompanyId = companyId,
                Code = code,
                CreatedDate = DateTime.UtcNow,
                CreatedBy = currentUser.UserId
            };
            db.OfferLetterTemplates.Add(row);
        }

        row.Code = dto.Code.Trim().ToUpperInvariant();
        row.Name = dto.Name.Trim();
        row.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        row.LetterType = string.IsNullOrWhiteSpace(dto.LetterType) ? "Internship" : dto.LetterType.Trim();
        row.LayoutStyle = string.IsNullOrWhiteSpace(dto.LayoutStyle) ? "Classic" : dto.LayoutStyle.Trim();
        row.IsActive = dto.IsActive;
        row.TemplateJson = SerializeOfferLetterContent(dto);
        row.ModifiedDate = DateTime.UtcNow;
        row.ModifiedBy = currentUser.UserId;

        if (dto.IsDefault)
        {
            var siblings = await db.OfferLetterTemplates
                .Where(item => item.CompanyId == companyId && !item.IsDeleted)
                .ToListAsync(cancellationToken);
            foreach (var sibling in siblings)
                sibling.IsDefault = sibling.PublicId == row.PublicId || (dto.TemplateId is null && ReferenceEquals(sibling, row));
            row.IsDefault = true;
        }

        await db.SaveChangesAsync(cancellationToken);
        await AuditAsync(companyId, "OfferLetterTemplate", row.PublicId, dto.TemplateId is null ? "Created" : "Updated", null, row.Code, cancellationToken);
        return MapOfferLetterTemplate(row);
    }

    public async Task<IReadOnlyList<AtsOfferLetterTemplateCard>> SetDefaultOfferLetterTemplateAsync(Guid id, CancellationToken cancellationToken)
    {
        var companyId = await EnsureOfferLetterTemplatesAsync(cancellationToken);
        var target = await db.OfferLetterTemplates
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == id && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Offer letter template was not found.");
        if (!target.IsActive)
            throw new InvalidOperationException("Activate the template before setting it as default.");

        var rows = await db.OfferLetterTemplates.Where(item => item.CompanyId == companyId && !item.IsDeleted).ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            row.IsDefault = row.Id == target.Id;
            row.ModifiedDate = DateTime.UtcNow;
            row.ModifiedBy = currentUser.UserId;
        }
        await db.SaveChangesAsync(cancellationToken);
        return await OfferLetterTemplatesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AtsOfferLetterTemplateCard>> SetOfferLetterTemplateActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var companyId = await EnsureOfferLetterTemplatesAsync(cancellationToken);
        var target = await db.OfferLetterTemplates
            .FirstOrDefaultAsync(item => item.CompanyId == companyId && item.PublicId == id && !item.IsDeleted, cancellationToken)
            ?? throw new KeyNotFoundException("Offer letter template was not found.");
        if (!isActive && target.IsDefault)
            throw new InvalidOperationException("Set another template as default before deactivating this one.");
        target.IsActive = isActive;
        target.ModifiedDate = DateTime.UtcNow;
        target.ModifiedBy = currentUser.UserId;
        await db.SaveChangesAsync(cancellationToken);
        return await OfferLetterTemplatesAsync(cancellationToken);
    }

    public async Task<byte[]> PreviewOfferLetterTemplatePdfAsync(Guid id, CancellationToken cancellationToken)
    {
        var detail = await OfferLetterTemplateAsync(id, cancellationToken);
        var sample = SampleMergeValues(detail);
        return OfferLetterPdf.Build(ToPdfModel(detail, sample));
    }

    async Task<(byte[] Pdf, string FileName)?> BuildReleasedOfferLetterPdfAsync(
        OfferLetter offer,
        Candidate candidate,
        string jobTitle,
        CancellationToken cancellationToken)
    {
        var companyId = await EnsureOfferLetterTemplatesAsync(cancellationToken);
        var row = await db.OfferLetterTemplates.AsNoTracking()
            .Where(item => item.CompanyId == companyId && !item.IsDeleted && item.IsActive)
            .OrderByDescending(item => item.IsDefault)
            .ThenBy(item => item.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (row is null) return null;

        var detail = MapOfferLetterTemplate(row);
        var values = MergeValuesForOffer(detail, offer, candidate, jobTitle);
        var pdf = OfferLetterPdf.Build(ToPdfModel(detail, values));
        var safeName = string.Join("_", (Name(candidate) is { Length: > 0 } n ? n : "Candidate")
            .Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
        return (pdf, $"Offer_Letter_{safeName}.pdf");
    }

    static Dictionary<string, string> MergeValuesForOffer(
        AtsOfferLetterTemplateDetail detail,
        OfferLetter offer,
        Candidate candidate,
        string jobTitle)
    {
        var start = offer.JoinDate ?? offer.OfferDate;
        var end = start.AddDays(89);
        var stipend = offer.OfferedSalary > 0
            ? $"₹{offer.OfferedSalary:N0} per month"
            : "As discussed";
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["CandidateName"] = Name(candidate),
            ["Position"] = string.IsNullOrWhiteSpace(jobTitle) || jobTitle == "the role" ? "Intern" : jobTitle,
            ["StartDate"] = start.ToString("dd-MMM-yyyy"),
            ["EndDate"] = end.ToString("dd-MMM-yyyy"),
            ["DurationDays"] = "90",
            ["WorkingHours"] = detail.WorkingHours,
            ["StipendOrCtc"] = stipend,
            ["ReportingManager"] = "Reporting Manager",
            ["OfficeAddress"] = detail.OfficeAddress,
            ["Brand"] = detail.Brand,
            ["OfferDate"] = offer.OfferDate.ToString("dd-MMM-yyyy"),
            ["Place"] = detail.Place,
            ["HrName"] = detail.HrName,
            ["HrTitle"] = detail.HrTitle,
        };
    }

    async Task<long> EnsureOfferLetterTemplatesAsync(CancellationToken cancellationToken)
    {
        var companyId = RequireCompany();
        var existing = await db.OfferLetterTemplates
            .Where(row => row.CompanyId == companyId && !row.IsDeleted)
            .ToListAsync(cancellationToken);
        if (existing.Count == 0)
        {
            db.OfferLetterTemplates.Add(DefaultInternshipTemplate(companyId));
            await db.SaveChangesAsync(cancellationToken);
            return companyId;
        }

        var upgraded = false;
        foreach (var row in existing)
        {
            var content = ParseContent(row.TemplateJson);
            if (!string.IsNullOrWhiteSpace(content.Gstin) && (content.TermFields?.Count ?? 0) > 0)
                continue;
            var defaults = DefaultSaveDto();
            var merged = defaults with
            {
                TemplateId = row.PublicId,
                Code = row.Code,
                Name = row.Name,
                Description = row.Description ?? defaults.Description,
                LetterType = row.LetterType,
                LayoutStyle = row.LayoutStyle,
                IsDefault = row.IsDefault,
                IsActive = row.IsActive,
                ConfidentialLabel = string.IsNullOrWhiteSpace(content.ConfidentialLabel) ? defaults.ConfidentialLabel : content.ConfidentialLabel,
                DocumentTitle = string.IsNullOrWhiteSpace(content.DocumentTitle) ? defaults.DocumentTitle : content.DocumentTitle,
                Brand = string.IsNullOrWhiteSpace(content.Brand) ? defaults.Brand : content.Brand,
                Place = string.IsNullOrWhiteSpace(content.Place) ? defaults.Place : content.Place,
                OfficeAddress = string.IsNullOrWhiteSpace(content.OfficeAddress) ? defaults.OfficeAddress : content.OfficeAddress,
                WorkingHours = string.IsNullOrWhiteSpace(content.WorkingHours) ? defaults.WorkingHours : content.WorkingHours,
                IntroHtml = string.IsNullOrWhiteSpace(content.IntroHtml) ? defaults.IntroHtml : content.IntroHtml,
                Bullets = content.Bullets.Count > 0 ? content.Bullets : defaults.Bullets,
                BodyHtml = string.IsNullOrWhiteSpace(content.BodyHtml) ? defaults.BodyHtml : content.BodyHtml,
                ClosingHtml = string.IsNullOrWhiteSpace(content.ClosingHtml) ? defaults.ClosingHtml : content.ClosingHtml,
                HrName = string.IsNullOrWhiteSpace(content.HrName) ? defaults.HrName : content.HrName,
                HrTitle = string.IsNullOrWhiteSpace(content.HrTitle) ? defaults.HrTitle : content.HrTitle,
                ShowCandidateSignBlock = content.ShowCandidateSignBlock,
                CandidateSignLabel = string.IsNullOrWhiteSpace(content.CandidateSignLabel) ? defaults.CandidateSignLabel : content.CandidateSignLabel,
                LogoBase64 = content.LogoBase64 ?? defaults.LogoBase64,
                Gstin = string.IsNullOrWhiteSpace(content.Gstin) ? defaults.Gstin : content.Gstin,
                Cin = string.IsNullOrWhiteSpace(content.Cin) ? defaults.Cin : content.Cin,
                Email = string.IsNullOrWhiteSpace(content.Email) ? defaults.Email : content.Email,
                Phone = string.IsNullOrWhiteSpace(content.Phone) ? defaults.Phone : content.Phone,
                Website = string.IsNullOrWhiteSpace(content.Website) ? defaults.Website : content.Website,
                FooterAddress = string.IsNullOrWhiteSpace(content.FooterAddress) ? defaults.FooterAddress : content.FooterAddress,
                Sections = content.Sections,
                TermFields = (content.TermFields?.Count ?? 0) > 0 ? content.TermFields : defaults.TermFields
            };
            row.TemplateJson = SerializeOfferLetterContent(merged);
            row.ModifiedDate = DateTime.UtcNow;
            upgraded = true;
        }
        if (upgraded)
            await db.SaveChangesAsync(cancellationToken);
        return companyId;
    }

    OfferLetterTemplate DefaultInternshipTemplate(long companyId)
    {
        var dto = DefaultSaveDto();
        return new OfferLetterTemplate
        {
            PublicId = Guid.NewGuid(),
            CompanyId = companyId,
            Code = dto.Code,
            Name = dto.Name,
            Description = dto.Description,
            LetterType = dto.LetterType,
            LayoutStyle = dto.LayoutStyle,
            TemplateJson = SerializeOfferLetterContent(dto),
            IsDefault = true,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = currentUser.UserId
        };
    }

    static AtsOfferLetterTemplateSave DefaultSaveDto() =>
        new(
            null,
            "AETRAM_INTERNSHIP",
            "Aetram Internship Offer Letter",
            "Default company internship offer letter based on Aetram Infotech format.",
            "Internship",
            "Classic",
            true,
            true,
            "Strictly Private & Confidential",
            "Offer of Internship",
            "Aetram Infotech Private Limited",
            "Chennai",
            "Awfis Aristo, Ground Floor, Banquet B, MF-7A (8), CIPET Hostel Road, TVK Industrial Estate, Guindy, Chennai, Tamil Nadu - 600032",
            "Monday–Friday, 10:00 AM to 7:40 PM (* Shifts may vary based on business requirements)",
            "Welcome Onboard!!!\n\nWe are pleased to offer you the position of {{Position}} at {{Brand}} for the duration of ({{StartDate}}) to ({{EndDate}}). We were highly impressed with your qualification and your performance during the interview and we believe that your skills and enthusiasm will be a valuable addition to our team.",
            [
                "Position: {{Position}}",
                "Duration: {{StartDate}} to {{EndDate}} ({{DurationDays}} Days)",
                "Working Hours: {{WorkingHours}}",
                "Stipend: {{StipendOrCtc}}"
            ],
            "You will be reporting to {{ReportingManager}} with an office located in {{OfficeAddress}}.\n\nThe internship will be reviewed after three months. Based on performance evaluation, you may be offered a full-time employment. If performance does not meet the Company’s expectations, the internship may be concluded at the end of the contract period. Please sign and return this letter to HR, as a token of your acceptance.",
            "Best Wishes and looking forward to having you onboard the Aetram’s team. We are sure that you will find your employment with both exciting and challenging.\n\nIN WITNESS WHEREOF, the parties have duly executed and delivered this Agreement as of the date(s) written above.",
            "Ms Purnima Barkur",
            "Head HR - India",
            true,
            "Intern",
            null,
            "33AADCA1234A1Z5",
            "U72900TN2015PTC123456",
            "info@aetraminfotech.com",
            "044-4794 5620",
            "www.aetraminfotech.com",
            "Awfis Aristo, Ground Floor, Banquet B, MF-7A (8), CIPET Hostel Road, TVK Industrial Estate, Guindy, Chennai, Tamil Nadu - 600032",
            DefaultSections(),
            DefaultTermFields());

    static AtsOfferLetterSections DefaultSections() => new(true, true, true, true, true, true);

    static IReadOnlyList<AtsOfferLetterTermField> DefaultTermFields() =>
    [
        new("Position", "Position", true, "{{Position}}"),
        new("Duration", "Duration", true, "{{StartDate}} to {{EndDate}} ({{DurationDays}} Days)"),
        new("WorkingHours", "Working Hours", true, "{{WorkingHours}}"),
        new("StipendOrCtc", "Stipend", true, "{{StipendOrCtc}}"),
        new("ReportingManager", "Reporting Manager", false, "{{ReportingManager}}")
    ];

    static string SerializeOfferLetterContent(AtsOfferLetterTemplateSave dto) =>
        JsonSerializer.Serialize(new OfferLetterContent(
            dto.ConfidentialLabel,
            dto.DocumentTitle,
            dto.Brand,
            dto.Place,
            dto.OfficeAddress,
            dto.WorkingHours,
            dto.IntroHtml,
            (dto.Bullets ?? []).Where(row => !string.IsNullOrWhiteSpace(row)).Select(row => row.Trim()).ToList(),
            dto.BodyHtml,
            dto.ClosingHtml,
            dto.HrName,
            dto.HrTitle,
            dto.ShowCandidateSignBlock,
            string.IsNullOrWhiteSpace(dto.CandidateSignLabel) ? "Candidate" : dto.CandidateSignLabel.Trim(),
            string.IsNullOrWhiteSpace(dto.LogoBase64) ? null : dto.LogoBase64.Trim(),
            dto.Gstin?.Trim() ?? "",
            dto.Cin?.Trim() ?? "",
            dto.Email?.Trim() ?? "",
            dto.Phone?.Trim() ?? "",
            dto.Website?.Trim() ?? "",
            string.IsNullOrWhiteSpace(dto.FooterAddress) ? dto.OfficeAddress : dto.FooterAddress.Trim(),
            dto.Sections ?? DefaultSections(),
            NormalizeTermFields(dto.TermFields)), JsonOptions);

    static IReadOnlyList<AtsOfferLetterTermField> NormalizeTermFields(IReadOnlyList<AtsOfferLetterTermField>? fields)
    {
        if (fields is null || fields.Count == 0) return DefaultTermFields();
        return fields
            .Where(row => !string.IsNullOrWhiteSpace(row.Key) && !string.IsNullOrWhiteSpace(row.Label))
            .Select(row => new AtsOfferLetterTermField(
                row.Key.Trim(),
                row.Label.Trim(),
                row.Enabled,
                string.IsNullOrWhiteSpace(row.ValueTemplate) ? "{{" + row.Key.Trim() + "}}" : row.ValueTemplate.Trim()))
            .ToList();
    }

    static AtsOfferLetterTemplateDetail MapOfferLetterTemplate(OfferLetterTemplate row)
    {
        var content = ParseContent(row.TemplateJson);
        return new AtsOfferLetterTemplateDetail(
            row.PublicId,
            row.Code,
            row.Name,
            row.Description,
            row.LetterType,
            row.LayoutStyle,
            row.IsDefault,
            row.IsActive,
            content.ConfidentialLabel,
            content.DocumentTitle,
            content.Brand,
            content.Place,
            content.OfficeAddress,
            content.WorkingHours,
            content.IntroHtml,
            content.Bullets,
            content.BodyHtml,
            content.ClosingHtml,
            content.HrName,
            content.HrTitle,
            content.ShowCandidateSignBlock,
            content.CandidateSignLabel,
            content.LogoBase64,
            content.Gstin,
            content.Cin,
            content.Email,
            content.Phone,
            content.Website,
            content.FooterAddress,
            content.Sections,
            content.TermFields);
    }

    static OfferLetterContent ParseContent(string json)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<OfferLetterContent>(json, JsonOptions);
            if (parsed is not null)
            {
                return parsed with
                {
                    Bullets = parsed.Bullets ?? [],
                    Sections = parsed.Sections ?? DefaultSections(),
                    TermFields = parsed.TermFields is { Count: > 0 } ? parsed.TermFields : DefaultTermFields(),
                    Gstin = parsed.Gstin ?? "",
                    Cin = parsed.Cin ?? "",
                    Email = parsed.Email ?? "",
                    Phone = parsed.Phone ?? "",
                    Website = parsed.Website ?? "",
                    FooterAddress = parsed.FooterAddress ?? parsed.OfficeAddress ?? ""
                };
            }
        }
        catch
        {
            // fall through to defaults
        }
        var defaults = DefaultSaveDto();
        return new OfferLetterContent(
            defaults.ConfidentialLabel!,
            defaults.DocumentTitle!,
            defaults.Brand!,
            defaults.Place!,
            defaults.OfficeAddress!,
            defaults.WorkingHours!,
            defaults.IntroHtml!,
            defaults.Bullets!.ToList(),
            defaults.BodyHtml!,
            defaults.ClosingHtml!,
            defaults.HrName!,
            defaults.HrTitle!,
            true,
            "Intern",
            null,
            defaults.Gstin!,
            defaults.Cin!,
            defaults.Email!,
            defaults.Phone!,
            defaults.Website!,
            defaults.FooterAddress!,
            DefaultSections(),
            DefaultTermFields());
    }

    static Dictionary<string, string> SampleMergeValues(AtsOfferLetterTemplateDetail detail) => new(StringComparer.OrdinalIgnoreCase)
    {
        ["CandidateName"] = "Mr V Ramakrishnan",
        ["Position"] = "Intern – Developer",
        ["StartDate"] = "04-Nov-2026",
        ["EndDate"] = "03-Feb-2027",
        ["DurationDays"] = "90",
        ["WorkingHours"] = detail.WorkingHours,
        ["StipendOrCtc"] = "₹6000 per month",
        ["ReportingManager"] = "Mr. Anand Mariarathinam – Team Lead",
        ["OfficeAddress"] = detail.OfficeAddress,
        ["Brand"] = detail.Brand,
        ["OfferDate"] = "17-Nov-2026",
        ["Place"] = detail.Place,
        ["HrName"] = detail.HrName,
        ["HrTitle"] = detail.HrTitle,
    };

    static OfferLetterPdfModel ToPdfModel(AtsOfferLetterTemplateDetail detail, IReadOnlyDictionary<string, string> values)
    {
        var sections = detail.Sections ?? DefaultSections();
        var termLines = (detail.TermFields ?? DefaultTermFields())
            .Where(row => row.Enabled)
            .Select(row => $"{row.Label}: {ApplyMerge(row.ValueTemplate, values)}")
            .ToList();
        if (termLines.Count == 0 && sections.ShowBullets)
            termLines = detail.Bullets.Select(row => ApplyMerge(row, values)).ToList();

        return new OfferLetterPdfModel(
            ApplyMerge(detail.ConfidentialLabel, values),
            ApplyMerge(detail.DocumentTitle, values),
            ApplyMerge(detail.Brand, values),
            ApplyMerge(detail.Place, values),
            values.TryGetValue("OfferDate", out var offerDate) ? offerDate : DateTime.UtcNow.ToString("dd-MMM-yyyy"),
            values.TryGetValue("CandidateName", out var candidate) ? candidate : "Candidate",
            ApplyMerge(detail.IntroHtml, values),
            termLines,
            ApplyMerge(detail.BodyHtml, values),
            ApplyMerge(detail.ClosingHtml, values),
            ApplyMerge(detail.HrName, values),
            ApplyMerge(detail.HrTitle, values),
            sections.ShowCandidateSign && detail.ShowCandidateSignBlock,
            detail.CandidateSignLabel,
            detail.LogoBase64,
            detail.Gstin,
            detail.Cin,
            detail.Email,
            detail.Phone,
            detail.Website,
            string.IsNullOrWhiteSpace(detail.FooterAddress) ? detail.OfficeAddress : detail.FooterAddress,
            sections.ShowConfidential,
            sections.ShowBullets,
            sections.ShowTerms,
            sections.ShowHrSign,
            sections.ShowFooterBar);
    }

    static string ApplyMerge(string template, IReadOnlyDictionary<string, string> values)
    {
        var result = template ?? "";
        foreach (var pair in values)
            result = result.Replace("{{" + pair.Key + "}}", pair.Value, StringComparison.OrdinalIgnoreCase);
        return result;
    }

    sealed record OfferLetterContent(
        string ConfidentialLabel,
        string DocumentTitle,
        string Brand,
        string Place,
        string OfficeAddress,
        string WorkingHours,
        string IntroHtml,
        IReadOnlyList<string> Bullets,
        string BodyHtml,
        string ClosingHtml,
        string HrName,
        string HrTitle,
        bool ShowCandidateSignBlock,
        string CandidateSignLabel,
        string? LogoBase64 = null,
        string Gstin = "",
        string Cin = "",
        string Email = "",
        string Phone = "",
        string Website = "",
        string FooterAddress = "",
        AtsOfferLetterSections? Sections = null,
        IReadOnlyList<AtsOfferLetterTermField>? TermFields = null);
}
