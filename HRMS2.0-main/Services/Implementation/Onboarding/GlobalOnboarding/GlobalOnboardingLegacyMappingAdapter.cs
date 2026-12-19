#nullable enable
using System.Text.Json;
using System.Text.RegularExpressions;
using Hrms.Entities;
using Hrms.Models.Onboarding;

namespace Hrms.Services.Implementation.GlobalOnboarding;

/// <summary>
/// Reusable Legacy Candidate Portal -> Global Onboarding Mapping Adapter.
/// Converts the legacy 8-step candidate portal concepts (Personal, Documents, Policies,
/// Videos, Quiz, Photo, eSign, Acknowledgement) into stage-scoped Global Onboarding
/// structured configurations (Forms, Documents, Capabilities, and explicit Activities[]).
/// </summary>
public static class GlobalOnboardingLegacyMappingAdapter
{
    public static (IReadOnlyList<string> Sections, IReadOnlyList<GobFormSectionConfigDto> SectionConfigs, IReadOnlyList<GobFormFieldDto> Fields)
        BuildLegacyPersonalRegistrationForm(string countryCode)
    {
        var cc = countryCode.Trim().ToUpperInvariant();
        var isUae = cc == "AE";

        // Personal sections: Education & Experience live inside Candidate Registration (before Skills).
        var sectionConfigs = new List<GobFormSectionConfigDto>
        {
            new("sec-basic", "basic_info", "Basic Info", "Legal name, date of birth, gender, marital status, nationality, and blood group", false, 1, 1, true, null, 1),
            new("sec-contact", "contact", "Contact", "Invitation email, country, and mobile number", false, 1, 1, true, null, 2),
            new("sec-address", "address", "Address", "Present and permanent residential address details", false, 1, 1, true, null, 3),
            new("sec-other", "other", "Other", "Compensation & joining details (Current / Expected CTC, Notice period)", false, 0, 1, true, null, 4),
            new("sec-family", "family", "Family", "Add family members / nominees (including Father and Mother)", true, 0, 10, true, null, 5),
            new("sec-references", "references", "References", "Add or edit reference records", true, 0, 5, true, null, 6),
            new("sec-edu", "education", "Education", "Add your education records (SSLC, HSC and at least one UG are required; PG is optional)", true, 1, 10, true, null, 7, UniqueFieldCode: "QUALIFICATION", UniqueValues: ["SSLC", "HSC"]),
            new("sec-exp", "work_experience", "Experience", "Confirm fresher status or add prior work experience records", true, 0, 15, true, null, 8),
            new("sec-skills", "skills", "Skills", "Add or edit skill records", true, 0, 15, true, null, 9),
            new("sec-bank", "bank_tax", "Bank & Tax", "Salary payout bank account and IFSC / routing details (protected)", false, 1, 1, true, null, 10),
            new("sec-emergency", "emergency_contacts", "Emergency Contacts", "Add or edit emergency contact records", true, 1, 5, true, null, 11),
        };

        var bankCodeLabel = isUae ? "IBAN / SWIFT / WPS Routing Code" : "IFSC Code";
        IReadOnlyList<string> countryOpts = ["India", "Sri Lanka", "Mauritius", "Dubai"];
        IReadOnlyList<string> relOpts = ["Father", "Mother", "Spouse", "Son", "Daughter", "Sibling", "Other"];

        int order = 1;
        var fields = new List<GobFormFieldDto>
        {
            // 1. Basic Info (DOCX: Personal -> Basic Info)
            F("f-fname", "FIRST_NAME", "First Name", "Text", "Basic Info", true, "First Name", order++),
            F("f-mname", "MIDDLE_NAME", "Middle Name", "Text", "Basic Info", false, "Middle Name", order++),
            F("f-lname", "LAST_NAME", "Last Name", "Text", "Basic Info", true, "Last Name", order++),
            F("f-dob", "DATE_OF_BIRTH", "Date of Birth", "Date", "Basic Info", true, "mm/dd/yyyy", order++),
            F("f-gender", "GENDER", "Gender", "Dropdown", "Basic Info", true, "Select gender", order++, options: ["Male", "Female", "Other"]),
            F("f-marital", "MARITAL_STATUS", "Marital Status", "Dropdown", "Basic Info", false, "Select marital status", order++, options: ["Single", "Married", "Divorced", "Widowed"]),
            F("f-nat", "NATIONALITY", "Nationality", "Text", "Basic Info", false, isUae ? "e.g., Emirati / Indian" : "e.g., Indian", order++),
            F("f-blood", "BLOOD_GROUP", "Blood Group", "Text", "Basic Info", false, "e.g. O+", order++),

            // 2. Contact (DOCX: Personal -> Contact)
            F("f-email", "PERSONAL_EMAIL", "Email (from invitation)", "Email", "Contact", false, "name@company.com", order++, readOnly: true),
            F("f-country", "COUNTRY", "Country", "Dropdown", "Contact", true, "Select country", order++, options: countryOpts, defaultValue: isUae ? "Dubai" : "India"),
            F("f-phone", "PHONE", "Mobile number", "Phone", "Contact", true, "Enter mobile number", order++),

            // 3. Address (DOCX: Personal -> Address)
            F("f-addr1", "ADDRESS_LINE_1", "Address Line 1", "Text", "Address", true, "Address Line 1", order++),
            F("f-addr2", "ADDRESS_LINE_2", "Address Line 2", "Text", "Address", false, "Address Line 2", order++),
            F("f-city", "CITY", "City", "Text", "Address", true, "City", order++),
            F("f-state", "STATE", isUae ? "Emirate / State" : "State", "Text", "Address", true, "State", order++),
            F("f-postal", "POSTAL_CODE", "Postal Code", "Text", "Address", true, "Postal Code", order++),
            F("f-sameaddr", "SAME_AS_PRESENT_ADDRESS", "Permanent address same as present", "Checkbox", "Address", false, "Permanent address same as present", order++),
            F("f-perm1", "PERM_ADDRESS_LINE_1", "Permanent Address Line 1", "Text", "Address", false, "Permanent Address Line 1", order++),
            F("f-perm2", "PERM_ADDRESS_LINE_2", "Permanent Address Line 2", "Text", "Address", false, "Permanent Address Line 2", order++),
            F("f-perm-city", "PERM_CITY", "Permanent City", "Text", "Address", false, "Permanent City", order++),
            F("f-perm-state", "PERM_STATE", "Permanent State", "Text", "Address", false, "Permanent State", order++),
            F("f-perm-postal", "PERM_POSTAL_CODE", "Permanent Postal Code", "Text", "Address", false, "Permanent Postal Code", order++),
            F("f-perm-country", "PERM_COUNTRY", "Permanent Country", "Dropdown", "Address", false, "Select", order++, options: countryOpts),

            // 4. Other (DOCX: Personal -> Other / Compensation & joining)
            F("f-other-cctc", "CURRENT_CTC", "Current CTC", "Text", "Other", false, "e.g. 300000", order++, sensitive: true),
            F("f-other-ectc", "EXPECTED_CTC", "Expected CTC", "Text", "Other", false, "e.g. 500000", order++, sensitive: true),
            F("f-other-notice", "NOTICE_PERIOD", "Notice Period", "Text", "Other", false, "e.g. 30", order++),

            // 5. Family (DOCX: Family Member / Nominee — Repeatable)
            F("f-fam-name", "DEPENDENT_NAME", "Name", "Text", "Family", true, "Full name", order++),
            F("f-fam-rel", "RELATIONSHIP", "Relationship", "Dropdown", "Family", false, "Select relationship", order++, options: relOpts, defaultValue: "Father"),
            F("f-fam-dob", "DATE_OF_BIRTH", "Date of Birth", "Date", "Family", false, "mm/dd/yyyy", order++),
            F("f-fam-occ", "OCCUPATION", "Occupation", "Text", "Family", false, "Occupation", order++),
            F("f-fam-gender", "GENDER", "Gender", "Dropdown", "Family", false, "Select gender", order++, options: ["Male", "Female", "Other"], defaultValue: "Male"),
            F("f-fam-phone", "CONTACT_PHONE", "Contact Phone", "Phone", "Family", false, "Contact phone", order++),
            F("f-fam-emg", "USE_AS_EMERGENCY_CONTACT", "Use as Emergency Contact", "Checkbox", "Family", false, "Use as Emergency Contact", order++),

            // 6. References (DOCX: Reference — Repeatable)
            F("f-ref-name", "REFERENCE_NAME", "Name", "Text", "References", true, "Reference full name", order++),
            F("f-ref-org", "ORGANIZATION", "Organization", "Text", "References", false, "Organization", order++),
            F("f-ref-desig", "DESIGNATION", "Designation", "Text", "References", false, "Designation", order++),
            F("f-ref-phone", "PHONE", "Phone", "Phone", "References", false, "Phone number", order++),
            F("f-ref-email", "EMAIL", "Email", "Email", "References", false, "reference@company.com", order++),

            // 7. Education (DOCX: Personal -> Education — Repeatable)
            F("f-edu-type", "QUALIFICATION", "Education Type", "Dropdown", "Education", true, "Select education type", order++, options: ["SSLC", "HSC", "UG", "PG"], defaultValue: "UG"),
            F("f-edu-inst", "INSTITUTION", "Institution", "Text", "Education", true, "School / College / University name", order++),
            F("f-edu-degree", "DEGREE", "Degree", "Text", "Education", false, "e.g. B.Sc. Computer Science (required for UG/PG)", order++, conditionSummary: "Qualification in UG, PG"),
            F("f-edu-spec", "SPECIALISATION", "Specialisation", "Text", "Education", false, "e.g. Computer Science", order++, conditionSummary: "Qualification in UG, PG"),
            F("f-edu-year", "END_YEAR", "Year of Passing", "Text", "Education", true, "YYYY", order++),
            F("f-edu-grade", "PERCENTAGE", "Percentage / Grade", "Text", "Education", false, "e.g. 85% or 8.5 CGPA", order++),

            // 8. Experience (fresher checkbox is rendered at section level in the portal UI, not as a form field)
            F("f-emp-org", "COMPANY_NAME", "Company / Organization", "Text", "Experience", true, "Company / Organization", order++),
            F("f-emp-role", "JOB_TITLE", "Job Title / Designation", "Text", "Experience", true, "Job Title / Designation", order++),
            F("f-emp-type", "EMPLOYMENT_TYPE", "Employment Type", "Dropdown", "Experience", false, "Select employment type", order++, options: ["Full-time", "Part-time", "Internship", "Freelance", "Contract"], defaultValue: "Full-time"),
            F("f-emp-start", "START_DATE", "Joining Date", "Date", "Experience", true, "mm/dd/yyyy", order++),
            F("f-emp-end", "END_DATE", "Relieving Date", "Date", "Experience", false, "mm/dd/yyyy", order++),
            F("f-emp-curr", "IS_CURRENT", "Currently Working Here", "Checkbox", "Experience", false, "Currently Working Here", order++),
            F("f-emp-loc", "LOCATION", "Location", "Text", "Experience", false, "Location", order++),
            F("f-emp-skills", "SKILLS", "Skills (comma-separated)", "Text", "Experience", false, "Skills (comma-separated)", order++),
            F("f-emp-ctc", "LAST_CTC", "Last CTC / Compensation", "Text", "Experience", false, "Last CTC / Compensation", order++, sensitive: true),
            F("f-emp-reason", "REASON_FOR_LEAVING", "Reason for Leaving", "Text", "Experience", false, "Reason for Leaving", order++),
            F("f-emp-resp", "RESPONSIBILITIES", "Description / Responsibilities", "Textarea", "Experience", false, "Description / Responsibilities", order++),

            // 9. Skills (DOCX: Skill — Repeatable)
            F("f-skill-name", "SKILL_NAME", "Skill Name", "Text", "Skills", true, "e.g., C#, React, .NET", order++),
            F("f-skill-cat", "SKILL_CATEGORY", "Category", "Text", "Skills", false, "e.g., Technical", order++),
            F("f-skill-lvl", "PROFICIENCY_LEVEL", "Level", "Dropdown", "Skills", false, "Select level", order++, options: ["Beginner", "Intermediate", "Advanced", "Expert"], defaultValue: "Intermediate"),

            // 10. Bank & Tax (DOCX: Bank & Tax — Sensitive)
            F("f-bank-holder", "ACCOUNT_HOLDER_NAME", "Account Holder Name", "Text", "Bank & Tax", false, "Name as per bank account", order++, sensitive: true),
            F("f-bank-name", "BANK_NAME", "Bank Name", "Text", "Bank & Tax", false, "Bank Name", order++, sensitive: true),
            F("f-bank-branch", "BANK_BRANCH", "Branch", "Text", "Bank & Tax", false, "Branch", order++, sensitive: true),
            F("f-bank-type", "ACCOUNT_TYPE", "Account Type", "Dropdown", "Bank & Tax", false, "Select account type", order++, options: ["Savings", "Current", "Salary"], sensitive: true),
            F("f-bank-acct", "ACCOUNT_NUMBER", "Account Number", "Text", "Bank & Tax", false, "Account Number", order++, sensitive: true),
            F("f-bank-code", "IFSC", bankCodeLabel, "Text", "Bank & Tax", false, isUae ? bankCodeLabel : "e.g. HDFC0001234", order++, sensitive: true),

            // 11. Emergency Contacts (DOCX: Emergency Contact — Repeatable)
            F("f-emg-name", "CONTACT_NAME", "Name", "Text", "Emergency Contacts", true, "Contact full name", order++),
            F("f-emg-rel", "RELATIONSHIP", "Relationship", "Dropdown", "Emergency Contacts", true, "Select relationship", order++, options: relOpts),
            F("f-emg-phone", "PHONE", "Phone", "Phone", "Emergency Contacts", true, "Phone number", order++),
            F("f-emg-email", "EMAIL", "Email", "Email", "Emergency Contacts", false, "Optional email", order++),
        };

        if (isUae)
        {
            fields.Add(F("f-uae-loc", "UAE_CANDIDATE_LOCATION", "Current UAE Location Status", "Dropdown", "Basic Info", true, null, order++, options: ["Inside UAE", "Outside UAE"]));
            fields.Add(F("f-uae-visa", "UAE_VISA_STATUS", "Current Visa Type", "Dropdown", "Basic Info", true, null, order++, options: ["Employment Visa", "Residence Visa", "Golden Visa", "Tourist / Visit Visa", "No UAE Visa"]));
        }

        return (sectionConfigs.Select(s => s.Title).ToList(), sectionConfigs, fields);
    }

    public static (IReadOnlyList<string> Sections, IReadOnlyList<GobFormSectionConfigDto> SectionConfigs, IReadOnlyList<GobFormFieldDto> Fields)
        BuildLegacyEducationForm(string countryCode)
    {
        // Exact DOCX Personal -> Education fields
        var sectionConfigs = new List<GobFormSectionConfigDto>
        {
            new("sec-edu", "education", "Education", "Add your education records (SSLC, HSC and at least one UG are required; PG is optional)", true, 1, 10, true, null, 1, UniqueFieldCode: "QUALIFICATION", UniqueValues: ["SSLC", "HSC"]),
        };
        int order = 1;
        var fields = new List<GobFormFieldDto>
        {
            F("f-edu-type", "QUALIFICATION", "Education Type", "Dropdown", "Education", true, "Select education type", order++, options: ["SSLC", "HSC", "UG", "PG"], defaultValue: "UG"),
            F("f-edu-inst", "INSTITUTION", "Institution", "Text", "Education", true, "School / College / University name", order++),
            F("f-edu-degree", "DEGREE", "Degree", "Text", "Education", false, "e.g. B.Sc. Computer Science (required for UG/PG)", order++, conditionSummary: "Qualification in UG, PG"),
            F("f-edu-spec", "SPECIALISATION", "Specialisation", "Text", "Education", false, "e.g. Computer Science", order++, conditionSummary: "Qualification in UG, PG"),
            F("f-edu-year", "END_YEAR", "Year of Passing", "Text", "Education", true, "YYYY", order++),
            F("f-edu-grade", "PERCENTAGE", "Percentage / Grade", "Text", "Education", false, "e.g. 85% or 8.5 CGPA", order++),
        };
        return (["Education"], sectionConfigs, fields);
    }

    public static (IReadOnlyList<string> Sections, IReadOnlyList<GobFormSectionConfigDto> SectionConfigs, IReadOnlyList<GobFormFieldDto> Fields)
        BuildIndiaIdentityForm()
    {
        // Exact DOCX Stage 2 (Identity & employment documents) metadata fields
        var sectionConfigs = new List<GobFormSectionConfigDto>
        {
            new("sec-id-aadhaar", "aadhaar", "Aadhaar", "12-digit Aadhaar Number", false, 1, 1, true, null, 1),
            new("sec-id-tax", "tax_identification", "Tax Identification", "10-character PAN Number", false, 1, 1, true, null, 2),
            new("sec-id-passport", "passport", "Passport", "Optional — if Passport Number is provided, Passport Copy upload is required", false, 0, 1, true, null, 3),
            new("sec-id-uan", "uan", "UAN", "Optional — if UAN is provided, UAN Copy upload is required", false, 0, 1, true, null, 4),
            new("sec-id-visa", "visa", "Visa", "Optional — if Visa Number is provided, Visa Document upload is required", false, 0, 1, true, null, 5),
        };
        int order = 1;
        var fields = new List<GobFormFieldDto>
        {
            F("f-id-aadhaar", "AADHAAR_NUMBER", "Aadhaar Number", "Text", "Aadhaar", true, "12-digit Aadhaar Number", order++, sensitive: true, regexPattern: @"^\d{12}$", helpText: "Aadhaar Number must be 12 digits."),
            F("f-id-pan", "PAN_NUMBER", "PAN Number", "Text", "Tax Identification", true, "e.g. ABCDE1234F", order++, sensitive: true, regexPattern: @"^[A-Za-z]{5}\d{4}[A-Za-z]$", helpText: "Enter a valid PAN Number (e.g. ABCDE1234F)."),
            F("f-id-passport", "PASSPORT_NUMBER", "Passport Number", "Text", "Passport", false, "Passport Number", order++),
            F("f-id-pp-issue", "PASSPORT_ISSUE_DATE", "Passport Issue Date", "Date", "Passport", false, "mm/dd/yyyy", order++),
            F("f-id-pp-exp", "PASSPORT_EXPIRY_DATE", "Passport Expiry Date", "Date", "Passport", false, "mm/dd/yyyy", order++),
            F("f-id-uan", "UAN_NUMBER", "UAN", "Text", "UAN", false, "12-digit UAN", order++, regexPattern: @"^\d{12}$", helpText: "UAN must be 12 digits when provided."),
            F("f-id-visa", "VISA_NUMBER", "Visa Number", "Text", "Visa", false, "Visa Number", order++),
            F("f-id-visa-exp", "VISA_EXPIRY_DATE", "Visa Expiry Date", "Date", "Visa", false, "mm/dd/yyyy", order++),
        };
        return (sectionConfigs.Select(s => s.Title).ToList(), sectionConfigs, fields);
    }

    public static (IReadOnlyList<string> Sections, IReadOnlyList<GobFormSectionConfigDto> SectionConfigs, IReadOnlyList<GobFormFieldDto> Fields)
        BuildLegacyEmploymentForm()
    {
        // Exact DOCX Personal -> Experience fields (fresher toggle is portal section-level UI)
        var sectionConfigs = new List<GobFormSectionConfigDto>
        {
            new("sec-exp", "work_experience", "Work Experience", "Confirm fresher status or add prior work experience records", true, 0, 15, true, null, 1),
        };
        int order = 1;
        var fields = new List<GobFormFieldDto>
        {
            F("f-emp-org", "COMPANY_NAME", "Company / Organization", "Text", "Work Experience", true, "Company / Organization", order++),
            F("f-emp-role", "JOB_TITLE", "Job Title / Designation", "Text", "Work Experience", true, "Job Title / Designation", order++),
            F("f-emp-type", "EMPLOYMENT_TYPE", "Employment Type", "Dropdown", "Work Experience", false, "Select employment type", order++, options: ["Full-time", "Part-time", "Internship", "Freelance", "Contract"], defaultValue: "Full-time"),
            F("f-emp-start", "START_DATE", "Joining Date", "Date", "Work Experience", true, "mm/dd/yyyy", order++),
            F("f-emp-end", "END_DATE", "Relieving Date", "Date", "Work Experience", false, "mm/dd/yyyy", order++),
            F("f-emp-curr", "IS_CURRENT", "Currently Working Here", "Checkbox", "Work Experience", false, "Currently Working Here", order++),
            F("f-emp-loc", "LOCATION", "Location", "Text", "Work Experience", false, "Location", order++),
            F("f-emp-skills", "SKILLS", "Skills (comma-separated)", "Text", "Work Experience", false, "Skills (comma-separated)", order++),
            F("f-emp-ctc", "LAST_CTC", "Last CTC / Compensation", "Text", "Work Experience", false, "Last CTC / Compensation", order++, sensitive: true),
            F("f-emp-reason", "REASON_FOR_LEAVING", "Reason for Leaving", "Text", "Work Experience", false, "Reason for Leaving", order++),
            F("f-emp-resp", "RESPONSIBILITIES", "Description / Responsibilities", "Textarea", "Work Experience", false, "Description / Responsibilities", order++),
        };
        return (sectionConfigs.Select(s => s.Title).ToList(), sectionConfigs, fields);
    }

    public static (IReadOnlyList<string> Sections, IReadOnlyList<GobFormSectionConfigDto> SectionConfigs, IReadOnlyList<GobFormFieldDto> Fields)
        BuildPayrollSetupForm(string countryCode)
    {
        var isUae = countryCode.Trim().ToUpperInvariant() == "AE";
        var sectionConfigs = new List<GobFormSectionConfigDto>
        {
            new("sec-payroll", "payroll_setup", isUae ? "UAE IBAN & WPS Payroll Setup" : "Payroll Bank & Statutory Setup", "Payroll routing and statutory payout configuration", false, 1, 1, true, null, 1),
        };
        int order = 1;
        var fields = isUae
            ? new List<GobFormFieldDto>
            {
                F("f-pay-iban", "UAE_IBAN", "UAE IBAN (23 characters)", "Text", sectionConfigs[0].Title, true, "AE070331234567890123456", order++, sensitive: true),
                F("f-pay-bank", "PAYROLL_BANK_NAME", "UAE Bank Name", "Text", sectionConfigs[0].Title, true, "e.g., Emirates NBD / FAB / ADCB", order++, sensitive: true),
                F("f-pay-wps", "WPS_ROUTING_CODE", "WPS Routing Code", "Text", sectionConfigs[0].Title, true, "9-digit Central Bank routing code", order++, sensitive: true),
                F("f-pay-mohre", "MOHRE_PERSON_CODE", "MOHRE Labour Card / Person Code", "Text", sectionConfigs[0].Title, false, "If already issued", order++),
            }
            : new List<GobFormFieldDto>
            {
                F("f-pay-acct", "PAYROLL_ACCOUNT_NUMBER", "Salary Account Number", "Text", sectionConfigs[0].Title, true, "Account number", order++, sensitive: true),
                F("f-pay-ifsc", "PAYROLL_IFSC", "IFSC Code", "Text", sectionConfigs[0].Title, true, "11-character IFSC", order++, sensitive: true),
                F("f-pay-regime", "TAX_REGIME", "Income Tax Regime", "Dropdown", sectionConfigs[0].Title, false, null, order++, options: ["New Tax Regime", "Old Tax Regime"]),
            };
        return ([sectionConfigs[0].Title], sectionConfigs, fields);
    }

    public static IReadOnlyList<GobStageActivityMappingDto> BuildExplicitStarterActivities(
        string stageCode,
        string stageType,
        GobStructuredStageConfigDto config)
    {
        // Leverage the unified resolver against the freshly built config so Activities[] and Capabilities are 100% aligned
        return GlobalOnboardingRuntimeHelpers.ResolveStageActivities(stageCode, stageType, config, candidateOnly: false);
    }

    /// <summary>
    /// Adapts active company records from the legacy Candidate Onboarding tables
    /// (onb.CandidateOnboardingPolicy, onb.CandidateOnboardingVideo, onb.CandidateOnboardingQuiz)
    /// into Global Onboarding Induction capabilities when present, preserving starter defaults as fallback.
    /// Read-only against legacy entities — never mutates legacy data.
    /// </summary>
    public static GobStructuredStageConfigDto ApplyCompanyLegacyInductionCatalog(
        GobStructuredStageConfigDto starterInduction,
        IReadOnlyList<CandidateOnboardingPolicy> legacyPolicies,
        IReadOnlyList<CandidateOnboardingVideo> legacyVideos,
        CandidateOnboardingQuiz? legacyQuiz)
    {
        var caps = starterInduction.Capabilities ?? new GobStageCapabilitiesConfigDto();
        var updatedPolicies = caps.Policies;
        var updatedVideos = caps.Videos;
        var updatedQuiz = caps.Quiz;

        if (legacyPolicies.Count > 0 && caps.Policies is not null)
        {
            var mappedPolicies = legacyPolicies
                .OrderBy(p => p.DisplayOrder)
                .ThenBy(p => p.Id)
                .Select((p, idx) => new GobPolicyItemConfigDto(
                    Id: $"legacy-pol-{p.PublicId:N}"[..Math.Min(24, $"legacy-pol-{p.PublicId:N}".Length)],
                    Title: p.Title,
                    Version: $"{Math.Max(1, p.PolicyVersion)}.0",
                    Category: string.IsNullOrWhiteSpace(p.Category) ? "Policy" : p.Category,
                    Content: StripHtmlToReadableText(p.ContentHtml),
                    Mandatory: p.IsMandatory,
                    RequireFullRead: p.IsMandatory,
                    MinReadSeconds: p.IsMandatory ? 3 : 0,
                    SortOrder: idx + 1,
                    LinkedPolicyGuid: p.PublicId))
                .ToList();

            updatedPolicies = caps.Policies with { Policies = mappedPolicies };
        }

        if (legacyVideos.Count > 0 && caps.Videos is not null)
        {
            var mappedVideos = legacyVideos
                .OrderBy(v => v.DisplayOrder)
                .ThenBy(v => v.Id)
                .Select((v, idx) => new GobVideoItemConfigDto(
                    Id: $"legacy-vid-{v.PublicId:N}"[..Math.Min(24, $"legacy-vid-{v.PublicId:N}".Length)],
                    Title: v.Title,
                    Description: v.Description,
                    VideoUrl: v.YoutubeUrl,
                    DurationSeconds: 180,
                    MinWatchPercent: Math.Clamp(v.RequiredWatchPercent <= 0 ? 80 : v.RequiredWatchPercent, 1, 100),
                    Mandatory: v.IsMandatory,
                    SortOrder: idx + 1,
                    LinkedVideoGuid: v.PublicId))
                .ToList();

            updatedVideos = caps.Videos with { Videos = mappedVideos };
        }

        if (legacyQuiz is not null && caps.Quiz is not null)
        {
            var parsedQuestions = TryParseLegacyQuizQuestions(legacyQuiz.QuestionsJson);
            if (parsedQuestions.Count > 0)
            {
                updatedQuiz = caps.Quiz with
                {
                    Title = legacyQuiz.Title,
                    Description = legacyQuiz.Instructions ?? caps.Quiz.Description,
                    PassingScorePercent = Math.Clamp((int)Math.Round(legacyQuiz.PassingPercent), 1, 100),
                    MaxAttempts = Math.Clamp(legacyQuiz.MaxAttempts <= 0 ? 3 : legacyQuiz.MaxAttempts, 1, 20),
                    Questions = parsedQuestions,
                    LinkedQuizGuid = legacyQuiz.PublicId,
                };
            }
        }

        var nextCaps = caps with
        {
            Policies = updatedPolicies,
            Videos = updatedVideos,
            Quiz = updatedQuiz,
        };

        var nextConfig = starterInduction with
        {
            Capabilities = nextCaps,
            CompletionCriteria = starterInduction.CompletionCriteria is not null
                ? starterInduction.CompletionCriteria with
                {
                    MinQuizScorePercent = updatedQuiz?.Enabled == true ? updatedQuiz.PassingScorePercent : starterInduction.CompletionCriteria.MinQuizScorePercent,
                }
                : null,
        };

        return nextConfig with
        {
            Activities = BuildExplicitStarterActivities("INDUCTION", "Induction", nextConfig),
        };
    }

    private static string StripHtmlToReadableText(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "Please review the attached company policy.";
        var stripped = Regex.Replace(html, "<[^>]+>", " ", RegexOptions.None, TimeSpan.FromMilliseconds(100));
        stripped = System.Net.WebUtility.HtmlDecode(stripped);
        stripped = Regex.Replace(stripped, @"\s+", " ", RegexOptions.None, TimeSpan.FromMilliseconds(100)).Trim();
        stripped = Regex.Replace(stripped, @"\s+([.,;:!?])", "$1", RegexOptions.None, TimeSpan.FromMilliseconds(100));
        return string.IsNullOrWhiteSpace(stripped) ? "Please review the attached company policy." : stripped;
    }

    private static IReadOnlyList<GobQuizQuestionConfigDto> TryParseLegacyQuizQuestions(string? questionsJson)
    {
        if (string.IsNullOrWhiteSpace(questionsJson)) return [];
        try
        {
            using var doc = JsonDocument.Parse(questionsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
            var result = new List<GobQuizQuestionConfigDto>();
            var idx = 1;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                var prompt = GetStringProp(item, "prompt") ?? GetStringProp(item, "question") ?? GetStringProp(item, "text");
                if (string.IsNullOrWhiteSpace(prompt)) continue;

                var options = new List<string>();
                if (TryGetProp(item, "options", out var optsEl) && optsEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var opt in optsEl.EnumerateArray())
                    {
                        if (opt.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(opt.GetString()))
                            options.Add(opt.GetString()!);
                        else if (opt.ValueKind == JsonValueKind.Object)
                        {
                            var optText = GetStringProp(opt, "text") ?? GetStringProp(opt, "label");
                            if (!string.IsNullOrWhiteSpace(optText)) options.Add(optText);
                        }
                    }
                }
                if (options.Count < 2) continue;

                var correctIdx = 0;
                if (TryGetProp(item, "correctOptionIndex", out var ciEl) && ciEl.TryGetInt32(out var ci))
                    correctIdx = ci;
                else if (TryGetProp(item, "correctIndex", out var ci2El) && ci2El.TryGetInt32(out var ci2))
                    correctIdx = ci2;
                correctIdx = Math.Clamp(correctIdx, 0, options.Count - 1);

                result.Add(new GobQuizQuestionConfigDto(
                    Id: GetStringProp(item, "id") ?? $"lq-{idx}",
                    Prompt: prompt,
                    Options: options,
                    CorrectOptionIndex: correctIdx,
                    Explanation: GetStringProp(item, "explanation")));
                idx++;
            }
            return result;
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static bool TryGetProp(JsonElement el, string name, out JsonElement value)
    {
        foreach (var prop in el.EnumerateObject())
        {
            if (prop.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string? GetStringProp(JsonElement el, string name) =>
        TryGetProp(el, name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>
    /// Induction Kit structured form: autofilled Registration mirrors + kit-only sections
    /// (joining intent, joining report, ID card, PF Form-2/11 for India).
    /// </summary>
    public static (IReadOnlyList<string> Sections, IReadOnlyList<GobFormSectionConfigDto> SectionConfigs, IReadOnlyList<GobFormFieldDto> Fields)
        BuildInductionKitForm(string countryCode)
    {
        var isIndia = countryCode.Trim().Equals("IN", StringComparison.OrdinalIgnoreCase);
        const string reg = "CANDIDATE_REGISTRATION";

        var sectionConfigs = new List<GobFormSectionConfigDto>
        {
            new("sec-ind-personal", "personal_details", "Personal Details", "Autofilled from Candidate Registration (Induction Kit)", false, 0, 1, true, null, 1),
            new("sec-ind-contact", "contact_ids", "Contact & Identity", "Autofilled contact and ID numbers from Registration", false, 0, 1, true, null, 2),
            new("sec-ind-address", "addresses", "Addresses", "Autofilled present / permanent address", false, 0, 1, true, null, 3),
            new("sec-ind-family", "family", "Family Details", "Autofilled family members from Registration", true, 0, 10, true, null, 4),
            new("sec-ind-education", "education", "Educational Qualification", "Autofilled education records from Registration", true, 0, 10, true, null, 5),
            new("sec-ind-experience", "work_experience", "Professional Experience", "Autofilled work experience from Registration", true, 0, 15, true, null, 6),
            new("sec-ind-references", "references", "References", "Autofilled professional / personal references", true, 0, 5, true, null, 7),
            new("sec-ind-role", "role_application", "Role & Application", "Post applied for and organisational placement", false, 0, 1, true, null, 8),
            new("sec-ind-intent", "joining_intent", "Joining Intent & Declaration", "Induction Kit questions not captured in Registration", false, 0, 1, true, null, 9),
            new("sec-ind-join", "joining_report", "Joining Report / Offer Acceptance", "Acceptance of offer and joining particulars", false, 0, 1, true, null, 10),
            new("sec-ind-idcard", "id_card", "Employee ID Card Particulars", "Information for employee identification card", false, 0, 1, true, null, 11),
        };

        if (isIndia)
        {
            sectionConfigs.Add(new("sec-ind-pf2", "pf_form2", "PF Form-2 Nomination", "EPF / EPS nomination (India statutory)", true, 0, 5, true, null, 12));
            sectionConfigs.Add(new("sec-ind-pf11", "pf_form11", "PF Form-11 Declaration", "Previous PF / UAN / KYC declaration (India)", false, 0, 1, true, null, 13));
        }

        // HR Confirmation (joining date / emp code / docs notes) lives on HR Review → Convert to employee,
        // not on the candidate Induction form.

        int order = 1;
        GobFormFieldDto Af(
            string id, string code, string label, string fieldType, string section,
            bool required, string? placeholder, string? autofillField = null, string? help = null,
            IReadOnlyList<string>? options = null, bool sensitive = false) =>
            F(id, code, label, fieldType, section, required, placeholder, order++,
                options: options, sensitive: sensitive, helpText: help ?? "Autofilled from Candidate Registration",
                readOnly: true, autofillFromStage: reg, autofillFromField: autofillField ?? code);

        GobFormFieldDto Kit(
            string id, string code, string label, string fieldType, string section,
            bool required, string? placeholder, IReadOnlyList<string>? options = null,
            bool sensitive = false, string? help = null) =>
            F(id, code, label, fieldType, section, required, placeholder, order++,
                options: options, sensitive: sensitive, helpText: help);

        var fields = new List<GobFormFieldDto>
        {
            // Personal (autofill)
            Af("ind-fname", "FIRST_NAME", "First Name", "Text", "Personal Details", true, "First Name"),
            Af("ind-mname", "MIDDLE_NAME", "Middle Name", "Text", "Personal Details", false, "Middle Name"),
            Af("ind-lname", "LAST_NAME", "Last Name", "Text", "Personal Details", true, "Last Name"),
            Kit("ind-father", "FATHER_NAME", "Father's / Husband Name", "Text", "Personal Details", false, "Father / Husband name", help: "Prefers Father/Husband from Registration family when available"),
            Af("ind-dob", "DATE_OF_BIRTH", "Date of Birth", "Date", "Personal Details", true, "dd/mm/yyyy"),
            Af("ind-gender", "GENDER", "Gender", "Dropdown", "Personal Details", true, "Select", options: ["Male", "Female", "Other"]),
            Af("ind-marital", "MARITAL_STATUS", "Marital Status", "Dropdown", "Personal Details", false, "Select", options: ["Single", "Married", "Divorced", "Widowed"]),
            Af("ind-blood", "BLOOD_GROUP", "Blood Group", "Text", "Personal Details", false, "e.g. O+"),
            Af("ind-nat", "NATIONALITY", "Nationality", "Text", "Personal Details", false, "Nationality"),
            Kit("ind-spouse", "SPOUSE_NAME", "Spouse Name", "Text", "Personal Details", false, "If married"),
            Kit("ind-anniv", "ANNIVERSARY_DATE", "Date of Anniversary", "Date", "Personal Details", false, "dd/mm/yyyy"),

            // Contact & IDs
            Af("ind-email", "PERSONAL_EMAIL", "Personal Mail ID", "Email", "Contact & Identity", false, "email@domain.com"),
            Af("ind-phone", "PHONE", "Contact No", "Phone", "Contact & Identity", true, "Mobile number"),
            Kit("ind-pan", "PAN_NUMBER", "PAN No", "Text", "Contact & Identity", isIndia, "ABCDE1234F", help: "Prefill from Identity Documents when available"),
            Kit("ind-aadhaar", "AADHAAR_NUMBER", "Aadhaar No", "Text", "Contact & Identity", isIndia, "12-digit Aadhaar"),
            Kit("ind-passport", "PASSPORT_NUMBER", "Passport No", "Text", "Contact & Identity", false, "Passport number"),
            Kit("ind-pp-place", "PASSPORT_PLACE_OF_ISSUE", "Passport Place of Issue", "Text", "Contact & Identity", false, "Place of issue"),
            Kit("ind-pp-issue", "PASSPORT_ISSUE_DATE", "Passport Date of Issue", "Date", "Contact & Identity", false, "dd/mm/yyyy"),
            Kit("ind-pp-exp", "PASSPORT_EXPIRY_DATE", "Passport Date of Expiry", "Date", "Contact & Identity", false, "dd/mm/yyyy"),

            // Addresses
            Af("ind-addr1", "ADDRESS_LINE_1", "Current Address Line 1", "Text", "Addresses", true, "Address line 1"),
            Af("ind-addr2", "ADDRESS_LINE_2", "Current Address Line 2", "Text", "Addresses", false, "Address line 2"),
            Af("ind-city", "CITY", "Current City", "Text", "Addresses", true, "City"),
            Af("ind-state", "STATE", "Current State", "Text", "Addresses", true, "State"),
            Af("ind-postal", "POSTAL_CODE", "Current Postal Code", "Text", "Addresses", true, "Postal code"),
            Af("ind-perm1", "PERM_ADDRESS_LINE_1", "Permanent Address Line 1", "Text", "Addresses", false, "Permanent address"),
            Af("ind-perm2", "PERM_ADDRESS_LINE_2", "Permanent Address Line 2", "Text", "Addresses", false, "Permanent address"),
            Af("ind-pcity", "PERM_CITY", "Permanent City", "Text", "Addresses", false, "City"),
            Af("ind-pstate", "PERM_STATE", "Permanent State", "Text", "Addresses", false, "State"),
            Af("ind-ppostal", "PERM_POSTAL_CODE", "Permanent Postal Code", "Text", "Addresses", false, "Postal code"),
            Kit("ind-emg-name", "EMERGENCY_CONTACT_NAME", "Emergency Contact Person", "Text", "Addresses", false, "Name", help: "Prefill from Registration emergency contacts"),
            Kit("ind-emg-phone", "EMERGENCY_CONTACT_PHONE", "Emergency Contact Number", "Phone", "Addresses", false, "Phone", help: "Prefill from Registration emergency contacts"),

            // Family / Education / Experience / References — repeatable templates; rows autofilled as arrays
            F("ind-fam-name", "DEPENDENT_NAME", "Name", "Text", "Family Details", true, "Full name", order++, helpText: "Autofilled family rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "family"),
            F("ind-fam-rel", "RELATIONSHIP", "Relationship", "Dropdown", "Family Details", false, "Select", order++, options: ["Father", "Mother", "Spouse", "Son", "Daughter", "Sibling", "Other"], helpText: "Autofilled family rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "family"),
            F("ind-fam-dob", "FAMILY_DOB", "Date of Birth", "Date", "Family Details", false, "dd/mm/yyyy", order++, helpText: "Autofilled family rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "family"),
            F("ind-fam-occ", "OCCUPATION", "Occupation", "Text", "Family Details", false, "Occupation", order++, helpText: "Autofilled family rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "family"),

            F("ind-edu-type", "QUALIFICATION", "Exam / Qualification", "Dropdown", "Educational Qualification", true, "Select", order++, options: ["SSLC", "HSC", "UG", "PG"], helpText: "Autofilled education rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "education"),
            F("ind-edu-inst", "INSTITUTION", "Institution", "Text", "Educational Qualification", true, "School / College / University", order++, helpText: "Autofilled education rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "education"),
            F("ind-edu-degree", "DEGREE", "Degree / Certificate", "Text", "Educational Qualification", false, "Degree", order++, helpText: "Autofilled education rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "education"),
            F("ind-edu-spec", "SPECIALISATION", "Area of Specialization", "Text", "Educational Qualification", false, "Major subjects", order++, helpText: "Autofilled education rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "education"),
            F("ind-edu-year", "END_YEAR", "Year of Passing", "Text", "Educational Qualification", true, "YYYY", order++, helpText: "Autofilled education rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "education"),
            F("ind-edu-pct", "PERCENTAGE", "Percentage / CGPA", "Text", "Educational Qualification", false, "e.g. 85%", order++, helpText: "Autofilled education rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "education"),
            Kit("ind-edu-mode", "STUDY_MODE", "Regular / Distance Learning", "Dropdown", "Educational Qualification", false, "Select", options: ["Regular", "Distance Learning"]),
            Kit("ind-edu-break", "EDUCATION_BREAK_REASON", "Reason for break (if any)", "TextArea", "Educational Qualification", false, "Explain any academic break"),

            F("ind-exp-org", "COMPANY_NAME", "Name of Organisation", "Text", "Professional Experience", true, "Employer", order++, helpText: "Autofilled experience rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "work_experience"),
            F("ind-exp-desig", "DESIGNATION", "Designation", "Text", "Professional Experience", false, "Designation", order++, helpText: "Autofilled experience rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "work_experience"),
            F("ind-exp-from", "START_DATE", "Period From", "Date", "Professional Experience", false, "dd/mm/yyyy", order++, helpText: "Autofilled experience rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "work_experience"),
            F("ind-exp-to", "END_DATE", "Period To", "Date", "Professional Experience", false, "dd/mm/yyyy", order++, helpText: "Autofilled experience rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "work_experience"),
            Kit("ind-exp-area", "AREA_OF_RESPONSIBILITY", "Area of Responsibility", "TextArea", "Professional Experience", false, "Key responsibilities"),
            F("ind-exp-ctc", "CTC", "Salary / CTC", "Text", "Professional Experience", false, "Annual CTC", order++, sensitive: true, helpText: "Autofilled experience rows from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "work_experience"),
            Kit("ind-exp-leave", "REASON_FOR_LEAVING", "Reason for leaving", "TextArea", "Professional Experience", false, "Reason for leaving"),

            F("ind-ref-name", "REFERENCE_NAME", "Name", "Text", "References", true, "Reference name", order++, helpText: "Autofilled references from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "references"),
            F("ind-ref-desig", "DESIGNATION", "Designation", "Text", "References", false, "Designation", order++, helpText: "Autofilled references from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "references"),
            F("ind-ref-org", "ORGANIZATION", "Organization", "Text", "References", false, "Organization", order++, helpText: "Autofilled references from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "references"),
            Kit("ind-ref-rel", "REFERENCE_RELATIONSHIP", "Relationship", "Text", "References", false, "Professional / Personal"),
            F("ind-ref-phone", "PHONE", "Contact No", "Phone", "References", false, "Phone", order++, helpText: "Autofilled references from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "references"),
            F("ind-ref-email", "EMAIL", "Email", "Email", "References", false, "Email", order++, helpText: "Autofilled references from Registration", readOnly: true, autofillFromStage: reg, autofillFromField: "references"),

            // Role & application (kit-only / assignment)
            Kit("ind-post", "POST_APPLIED_FOR", "Post Applied For", "Text", "Role & Application", true, "Role / position"),
            Kit("ind-desig-join", "JOINING_DESIGNATION", "Designation", "Text", "Role & Application", false, "Joining designation"),
            Kit("ind-division", "DIVISION", "Division", "Text", "Role & Application", false, "Division / department"),

            // Joining intent
            Af("ind-cctc", "CURRENT_CTC", "Current / Last Drawn Salary", "Text", "Joining Intent & Declaration", false, "Amount", sensitive: true),
            Af("ind-ectc", "EXPECTED_CTC", "Expected Salary", "Text", "Joining Intent & Declaration", false, "Amount", sensitive: true),
            Kit("ind-twowheeler", "OWNS_TWO_WHEELER", "Do you own a two-wheeler?", "Dropdown", "Joining Intent & Declaration", false, "Select", options: ["Yes", "No"]),
            Kit("ind-jointime", "TIME_TO_JOIN", "Time required for joining, if selected", "Text", "Joining Intent & Declaration", false, "e.g. 30 days"),
            Kit("ind-inspire", "INSPIRED_TO_JOIN", "What inspired you to join the AETRAM GROUP?", "TextArea", "Joining Intent & Declaration", false, "Your answer"),
            Kit("ind-leave-present", "REASON_LEAVING_PRESENT", "Reasons for leaving your present employment", "TextArea", "Joining Intent & Declaration", false, "Your answer"),
            Kit("ind-other-info", "OTHER_INFORMATION", "Any other information you wish to furnish", "TextArea", "Joining Intent & Declaration", false, "Optional"),
            Kit("ind-skills-train", "SKILLS_TRAINING", "Skills training / certification received", "TextArea", "Joining Intent & Declaration", false, "Training & certifications"),

            // Joining report
            Kit("ind-offer-date", "OFFER_LETTER_DATE", "Offer / Appointment Letter Date", "Date", "Joining Report / Offer Acceptance", false, "dd/mm/yyyy"),
            Kit("ind-join-date", "JOINING_DATE", "Date of Joining", "Date", "Joining Report / Offer Acceptance", true, "dd/mm/yyyy"),
            Kit("ind-join-time", "JOINING_TIME", "Joining Time", "Text", "Joining Report / Offer Acceptance", false, "e.g. 09:30 AM"),
            Kit("ind-join-as", "JOINING_AS", "Joining As (Designation)", "Text", "Joining Report / Offer Acceptance", false, "Designation"),
            Kit("ind-join-ack", "JOINING_TERMS_ACCEPTED", "I accept the offer terms and conditions", "Checkbox", "Joining Report / Offer Acceptance", true, null),

            // ID card
            // Employee code is allotted during Convert to employee — keep read-only on Induction.
            F("ind-emp-code", "EMPLOYEE_CODE", "Employee Code", "Text", "Employee ID Card Particulars", false, "Allotted by HR", order++,
                helpText: "Allotted by HR during Convert to employee", readOnly: true),
            Kit("ind-id-desig", "ID_CARD_DESIGNATION", "Designation (ID Card)", "Text", "Employee ID Card Particulars", false, "Designation"),
            Kit("ind-id-div", "ID_CARD_DIVISION", "Division (ID Card)", "Text", "Employee ID Card Particulars", false, "Division"),
            Kit("ind-id-addr", "ID_CARD_ADDRESS", "Address (ID Card)", "TextArea", "Employee ID Card Particulars", false, "Address for ID card"),
        };

        if (isIndia)
        {
            fields.AddRange(
            [
                Kit("ind-pf2-name", "PF_NOMINEE_NAME", "Nominee Name", "Text", "PF Form-2 Nomination", true, "Nominee full name"),
                Kit("ind-pf2-addr", "PF_NOMINEE_ADDRESS", "Nominee Address", "TextArea", "PF Form-2 Nomination", false, "Address"),
                Kit("ind-pf2-rel", "PF_NOMINEE_RELATIONSHIP", "Relationship with member", "Text", "PF Form-2 Nomination", true, "Relationship"),
                Kit("ind-pf2-dob", "PF_NOMINEE_DOB", "Nominee Date of Birth", "Date", "PF Form-2 Nomination", false, "dd/mm/yyyy"),
                Kit("ind-pf2-share", "PF_NOMINEE_SHARE_PERCENT", "Share of accumulation (%)", "Text", "PF Form-2 Nomination", false, "e.g. 100"),
                Kit("ind-pf2-guardian", "PF_NOMINEE_GUARDIAN", "Guardian (if nominee is minor)", "Text", "PF Form-2 Nomination", false, "Guardian name & address"),

                Kit("ind-pf11-prior-epf", "PRIOR_EPF_MEMBER", "Earlier member of EPF Scheme 1952?", "Dropdown", "PF Form-11 Declaration", true, "Select", options: ["Yes", "No"]),
                Kit("ind-pf11-prior-eps", "PRIOR_EPS_MEMBER", "Earlier member of EPS 1995?", "Dropdown", "PF Form-11 Declaration", true, "Select", options: ["Yes", "No"]),
                Kit("ind-pf11-uan", "UAN_NUMBER", "UAN", "Text", "PF Form-11 Declaration", false, "Universal Account Number"),
                Kit("ind-pf11-prev", "PREVIOUS_PF_MEMBER_ID", "Previous PF Member ID", "Text", "PF Form-11 Declaration", false, "Previous member ID"),
                Kit("ind-pf11-exit", "PREVIOUS_PF_EXIT_DATE", "Date of exit (previous member ID)", "Date", "PF Form-11 Declaration", false, "dd/mm/yyyy"),
                Kit("ind-pf11-scheme", "SCHEME_CERTIFICATE_NUMBER", "Scheme Certificate Number", "Text", "PF Form-11 Declaration", false, "If issued"),
                Kit("ind-pf11-ppo", "PPO_NUMBER", "Pension Payment Order (PPO) Number", "Text", "PF Form-11 Declaration", false, "If issued"),
                Kit("ind-pf11-iw", "INTERNATIONAL_WORKER", "International Worker?", "Dropdown", "PF Form-11 Declaration", false, "Select", options: ["Yes", "No"]),
                Kit("ind-pf11-bank", "BANK_ACCOUNT_NUMBER", "Bank Account Number (KYC)", "Text", "PF Form-11 Declaration", false, "Account number", sensitive: true),
                Kit("ind-pf11-ifsc", "IFSC_CODE", "IFSC Code (KYC)", "Text", "PF Form-11 Declaration", false, "IFSC"),
            ]);
        }

        var sectionNames = sectionConfigs.Select(s => s.Title).ToList();
        return (sectionNames, sectionConfigs, fields);
    }

    private static GobFormFieldDto F(
        string id,
        string code,
        string label,
        string fieldType,
        string section,
        bool required,
        string? placeholder,
        int sortOrder,
        IReadOnlyList<string>? options = null,
        double? min = null,
        double? max = null,
        bool sensitive = false,
        string? regexPattern = null,
        string? helpText = null,
        bool readOnly = false,
        string? defaultValue = null,
        string? conditionSummary = null,
        string? autofillFromStage = null,
        string? autofillFromField = null) =>
        new(
            Id: id,
            Code: code,
            Label: label,
            FieldType: fieldType,
            Section: section,
            Required: required,
            Enabled: true,
            CandidateEditable: !readOnly,
            HrEditable: true,
            ReadOnly: readOnly,
            Placeholder: placeholder,
            HelpText: helpText,
            DefaultValue: defaultValue,
            Options: options,
            Min: min,
            Max: max,
            MinLength: null,
            MaxLength: fieldType is "Text" or "TextArea" ? 500 : null,
            RegexPattern: regexPattern,
            ConditionSummary: conditionSummary,
            SortOrder: sortOrder,
            Sensitive: sensitive,
            AutofillFromStageCode: autofillFromStage,
            AutofillFromFieldCode: autofillFromField);
}
