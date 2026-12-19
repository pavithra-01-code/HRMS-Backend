#nullable enable
using System.Globalization;
using System.Text.RegularExpressions;
using Hrms.Models.Recruitment;

namespace Hrms.Services.Implementation.Recruitment;

public sealed record ResumePersonalInfo(
    string? FullName,
    string? FirstName,
    string? LastName,
    string? Email,
    string? CountryCode,
    string? Phone,
    string? DateOfBirth,
    string? Gender,
    string? AddressLine1,
    string? City,
    string? State,
    string? Country,
    string? PostalCode);

public sealed record ResumeExtractionResult(
    ResumePersonalInfo Personal,
    List<ReferralWorkItem> Work,
    List<ReferralEducationItem> Education,
    List<string> Skills,
    List<ReferralLanguageItem> Languages,
    List<string> Certifications,
    ResumeExtractionSummary Summary);

/// <summary>Structured parser and non-destructive autofill mapper for resume text.</summary>
public static partial class ResumeStructuredParser
{
    public const string ParserVersion = "aetram-resume-parser-1.0";

    static readonly string[] SectionWorkHeaders =
        ["work experience", "professional experience", "employment history", "experience", "career history"];
    static readonly string[] SectionEducationHeaders =
        ["education", "academic background", "qualifications", "academic qualifications"];
    static readonly string[] SectionSkillsHeaders =
        ["skills", "core skills", "technical skills", "core competencies", "key skills", "skills & technologies", "technologies"];
    static readonly string[] SectionLanguageHeaders =
        ["languages", "languages known", "language proficiency"];
    static readonly string[] SectionCertHeaders =
        ["certifications", "certificates", "licenses & certifications", "licenses"];
    static readonly string[] SectionOtherHeaders =
        ["summary", "professional summary", "profile", "objective", "projects", "project experience", "project details", "achievements", "key achievements", "awards", "interests", "references", "declaration"];

    static readonly char[] BulletChars = ['-', '•', '*', '●', '▪', '◦', '○', '■', '►'];

    static readonly string[] DateSeparators = [" — ", " – ", " - ", " | ", " · ", ", "];

    static readonly string[] KnownLanguages =
        ["English", "Tamil", "Hindi", "Telugu", "Kannada", "Malayalam", "French", "German", "Spanish", "Arabic", "Mandarin", "Japanese", "Marathi", "Bengali", "Gujarati", "Punjabi", "Urdu"];

    static readonly string[] KnownCountries =
        ["India", "United Arab Emirates", "UAE", "United States", "USA", "United Kingdom", "UK", "Singapore", "Canada", "Australia", "Mauritius", "Sri Lanka", "Germany"];

    public static ResumeExtractionResult Parse(string? rawText)
    {
        var now = DateTime.UtcNow;
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return EmptyFailed(now, "We couldn't automatically extract your resume details. You can continue by entering your information manually.");
        }

        var lines = rawText
            .Replace("\r\n", "\n")
            .Replace('\r', '\n')
            .Split('\n')
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .ToList();

        if (lines.Count == 0)
        {
            return EmptyFailed(now, "We couldn't automatically extract your resume details. You can continue by entering your information manually.");
        }

        var sections = SplitSections(lines);
        var headerLines = sections.TryGetValue("header", out var hdr) ? hdr : lines.Take(10).ToList();

        var personal = ExtractPersonal(rawText, headerLines);
        var work = sections.TryGetValue("work", out var workLines) ? ExtractWork(workLines) : [];
        var education = sections.TryGetValue("education", out var eduLines) ? ExtractEducation(eduLines) : [];
        var skills = sections.TryGetValue("skills", out var skillLines) ? ExtractDelimitedList(skillLines, 40) : [];
        var languages = sections.TryGetValue("languages", out var langLines) ? ExtractLanguages(langLines) : [];
        var certifications = sections.TryGetValue("certifications", out var certLines) ? ExtractCertifications(certLines) : [];

        var personalCount = CountPersonalFields(personal);
        var extractedSections = new List<string>();
        if (personalCount > 0) extractedSections.Add("personal");
        if (work.Count > 0) extractedSections.Add("work");
        if (education.Count > 0) extractedSections.Add("education");
        if (skills.Count > 0) extractedSections.Add("skills");
        if (languages.Count > 0) extractedSections.Add("languages");
        if (certifications.Count > 0) extractedSections.Add("certifications");

        var status = extractedSections.Count == 0
            ? "Failed"
            : extractedSections.Count >= 2 || personalCount >= 2
                ? "Succeeded"
                : "Partial";

        var message = status == "Failed"
            ? "We couldn't automatically extract your resume details. You can continue by entering your information manually."
            : "We have extracted the relevant details from your resume and filled the application form.";

        var summary = new ResumeExtractionSummary
        {
            Status = status,
            Message = message,
            ExtractedAt = now,
            ParserVersion = ParserVersion,
            PersonalFieldsCount = personalCount,
            WorkCount = work.Count,
            EducationCount = education.Count,
            SkillsCount = skills.Count,
            LanguagesCount = languages.Count,
            CertificationsCount = certifications.Count,
            ExtractedSections = extractedSections
        };

        return new ResumeExtractionResult(personal, work, education, skills, languages, certifications, summary);
    }

    /// <summary>Merges extracted data into the candidate's form without overwriting existing manually entered values.</summary>
    public static List<string> ApplyToForm(ReferralApplicationForm form, ResumeExtractionResult extracted)
    {
        var filled = new HashSet<string>(form.AutoFilledFields ?? [], StringComparer.OrdinalIgnoreCase);
        var p = extracted.Personal;

        void Fill(string field, string? value, Func<string?> getter, Action<string?> setter)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (!string.IsNullOrWhiteSpace(getter())) return;
            setter(value.Trim());
            filled.Add(field);
        }

        Fill("givenName", p.FirstName, () => form.GivenName, v => form.GivenName = v);
        Fill("familyName", p.LastName, () => form.FamilyName, v => form.FamilyName = v);
        Fill("countryCode", p.CountryCode, () => form.CountryCode, v => form.CountryCode = v);
        Fill("phone", p.Phone, () => form.Phone, v => form.Phone = v);
        Fill("dateOfBirth", p.DateOfBirth, () => form.DateOfBirth, v => form.DateOfBirth = v);
        Fill("gender", p.Gender, () => form.Gender, v => form.Gender = v);
        Fill("addressLine1", p.AddressLine1, () => form.AddressLine1, v => form.AddressLine1 = v);
        Fill("city", p.City, () => form.City, v => form.City = v);
        Fill("state", p.State, () => form.State, v => form.State = v);
        Fill("country", p.Country, () => form.Country, v => form.Country = v);
        Fill("postalCode", p.PostalCode, () => form.PostalCode, v => form.PostalCode = v);

        if (form.Work.Count == 0 && extracted.Work.Count > 0)
        {
            form.Work = extracted.Work;
            filled.Add("work");
        }
        if (form.Education.Count == 0 && extracted.Education.Count > 0)
        {
            form.Education = extracted.Education;
            filled.Add("education");
        }
        if (form.Skills.Count == 0 && extracted.Skills.Count > 0)
        {
            form.Skills = extracted.Skills;
            filled.Add("skills");
        }
        if (form.Languages.Count == 0 && extracted.Languages.Count > 0)
        {
            form.Languages = extracted.Languages;
            filled.Add("languages");
        }
        if (form.Certifications.Count == 0 && extracted.Certifications.Count > 0)
        {
            form.Certifications = extracted.Certifications;
            filled.Add("certifications");
        }

        form.AutoFilledFields = filled.ToList();
        form.Extraction = extracted.Summary;
        return form.AutoFilledFields;
    }

    static ResumeExtractionResult EmptyFailed(DateTime now, string message) =>
        new(
            new ResumePersonalInfo(null, null, null, null, null, null, null, null, null, null, null, null, null),
            [], [], [], [], [],
            new ResumeExtractionSummary
            {
                Status = "Failed",
                Message = message,
                ExtractedAt = now,
                ParserVersion = ParserVersion,
                ExtractedSections = []
            });

    static Dictionary<string, List<string>> SplitSections(List<string> lines)
    {
        var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var current = "header";
        map[current] = [];

        foreach (var line in lines)
        {
            var heading = DetectSection(line);
            if (heading is not null)
            {
                current = heading;
                if (!map.ContainsKey(current)) map[current] = [];
                continue;
            }
            map[current].Add(line);
        }
        return map;
    }

    static string? DetectSection(string line)
    {
        var cleaned = line.Trim().TrimEnd(':').ToLowerInvariant();
        if (cleaned.Length is 0 or > 40) return null;
        if (SectionWorkHeaders.Contains(cleaned)) return "work";
        if (SectionEducationHeaders.Contains(cleaned)) return "education";
        if (SectionSkillsHeaders.Contains(cleaned)) return "skills";
        if (SectionLanguageHeaders.Contains(cleaned)) return "languages";
        if (SectionCertHeaders.Contains(cleaned)) return "certifications";
        if (SectionOtherHeaders.Contains(cleaned)) return "other";
        return null;
    }

    static ResumePersonalInfo ExtractPersonal(string fullText, List<string> headerLines)
    {
        var emailMatch = EmailRegex().Match(fullText);
        var email = emailMatch.Success ? emailMatch.Value.Trim() : null;

        string? countryCode = null;
        string? phone = null;
        var phoneMatch = PhoneRegex().Match(fullText);
        if (phoneMatch.Success)
        {
            var rawPhone = phoneMatch.Value.Trim();
            var ccMatch = CountryCodeRegex().Match(rawPhone);
            if (ccMatch.Success)
            {
                countryCode = ccMatch.Value.Trim();
                phone = rawPhone[ccMatch.Length..].Trim().TrimStart('-', ' ');
            }
            else
            {
                phone = rawPhone;
            }
        }

        string? fullName = null;
        foreach (var line in headerLines.Take(4))
        {
            if (line.Contains('@') || line.Any(char.IsDigit) || line.Length > 60) continue;
            var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length is >= 2 and <= 4 && words.All(w => w.All(ch => char.IsLetter(ch) || ch is '.' or '-' or '\'')))
            {
                fullName = line;
                break;
            }
        }

        string? firstName = null;
        string? lastName = null;
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            firstName = parts[0];
            lastName = parts.Length > 1 ? string.Join(' ', parts.Skip(1)) : null;
        }

        string? dob = null;
        var dobMatch = DobRegex().Match(fullText);
        if (dobMatch.Success)
        {
            dob = TryNormalizeDate(dobMatch.Groups["val"].Value);
        }

        string? gender = null;
        var genderMatch = GenderRegex().Match(fullText);
        if (genderMatch.Success)
        {
            gender = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(genderMatch.Groups["val"].Value.Trim().ToLowerInvariant());
        }

        string? country = KnownCountries.FirstOrDefault(c =>
            fullText.Contains(c, StringComparison.OrdinalIgnoreCase));

        string? city = null;
        string? state = null;
        string? addressLine1 = null;
        string? postalCode = null;
        var headerBlock = string.Join('\n', headerLines);
        var locMatch = LocationLineRegex().Match(headerBlock);
        if (locMatch.Success)
        {
            var locVal = locMatch.Groups["val"].Value.Trim();
            var locPin = PostalRegex().Match(locVal);
            if (locPin.Success) postalCode = locPin.Value;
            var cleanedLoc = PostalRegex().Replace(locVal, string.Empty).Trim(' ', ',', '-');
            var parts = cleanedLoc.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length >= 2)
            {
                city = parts[0];
                state = parts[1];
                if (parts.Length >= 3 && string.IsNullOrWhiteSpace(country)) country = parts[2];
            }
            else if (parts.Length == 1)
            {
                city = parts[0];
            }
            addressLine1 = locVal;
        }
        else
        {
            // Contact lines such as "Tamil Nadu, India | +91 ... | email" – inspect each '|' segment.
            foreach (var segment in headerLines.SelectMany(line => line.Split('|')).Select(s => s.Trim()))
            {
                if (segment.Length == 0 || segment == fullName) continue;
                if (segment.Contains('@') || segment.Any(char.IsDigit) || segment.Contains("http", StringComparison.OrdinalIgnoreCase)) continue;
                var parts = segment.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (parts.Length < 2 || parts.Length > 3) continue;
                if (parts.Any(p => p.Length > 40 || !p.All(ch => char.IsLetter(ch) || ch is ' ' or '.' or '-'))) continue;

                var remaining = parts.ToList();
                var last = remaining[^1];
                if (KnownCountries.Any(c => c.Equals(last, StringComparison.OrdinalIgnoreCase)))
                {
                    if (string.IsNullOrWhiteSpace(country)) country = last;
                    remaining.RemoveAt(remaining.Count - 1);
                }
                if (remaining.Count >= 2)
                {
                    city = remaining[0];
                    state = remaining[1];
                }
                else if (remaining.Count == 1)
                {
                    // A single region name ("Tamil Nadu, India") is treated as the state/region.
                    state = remaining[0];
                }
                break;
            }
        }

        if (string.IsNullOrWhiteSpace(postalCode))
        {
            var withoutPhones = PhoneRegex().Replace(headerBlock, " ");
            var pinMatch = PostalRegex().Match(withoutPhones);
            if (pinMatch.Success) postalCode = pinMatch.Value;
        }

        return new ResumePersonalInfo(
            fullName, firstName, lastName, email, countryCode, phone,
            dob, gender, addressLine1, city, state, country, postalCode);
    }

    static List<ReferralWorkItem> ExtractWork(List<string> lines)
    {
        var items = new List<ReferralWorkItem>();
        ReferralWorkItem? current = null;
        var descLines = new List<string>();

        void Flush()
        {
            if (current is null) return;
            if (descLines.Count > 0) current.Description = string.Join('\n', descLines);
            if (!string.IsNullOrWhiteSpace(current.JobTitle) || !string.IsNullOrWhiteSpace(current.Company))
                items.Add(current);
            current = null;
            descLines.Clear();
        }

        foreach (var line in lines)
        {
            var dateMatch = DateRangeRegex().Match(line);
            if (dateMatch.Success)
            {
                var beforeDate = line[..dateMatch.Index].Trim(' ', '-', '|', '·', ',');
                var startIso = TryNormalizeDate(dateMatch.Groups["start"].Value);
                var endRaw = dateMatch.Groups["end"].Value.Trim();
                var isCurrent = endRaw.Equals("present", StringComparison.OrdinalIgnoreCase)
                    || endRaw.Equals("current", StringComparison.OrdinalIgnoreCase);
                var endIso = isCurrent ? null : TryNormalizeDate(endRaw);

                if (beforeDate.Length > 0)
                {
                    Flush();
                    var (title, company) = SplitTitleCompany(beforeDate);
                    current = new ReferralWorkItem
                    {
                        JobTitle = title,
                        Company = company,
                        StartDate = startIso,
                        EndDate = endIso,
                        CurrentlyWorking = isCurrent
                    };
                }
                else if (current is not null)
                {
                    current.StartDate ??= startIso;
                    current.EndDate ??= endIso;
                    current.CurrentlyWorking = current.CurrentlyWorking || isCurrent;
                }
                continue;
            }

            if (line.Length > 0 && BulletChars.Contains(line[0]))
            {
                if (current is not null) descLines.Add(line.TrimStart(BulletChars).TrimStart());
                continue;
            }

            if (current is null)
            {
                var (title, company) = SplitTitleCompany(line);
                current = new ReferralWorkItem { JobTitle = title, Company = company };
            }
            else if (string.IsNullOrWhiteSpace(current.Company) && line.Length <= 80 && descLines.Count == 0)
            {
                current.Company = line;
            }
            else
            {
                descLines.Add(line);
            }
        }
        Flush();
        return items.Take(8).ToList();
    }

    static (string? Title, string? Company) SplitTitleCompany(string text)
    {
        foreach (var sep in new[] { " at ", " | ", " - ", " — ", " · ", ", " })
        {
            var idx = text.IndexOf(sep, StringComparison.OrdinalIgnoreCase);
            if (idx > 1 && idx + sep.Length < text.Length)
            {
                var left = text[..idx].Trim();
                var right = text[(idx + sep.Length)..].Trim();
                // Resumes often write "Company — Title". Use the side that looks like a job title.
                if (TitleKeywordRegex().IsMatch(right) && !TitleKeywordRegex().IsMatch(left))
                {
                    return (right, left);
                }
                return (left, right);
            }
        }
        return (text.Trim(), null);
    }

    static List<ReferralEducationItem> ExtractEducation(List<string> lines)
    {
        var items = new List<ReferralEducationItem>();
        ReferralEducationItem? current = null;

        foreach (var line in lines)
        {
            var isDegree = DegreeRegex().IsMatch(line);
            var dateMatch = DateRangeRegex().Match(line);
            var yearMatch = YearRegex().Match(line);

            if (isDegree || current is null)
            {
                if (current is not null) items.Add(current);
                var cleaned = dateMatch.Success ? line[..dateMatch.Index].Trim(' ', '-', '|', ',', '—', '–', '·') : line;
                var parts = cleaned
                    .Split(DateSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Where(part => !YearOnlyRegex().IsMatch(part))
                    .ToArray();
                current = new ReferralEducationItem
                {
                    Degree = parts.ElementAtOrDefault(0),
                    Institution = parts.Length > 1 ? string.Join(", ", parts.Skip(1)) : null,
                    StartDate = dateMatch.Success ? TryNormalizeDate(dateMatch.Groups["start"].Value) : null,
                    EndDate = dateMatch.Success
                        ? TryNormalizeDate(dateMatch.Groups["end"].Value)
                        : yearMatch.Success ? $"{yearMatch.Value}-06-01" : null
                };
            }
            else
            {
                if (string.IsNullOrWhiteSpace(current.Institution))
                {
                    current.Institution = line;
                }
                else if (GradeRegex().Match(line) is { Success: true } gradeMatch)
                {
                    current.Grade = gradeMatch.Value.Trim();
                }
                else if (dateMatch.Success)
                {
                    current.StartDate ??= TryNormalizeDate(dateMatch.Groups["start"].Value);
                    current.EndDate ??= TryNormalizeDate(dateMatch.Groups["end"].Value);
                }
                else if (yearMatch.Success && string.IsNullOrWhiteSpace(current.EndDate))
                {
                    current.EndDate = $"{yearMatch.Value}-06-01";
                }
            }
        }
        if (current is not null) items.Add(current);
        return items.Where(e => !string.IsNullOrWhiteSpace(e.Degree) || !string.IsNullOrWhiteSpace(e.Institution)).Take(6).ToList();
    }

    static List<string> ExtractDelimitedList(List<string> lines, int max)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var line in lines)
        {
            var stripped = line.Contains(':') ? line[(line.IndexOf(':') + 1)..] : line;
            var tokens = stripped.Split([',', '|', '•', ';', '/'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var token in tokens)
            {
                var clean = token.TrimStart('-', '*', ' ').Trim();
                if (clean.Length is < 2 or > 45) continue;
                if (seen.Add(clean)) result.Add(clean);
                if (result.Count >= max) return result;
            }
        }
        return result;
    }

    static List<ReferralLanguageItem> ExtractLanguages(List<string> lines)
    {
        var result = new List<ReferralLanguageItem>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var joined = string.Join('\n', lines);

        foreach (var lang in KnownLanguages)
        {
            if (!Regex.IsMatch(joined, $@"\b{Regex.Escape(lang)}\b", RegexOptions.IgnoreCase)) continue;
            if (!seen.Add(lang)) continue;
            var level = joined.Contains("native", StringComparison.OrdinalIgnoreCase) ? "Native"
                : joined.Contains("fluent", StringComparison.OrdinalIgnoreCase) ? "Fluent"
                : joined.Contains("intermediate", StringComparison.OrdinalIgnoreCase) ? "Intermediate"
                : "Fluent";
            result.Add(new ReferralLanguageItem
            {
                Language = lang,
                Reading = level,
                Speaking = level,
                Writing = level
            });
        }

        if (result.Count == 0)
        {
            foreach (var token in ExtractDelimitedList(lines, 6))
            {
                if (seen.Add(token))
                    result.Add(new ReferralLanguageItem { Language = token, Reading = "Fluent", Speaking = "Fluent", Writing = "Fluent" });
            }
        }
        return result;
    }

    static List<string> ExtractCertifications(List<string> lines) =>
        lines
            .Select(l => l.TrimStart('-', '•', '*', ' ').Trim())
            .Where(l => l.Length is >= 3 and <= 120)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToList();

    static int CountPersonalFields(ResumePersonalInfo p) =>
        new[] { p.FirstName, p.LastName, p.Email, p.Phone, p.DateOfBirth, p.Gender, p.City, p.State, p.Country, p.PostalCode }
            .Count(v => !string.IsNullOrWhiteSpace(v));

    static string? TryNormalizeDate(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var clean = raw.Trim();
        if (YearOnlyRegex().IsMatch(clean)) return $"{clean}-01-01";
        string[] formats = ["yyyy-MM-dd", "dd-MM-yyyy", "dd/MM/yyyy", "MM/dd/yyyy", "dd MMM yyyy", "MMM yyyy", "MMMM yyyy", "d MMM yyyy", "dd MMMM yyyy"];
        if (DateTime.TryParseExact(clean, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (DateTime.TryParse(clean, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            return parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return null;
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"(?:\+\d{1,3}[\s\-]?)?(?:\(?\d{3,5}\)?[\s\-]?)?\d{3,5}[\s\-]?\d{4,5}", RegexOptions.Compiled)]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"^\+\d{1,3}", RegexOptions.Compiled)]
    private static partial Regex CountryCodeRegex();

    [GeneratedRegex(@"(?:DOB|Date\s+of\s+Birth)\s*[:\-]\s*(?<val>(?:\d{1,2}[/\- ][A-Za-z0-9]{2,9}[/\- ,]+\d{2,4}|\d{4}[/\-]\d{1,2}[/\-]\d{1,2}|[A-Za-z]{3,9}[ ]+\d{1,2},?[ ]+\d{4}))", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex DobRegex();

    [GeneratedRegex(@"Gender\s*[:\-]\s*(?<val>Male|Female|Non-binary|Other)", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GenderRegex();

    [GeneratedRegex(@"(?:Location|Address)\s*[:\-]\s*(?<val>[^\n]{3,80})", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex LocationLineRegex();

    [GeneratedRegex(@"\b\d{5,6}\b", RegexOptions.Compiled)]
    private static partial Regex PostalRegex();

    [GeneratedRegex(@"(?<start>(?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)[a-z]*\s+\d{4}|\d{4})\s*(?:-|–|—|to)\s*(?<end>Present|Current|(?:Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Sept|Oct|Nov|Dec)[a-z]*\s+\d{4}|\d{4})", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex DateRangeRegex();

    [GeneratedRegex(@"\b(19|20)\d{2}\b", RegexOptions.Compiled)]
    private static partial Regex YearRegex();

    [GeneratedRegex(@"\b(Engineer|Developer|Analyst|Manager|Lead|Architect|Consultant|Intern|Designer|Specialist|Associate|Officer|Executive|Administrator|Scientist|Director|Coordinator|Tester|Programmer|Trainee|Freelance|Senior|Junior|Founder|Head|QA)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex TitleKeywordRegex();

    [GeneratedRegex(@"^(19|20)\d{2}$", RegexOptions.Compiled)]
    private static partial Regex YearOnlyRegex();

    [GeneratedRegex(@"\b(B\.?Tech|B\.?E\.?|B\.?Sc|B\.?Com|B\.?A\.?|M\.?Tech|M\.?Sc|M\.?B\.?A|M\.?C\.?A|Bachelor|Master|Ph\.?D|Diploma|Associate)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex DegreeRegex();

    [GeneratedRegex(@"(?:CGPA|GPA|Grade|Percentage)\s*[:\-]?\s*[0-9.]+(?:\s*/\s*[0-9.]+|%)?", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex GradeRegex();
}
