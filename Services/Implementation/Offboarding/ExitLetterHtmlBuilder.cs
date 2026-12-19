namespace Hrms.Services.Implementation.Offboarding;

/// <summary>
/// Shared default HTML layout for relieving / experience letters (Phase 5B).
/// <see cref="HrDocumentTemplate"/> has no seeded usable content yet — this is the safe default.
/// </summary>
public static class ExitLetterHtmlBuilder
{
    public static string Build(
        string documentType,
        string caseNumber,
        string employeeName,
        string employeeCode,
        string companyName,
        string? designation,
        string? department,
        string joiningDate,
        string lastWorkingDate,
        string separationType,
        string issuedDate,
        string? signatoryName = null,
        string? signatoryDesignation = null)
    {
        var type = ExitLetterGenerationRules.NormalizeDocumentType(documentType);
        var title = ExitLetterGenerationRules.DocumentTitle(type);
        var name = Escape(employeeName);
        var code = Escape(employeeCode);
        var company = Escape(string.IsNullOrWhiteSpace(companyName) ? "the organisation" : companyName);
        var doj = Escape(joiningDate);
        var lwd = Escape(lastWorkingDate);
        var separation = Escape(separationType);
        var desigHtml = string.IsNullOrWhiteSpace(designation) ? "" : $" as <strong>{Escape(designation)}</strong>";
        var deptHtml = string.IsNullOrWhiteSpace(department) ? "" : $" in the <strong>{Escape(department)}</strong> department";

        var body = type == ExitLetterGenerationRules.ExperienceLetter
            ? $"""
               <p>This is to certify that <strong>{name}</strong> (Employee Code: {code})
               was employed with <strong>{company}</strong>{desigHtml}{deptHtml}
               from <strong>{doj}</strong> to <strong>{lwd}</strong>.</p>
               <p>During the tenure, the employee performed assigned responsibilities diligently. We wish them success in future endeavours.</p>
               """
            : $"""
               <p>This is to certify that <strong>{name}</strong> (Employee Code: {code})
               has been relieved from the services of <strong>{company}</strong>
               with effect from <strong>{lwd}</strong>.</p>
               <p>Separation type: <strong>{separation}</strong>. All exit formalities applicable as of the date of this letter have been initiated.</p>
               <p>We thank the employee for their contribution and wish them the best.</p>
               """;

        var signName = string.IsNullOrWhiteSpace(signatoryName) ? "Human Resources" : Escape(signatoryName);
        var signRole = string.IsNullOrWhiteSpace(signatoryDesignation)
            ? ""
            : $"<p>{Escape(signatoryDesignation)}</p>";

        return $$"""
                <!DOCTYPE html>
                <html><head><meta charset="utf-8"/><title>{{Escape(title)}}</title>
                <style>
                  body { font-family: Georgia, 'Times New Roman', serif; color: #1a1a1a; max-width: 720px; margin: 40px auto; line-height: 1.55; }
                  h1 { font-size: 22px; letter-spacing: 0.04em; text-align: center; text-transform: uppercase; }
                  .meta { color: #555; font-size: 13px; margin-bottom: 28px; }
                  .sign { margin-top: 48px; }
                </style></head>
                <body>
                  <h1>{{Escape(title)}}</h1>
                  <p class="meta">Case {{Escape(caseNumber)}} · Issued {{Escape(issuedDate)}}</p>
                  {{body}}
                  <div class="sign">
                    <p>For {{company}}</p>
                    <p><strong>{{signName}}</strong></p>
                    {{signRole}}
                  </div>
                </body></html>
                """;
    }

    public static string Escape(string? value) =>
        System.Net.WebUtility.HtmlEncode(value ?? "");
}
