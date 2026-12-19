#nullable enable
using System.Text.Json;
using Hrms.Entities.GlobalOnboarding;
using Hrms.Models.Onboarding;

namespace Hrms.Services.Implementation.GlobalOnboarding;

public sealed record StarterCountrySeed(
    string CountryCode,
    string CountryName,
    string RegionLabel,
    string DefaultPackCode,
    string DefaultPackName,
    string DefaultPackDescription,
    IReadOnlyList<StarterStageSeed> Stages);

public sealed record StarterStageSeed(
    string StageCode,
    string Name,
    string Description,
    string StageType,
    string Category,
    string IconKey,
    bool IsMandatory,
    bool IsConditional,
    string? ConditionSummary,
    bool CandidateVisible,
    string StageOwner,
    string Instructions,
    string ConfigJson = "{}");

public sealed record StarterTemplateSeed(
    string TemplateCode,
    string Name,
    string Description,
    string CountryCode,
    string CountryName,
    string CategoryLabel,
    IReadOnlyList<StarterStageSeed> Stages);

public static class GlobalOnboardingStarterData
{
    public static IReadOnlyList<StarterStageSeed> GenericStarterStages { get; } =
    [
        Stage("CANDIDATE_REGISTRATION", "Candidate Registration", "Capture personal details, emergency contacts, and onboarding profile", "Form", "Candidate Data", "user-plus", true, false, null, true, "Candidate", "Complete personal, contact, and bank onboarding details."),
        Stage("IDENTITY_DOCUMENTS", "Identity Documents", "Collect & verify national ID, passport, and address proof", "Document Upload", "Documents", "id-card", true, false, null, true, "Candidate", "Upload government-issued identification and address proof."),
        Stage("INDUCTION", "Induction", "Schedule company orientation, policies, and induction checklist", "Induction", "Enablement", "book-open", true, false, null, true, "HR Admin", "Assign orientation schedule and company handbook."),
        Stage("FINAL_CHECKLIST", "Final Checklist", "Confirm all pre-joining and Day-1 milestones before activation", "Final Checklist", "Completion", "list-checks", true, false, null, false, "HR Admin", "Complete final readiness sign-off."),
    ];

    public static IReadOnlyList<StarterTemplateSeed> Templates =>
    [
        new(
            TemplateCode: "INDIA_STARTER",
            Name: "India Starter Pack",
            Description: "Standard flow for India hires",
            CountryCode: "IN",
            CountryName: "India",
            CategoryLabel: "Regional Starter",
            Stages: FindCountry("IN")!.Stages),
        new(
            TemplateCode: "UAE_STARTER",
            Name: "UAE Starter Pack",
            Description: "Standard flow for UAE hires",
            CountryCode: "AE",
            CountryName: "UAE",
            CategoryLabel: "Regional Starter",
            Stages: FindCountry("AE")!.Stages),
        new(
            TemplateCode: "GENERIC_STARTER",
            Name: "Generic Starter Pack",
            Description: "A flexible, global onboarding flow",
            CountryCode: "GL",
            CountryName: "Global",
            CategoryLabel: "Global Starter",
            Stages: GenericStarterStages),
    ];

    public static StarterTemplateSeed? FindTemplate(string templateCode) =>
        Templates.FirstOrDefault(t => t.TemplateCode.Equals(templateCode.Trim(), StringComparison.OrdinalIgnoreCase));
    public static IReadOnlyList<GobStageLibraryItem> BuildStageLibrary() =>
    [
        Lib("CUSTOM_STEP", "Custom Step", "Create a tailored onboarding stage with custom fields and rules", "Custom", "Custom Step", "sliders", false, true, "HR Admin", false, true, 1),
        Lib("DOCUMENT_UPLOAD", "Document Upload", "Collect and verify identity, tax, or policy documents", "Documents", "Document Upload", "file-text", true, true, "Candidate", false, true, 2),
        Lib("VERIFICATION_CHECK", "Verification / Check", "Run credit, identity, reference, or background checks", "Verification", "Verification / Check", "shield-check", true, false, "BGV Team", false, true, 3),
        Lib("APPROVAL", "Approval", "Route stage output for HR, hiring manager, or leadership sign-off", "Governance", "Approval", "check-circle", true, false, "HR Manager", false, true, 4),
        Lib("TASK", "Task", "Assign an internal operational checklist item to HR, IT, or Admin", "Operations", "Task", "clipboard-check", true, false, "HR Ops", false, true, 5),
        Lib("INTEGRATION", "Integration", "Trigger an external webhook, HRMS sync, or vendor check", "Automation", "Integration", "plug", false, false, "System", false, true, 6),
        Lib("FORM", "Form", "Capture structured personal, bank, statutory, or nomination data", "Candidate Data", "Form", "file-spreadsheet", true, true, "Candidate", false, true, 7),
        Lib("EMPLOYMENT", "Employment", "Collect prior employment history, experience, and relieving letters", "Candidate Data", "Employment", "briefcase", true, false, "HR Admin", false, false, 8),
        Lib("EDUCATION", "Education", "Collect academic qualification records and degree certificates", "Candidate Data", "Education", "graduation-cap", true, false, "HR Admin", false, false, 9),
        Lib("COMPLIANCE", "Compliance", "Perform statutory, legal, sanctions, and policy compliance checks", "Verification", "Compliance", "shield", true, false, "Compliance Team", false, false, 10),
        Lib("BACKGROUND_VERIFICATION", "Background Verification", "Execute end-to-end employment, address, and criminal BGV checks", "Verification", "Background Verification", "scan-search", true, false, "BGV Team", false, false, 11),
        Lib("POLICIES", "Policies", "Read and acknowledge company policies (India candidate flow)", "Enablement", "Policies", "scroll-text", true, true, "Candidate", false, false, 12),
        Lib("VIDEOS", "Videos", "Watch mandatory orientation videos (India candidate flow)", "Enablement", "Videos", "video", true, true, "Candidate", false, false, 13),
        Lib("QUIZ", "Quiz", "Complete induction assessment quiz (India candidate flow)", "Enablement", "Quiz", "clipboard-check", true, true, "Candidate", false, false, 14),
        Lib("INDUCTION", "Induction", "Schedule company orientation, policies, videos, and induction checklist", "Enablement", "Induction", "book-open", true, true, "HR Admin", false, false, 15),
        Lib("PHOTO_CAPTURE", "Photo Capture", "Capture live candidate webcam photo or upload headshot for employee profile & ID badge", "Candidate Data", "Photo Capture", "user-plus", true, true, "Candidate", false, false, 16),
        Lib("ESIGN", "eSign", "Capture candidate handwritten signature via draw canvas or signature image upload", "Completion", "eSign", "file-text", true, true, "Candidate", false, false, 17),
        Lib("PAYROLL_SETUP", "Payroll Setup", "Capture bank details, WPS/IBAN or tax regime, and payroll activation", "Finance", "Payroll Setup", "wallet", true, false, "Payroll Team", false, false, 18),
        Lib("IT_INFRASTRUCTURE", "IT / Infrastructure", "Provision corporate email, laptop, SSO access, and security tools", "Operations", "IT / Infrastructure", "laptop", true, false, "IT Admin", false, false, 19),
        Lib("ADMINISTRATION", "Administration", "Prepare access badge, seating, welcome kit, and office onboarding", "Operations", "Administration", "building", true, false, "Admin Team", false, false, 20),
        Lib("FINAL_CHECKLIST", "Acknowledgement", "Confirm final candidate declaration and all pre-joining requirements before activation", "Completion", "Final Checklist", "list-checks", true, true, "HR Admin", false, false, 21),
    ];

    public static IReadOnlyList<StarterCountrySeed> Countries { get; } =
    [
        new(
            CountryCode: "IN",
            CountryName: "India",
            RegionLabel: "South Asia",
            DefaultPackCode: "GOB-IN-DEFAULT",
            DefaultPackName: "India Standard Candidate Onboarding",
            DefaultPackDescription: "Default India candidate onboarding: Registration, Identity, Education/Experience references, CIBIL, Policies/Videos/Quiz, Induction Kit, Photo, eSign, and Acknowledgement.",
            Stages:
            [
                Stage("CANDIDATE_REGISTRATION", "Candidate Registration", "Capture candidate personal details, education, experience, skills, bank & tax, and emergency contacts", "Form", "Candidate Data", "user-plus", true, false, null, true, "Candidate", "Complete your personal details across Basic Info, Contact, Address, Other, Family, References, Education, Experience, Skills, Bank & Tax, and Emergency Contacts."),
                Stage("IDENTITY_DOCUMENTS", "Identity Documents", "Collect & verify Aadhaar, PAN, Passport, UAN, Visa, Resume, Government ID, and Bank details", "Document Upload", "Documents", "id-card", true, false, null, true, "Candidate", "Enter Aadhaar and PAN numbers (and Passport/UAN/Visa if applicable) and upload clear copies (PDF, JPG, PNG, DOC, DOCX, max 5 MB)."),
                Stage("CREDIT_CHECK_CIBIL", "Credit Check (CIBIL)", "Upload CIBIL credit report for India hiring verification", "Verification / Check", "Verification", "gauge", true, true, "Applies to India roles per credit score threshold (>= 700 or MD exception)", true, "Candidate", "Upload your recent CIBIL credit report (PDF/JPG/PNG). Give verification consent, then submit — HR will review the score and complete clearance."),
                Stage("POLICIES", "Policies", "Read and acknowledge company policies", "Policies", "Enablement", "scroll-text", true, false, null, true, "Candidate", "Read and acknowledge all mandatory company policies."),
                Stage("VIDEOS", "Videos", "Watch mandatory orientation videos", "Videos", "Enablement", "video", true, false, null, true, "Candidate", "Watch all mandatory orientation videos to the required threshold."),
                Stage("QUIZ", "Quiz", "Complete the induction assessment quiz", "Quiz", "Enablement", "clipboard-check", true, false, null, true, "Candidate", "Pass the induction assessment quiz."),
                Stage("INDUCTION", "Induction", "Induction Kit forms (autofill from Registration) plus completion acknowledgement — Policies / Videos / Quiz remain separate stages", "Induction", "Enablement", "book-open", true, false, null, true, "Candidate", "Complete Induction Kit details (personal/education autofilled from Registration) and confirm joining / statutory declarations."),
                Stage("PHOTO_CAPTURE", "Photo Capture", "Capture live webcam photo or upload a recent headshot for your employee profile", "Photo Capture", "Candidate Data", "user-plus", true, false, null, true, "Candidate", "Capture a live photo using your camera or upload a clear recent photograph (JPG, PNG, WEBP, max 5 MB)."),
                Stage("ESIGN", "eSign", "Draw or upload your handwritten signature to certify onboarding declarations", "eSign", "Completion", "file-text", true, false, null, true, "Candidate", "Draw your signature below or upload a clear signature image (PNG, JPEG, WEBP, max 5 MB)."),
                Stage("FINAL_CHECKLIST", "Acknowledgement", "Review all completed onboarding steps and submit final declaration & acknowledgement", "Final Checklist", "Completion", "list-checks", true, false, null, true, "Candidate", "Review your completed onboarding details and confirm that the information provided is accurate and complete."),
            ]),
        new(
            CountryCode: "AE",
            CountryName: "UAE",
            RegionLabel: "Middle East (GCC)",
            DefaultPackCode: "GOB-AE-DEFAULT",
            DefaultPackName: "UAE Standard Candidate Onboarding",
            DefaultPackDescription: "Default UAE candidate onboarding: Registration, Identity, optional AECB, Induction Kit, and candidate completion stages.",
            Stages:
            [
                Stage("CANDIDATE_REGISTRATION", "Candidate Registration", "Capture candidate personal details, education, experience, visa status, and UAE location", "Form", "Candidate Data", "user-plus", true, false, null, true, "Candidate", "Capture candidate profile, education, experience, nationality, Inside/Outside UAE status, and emergency contacts."),
                Stage("IDENTITY_DOCUMENTS", "Identity Documents", "Collect Passport (6+ months validity), UAE Visa, Emirates ID & photo", "Document Upload", "Documents", "id-card", true, false, null, true, "Candidate", "Upload passport cover/first/last pages, white-background photo, visa copy, and Emirates ID."),
                Stage("AECB_OPTIONAL", "AECB – Optional", "Run Al Etihad Credit Bureau check when required by role policy", "Verification / Check", "Verification", "gauge", false, true, "Optional — required only for finance, treasury, or regulated UAE roles", false, "Compliance Team", "Request candidate consent and record AECB credit bureau clearance when applicable."),
                Stage("INDUCTION", "Induction", "Induction Kit forms (autofill from Registration) with policies / videos / quiz acknowledgement", "Induction", "Enablement", "book-open", true, false, null, true, "Candidate", "Complete Induction Kit details (autofilled from Registration) and orientation acknowledgements."),
            ]),
    ];

    public static StarterCountrySeed? FindCountry(string countryCode) =>
        Countries.FirstOrDefault(c => c.CountryCode.Equals(countryCode.Trim(), StringComparison.OrdinalIgnoreCase));

    private static GobStageLibraryItem Lib(
        string code,
        string name,
        string description,
        string category,
        string stageType,
        string iconKey,
        bool defaultMandatory,
        bool defaultCandidateVisible,
        string defaultOwner,
        bool defaultConditional,
        bool allowMultiple,
        int sortOrder) => new()
        {
            PublicId = Guid.NewGuid(),
            Code = code,
            Name = name,
            Description = description,
            Category = category,
            StageType = stageType,
            IconKey = iconKey,
            DefaultMandatory = defaultMandatory,
            DefaultCandidateVisible = defaultCandidateVisible,
            DefaultOwner = defaultOwner,
            DefaultConditional = defaultConditional,
            AllowMultiple = allowMultiple,
            SortOrder = sortOrder,
            DefaultConfigJson = "{}",
            IsSystem = true,
            IsActive = true,
            IsDeleted = false,
            CreatedDate = DateTime.UtcNow,
        };

    private static readonly JsonSerializerOptions StarterJsonOptions = new(JsonSerializerDefaults.Web);

    public static GobStructuredStageConfigDto BuildStarterStageConfig(
        string countryCode,
        string stageCode,
        string? instructions = null,
        string? stageType = null)
    {
        var cc = countryCode.Trim().ToUpperInvariant();
        var sc = stageCode.Trim().ToUpperInvariant();
        var resolvedStageType = !string.IsNullOrWhiteSpace(stageType)
            ? stageType
            : InferStageTypeFromCode(sc);

        IReadOnlyList<GobDocumentRequirementDto> docs = (cc, sc) switch
        {
            (_, "OFFER_ROLLOUT") =>
            [
                new("doc-offer-letter", "OFFER_LETTER", "Employment Offer Letter", "Formal employment offer document and CTC breakup", "Pre-Offer", true, true, "Always", false, true, false, false, false, true, false, false, true, "HR Admin", false, ["PDF"], 10, 1, 1, "HR uploads the approved offer letter PDF for candidate review.", 1),
            ],
            ("IN", "CANDIDATE_REGISTRATION") =>
            [
                new("doc-reg-edu-cert", "EDUCATION_CERTIFICATE", "Education Certificate", "SSLC, HSC, UG/PG degree certificates or consolidated mark sheets", "Education", true, true, "Always", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 5, "Upload your academic certificates and mark sheets (PDF, JPG, PNG, DOC, DOCX, max 5 MB).", 1),
                new("doc-reg-emp-relieving", "EXPERIENCE_RELIEVING", "Relieving Letter / Experience Letter", "Relieving or experience letter from prior employer(s) (skip if fresher)", "Employment", true, false, "If Experienced", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 0, 5, "Upload relieving / experience letters from prior employers (optional for freshers).", 2),
                new("doc-reg-emp-payslips", "LAST_PAYSLIPS", "Last 3 Months Payslips", "Last 3 months salary slips from most recent employer (optional)", "Employment", true, false, "If Experienced", true, true, true, false, false, false, false, false, false, "HR Admin", false, ["PDF", "JPG", "PNG"], 5, 0, 3, "Optional unless requested by HR.", 3),
            ],
            ("AE", "CANDIDATE_REGISTRATION") =>
            [
                new("doc-reg-edu-degree", "DEGREE_CERTIFICATE", "Degree / Qualification Certificate (Attested where required)", "Highest degree or diploma certificate with MOFA/embassy attestation as required by UAE policy", "Education", true, true, "Always", true, true, true, false, false, true, false, false, true, "HR Admin", true, ["PDF", "JPG", "PNG"], 10, 1, 5, "Upload attested degree certificate or provisional certificate.", 1),
                new("doc-reg-emp-exp", "EXPERIENCE_CERTIFICATE", "Experience Certificate", "Experience letter confirming employment tenure and role", "Employment", true, false, "If Experienced", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload experience certificates from prior employers.", 2),
            ],
            (_, "CANDIDATE_REGISTRATION") =>
            [
                new("doc-reg-edu-degree", "DEGREE_CERTIFICATE", "Degree Certificates", "Highest degree or diploma certificate", "Education", true, true, "Always", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 1, 5, "Upload final degree certificate or provisional certificate.", 1),
                new("doc-reg-emp-exp", "EXPERIENCE_CERTIFICATE", "Experience Certificate", "Experience letter confirming employment tenure and role", "Employment", true, false, "If Experienced", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload experience certificates from prior employers.", 2),
            ],
            ("IN", "IDENTITY_DOCUMENTS") =>
            [
                new("doc-in-aadhaar", "AADHAAR_COPY", "Aadhaar Copy", "Government-issued 12-digit Aadhaar identity card copy", "Identity", true, true, "Always", true, true, false, true, true, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 2, "Upload clear copy of Aadhaar Card (PDF, JPG, PNG, DOC, DOCX, max 5 MB).", 1),
                new("doc-in-pan-copy", "PAN_COPY", "PAN Copy", "Permanent Account Number (PAN) copy issued by Income Tax Department", "Tax & Identity", true, true, "Always", true, true, false, false, true, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 1, "Ensure PAN number and name are clearly visible.", 2),
                new("doc-in-passport", "PASSPORT_COPY", "Passport Copy", "Valid passport copy (required if Passport Number is provided)", "Travel & Identity", true, false, "If Passport Number Provided", true, true, false, true, true, true, true, true, false, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 0, 2, "Upload passport front and back if Passport Number is entered.", 3, null, "PASSPORT_NUMBER"),
                new("doc-in-uan", "UAN_COPY", "UAN Copy", "EPFO Universal Account Number card / passbook copy (required if UAN is provided)", "Statutory", true, false, "If UAN Provided", true, true, false, false, true, false, false, false, false, "Payroll Team", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 0, 1, "Required when UAN is entered.", 4, null, "UAN_NUMBER"),
                new("doc-in-visa", "VISA_DOCUMENT", "Visa Document", "Valid work visa or OCI document (required if Visa Number is provided)", "Immigration", true, false, "If Visa Number Provided", true, true, false, false, true, true, true, true, false, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 0, 2, "Required when Visa Number is entered.", 5, null, "VISA_NUMBER"),
                new("doc-in-resume", "RESUME", "Resume", "Updated candidate resume / curriculum vitae", "Employment", true, true, "Always", true, true, false, false, false, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 1, "Upload latest resume / CV.", 6),
                new("doc-in-govid", "GOVERNMENT_ID", "Government ID", "Government-issued photo identification proof", "Identity", true, true, "Always", true, true, false, true, false, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 2, "Upload government photo ID (Aadhaar, Driving Licence, Voter ID, or Passport).", 7),
                new("doc-in-pancard", "PAN_CARD", "PAN Card", "PAN Card scan for payroll & statutory tax onboarding", "Tax & Identity", true, true, "Always", true, true, false, false, true, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 1, "Upload PAN Card scan.", 8),
                new("doc-in-bank", "BANK_DETAILS", "Bank details", "Cancelled cheque or bank passbook / statement showing account number & IFSC", "Finance", true, true, "Always", true, true, false, false, false, false, false, false, true, "Payroll Team", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 2, "Upload cancelled cheque or bank statement with IFSC & account number.", 9),
            ],
            ("AE", "IDENTITY_DOCUMENTS") =>
            [
                new("doc-ae-pp-cover", "PASSPORT_COVER", "Passport – Cover Page", "Passport front cover page", "Identity", true, true, "Always", true, true, false, false, false, false, false, false, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 1, 1, "Upload a clear colour scan of the passport cover.", 1),
                new("doc-ae-pp-first", "PASSPORT_FIRST", "Passport – First Page (Personal Details)", "Bio-data page with passport number and expiry (minimum 6 months validity per UAE policy)", "Identity", true, true, "Always", true, true, false, false, true, true, true, true, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 1, 1, "Passport must be valid for at least 6 months.", 2, 6, null),
                new("doc-ae-pp-last", "PASSPORT_LAST", "Passport – Last Page", "Last page with address/parent details where applicable", "Identity", true, true, "Always", true, true, false, false, false, false, false, false, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 1, 1, "Upload clear colour scan of passport last page.", 3),
                new("doc-ae-photo", "PHOTOGRAPH", "Passport Size Photograph", "White background recent colour photograph", "Identity", true, true, "Always", true, true, false, false, false, false, false, false, true, "HR Admin", false, ["JPG", "PNG"], 2, 1, 1, "White background, high resolution.", 4),
                new("doc-ae-visa", "VISA_COPY", "UAE Visa Copy", "Current UAE residence/visit visa or entry permit", "Immigration", true, true, "If Visa Type != None", true, true, false, false, true, true, true, true, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 1, 2, "Upload valid UAE visa page or e-visa PDF.", 5),
                new("doc-ae-eid", "EMIRATES_ID", "Emirates ID (EID)", "Front and back of Emirates ID if already resident", "Identity", true, false, "Optional (If Available)", true, true, false, true, true, true, true, true, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 0, 2, "Upload front and back if currently holding an Emirates ID.", 6),
                new("doc-ae-pcc", "MOFA_PCC", "MOFA-attested PCC", "Police Clearance Certificate attested by MOFA", "Compliance", true, false, "If Visa Type = Tourist/Visit OR Candidate Location = Outside UAE", true, true, false, false, true, true, false, false, true, "Compliance Team", true, ["JPG", "PNG", "PDF"], 5, 0, 2, "Required for outside-UAE hires or tourist/visit visa holders.", 7),
            ],
            (_, "IDENTITY_DOCUMENTS") =>
            [
                new("doc-gl-id", "NATIONAL_ID", "Government Photo ID", "Valid government-issued photo identification", "Identity", true, true, "Always", true, true, false, true, true, true, true, true, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 1, 2, "Upload clear front and back scans.", 1),
                new("doc-gl-address", "ADDRESS_PROOF", "Residential Address Proof", "Recent utility bill or official address statement", "Identity", true, true, "Always", true, true, false, false, false, false, false, false, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 1, 1, "Must be dated within 90 days.", 2),
            ],
            ("AE", "EDUCATION") =>
            [
                new("doc-edu-degree", "DEGREE_CERTIFICATE", "Degree / Qualification Certificate (Attested where required)", "Highest degree or diploma certificate with MOFA/embassy attestation as required by UAE policy", "Education", true, true, "Always", true, true, true, false, false, true, false, false, true, "HR Admin", true, ["PDF", "JPG", "PNG"], 10, 1, 5, "Upload attested degree certificate or provisional certificate.", 1),
                new("doc-edu-marks", "MARK_SHEETS", "Academic Mark Sheets / Transcripts", "Consolidated or semester mark sheets", "Education", true, false, "If Applicable", true, true, true, false, false, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload consolidated academic transcripts.", 2),
                new("doc-edu-other", "SUPPORTING_CERTIFICATES", "Other Supporting Certificates (Optional)", "Professional certifications or equivalency letters", "Education", true, false, "Optional", true, true, true, false, false, false, false, false, false, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Optional certifications or MOFA equivalency letters.", 3),
            ],
            ("IN", "EDUCATION") =>
            [
                new("doc-edu-cert", "EDUCATION_CERTIFICATE", "Education Certificate", "SSLC, HSC, UG/PG degree certificates or consolidated mark sheets", "Education", true, true, "Always", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 1, 5, "Upload your academic certificates and mark sheets (PDF, JPG, PNG, DOC, DOCX, max 5 MB).", 1),
            ],
            (_, "EDUCATION") =>
            [
                new("doc-edu-degree", "DEGREE_CERTIFICATE", "Degree Certificates", "Highest degree or diploma certificate", "Education", true, true, "Always", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 1, 5, "Upload final degree certificate or provisional certificate.", 1),
                new("doc-edu-marks", "MARK_SHEETS", "Marksheets / Transcripts", "SSLC, HSC, and university consolidated mark sheets", "Education", true, false, "If Applicable", true, true, true, false, false, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload consolidated mark sheets if available.", 2),
                new("doc-edu-other", "SUPPORTING_CERTIFICATES", "Other Supporting Certificates (Optional)", "Diploma, specialization, or professional certificates", "Education", true, false, "Optional", true, true, true, false, false, false, false, false, false, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload any additional supporting academic certificates.", 3),
            ],
            ("IN", "EMPLOYMENT") =>
            [
                new("doc-emp-relieving", "EXPERIENCE_RELIEVING", "Relieving Letter / Experience Letter", "Relieving or experience letter from prior employer(s) (skip if fresher)", "Employment", true, false, "If Experienced", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG", "DOC", "DOCX"], 5, 0, 5, "Upload relieving / experience letters from prior employers (optional for freshers).", 1),
                new("doc-emp-payslips", "LAST_PAYSLIPS", "Last 3 Months Payslips", "Last 3 months salary slips from most recent employer (optional)", "Employment", true, false, "If Experienced", true, true, true, false, false, false, false, false, false, "HR Admin", false, ["PDF", "JPG", "PNG"], 5, 0, 3, "Optional unless requested by HR.", 2),
            ],
            (_, "EMPLOYMENT") =>
            [
                new("doc-emp-exp", "EXPERIENCE_CERTIFICATE", "Experience Certificate", "Experience letter confirming employment tenure and role", "Employment", true, false, "If Experienced", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload experience certificates from prior employers.", 1),
                new("doc-emp-relieving", "RELIEVING_LETTER", "Relieving Letter", "Formal relieving letter from most recent employer", "Employment", true, false, "If Experienced", true, true, true, false, false, true, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload relieving letter from your previous employer.", 2),
                new("doc-emp-payslips", "LAST_PAYSLIPS", "Recent Payslips (Last 3 Months)", "Last 3 months salary slips from most recent employer", "Employment", true, false, "If Experienced", true, true, true, false, false, false, false, false, false, "HR Admin", false, ["PDF"], 10, 0, 3, "Optional unless requested by HR.", 3),
            ],
            (_, "INDUCTION") =>
            [
                new("doc-ind-photo", "INDUCTION_PHOTO", "Passport Photograph", "Recent passport-size photograph for Induction Kit / ID card", "Identity", true, true, "Always", true, true, false, false, false, false, false, false, true, "HR Admin", false, ["JPG", "PNG", "PDF"], 5, 1, 2, "Upload a recent passport-size photograph.", 1),
                new("doc-ind-offer-ack", "OFFER_ACK_COPY", "Offer / Appointment Acknowledgement Copy", "Signed acknowledgement copy of offer / appointment letter", "Joining", true, true, "Always", true, true, false, false, false, false, false, false, true, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 1, 1, "Upload signed offer acknowledgement copy.", 2),
                new("doc-ind-dob", "DOB_PROOF", "Date of Birth Proof", "SSLC mark sheet or birth certificate copy", "Identity", true, false, "If Available", true, true, false, false, false, false, false, false, false, "HR Admin", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Upload DOB proof if not already provided.", 3),
            ],
            ("IN", "CREDIT_CHECK_CIBIL") =>
            [
                new("doc-cibil-report", "CIBIL_REPORT", "CIBIL Credit Report (PDF)", "Official TransUnion CIBIL credit report uploaded by candidate or HR prior to clearance", "Credit", true, true, "Always", true, true, false, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 1, 2, "Upload your recent CIBIL credit report (PDF/image). HR may also upload on your behalf.", 1),
                new("doc-cibil-md", "CIBIL_MD_APPROVAL", "CIBIL MD Approval (Exception)", "Signed Managing Director exception approval document required when approving CIBIL with Exception", "Credit", true, false, "Required for Exception", false, true, false, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Mandatory HR upload when recording CIBIL decision as Exception.", 2),
            ],
            ("AE", "AECB_OPTIONAL") =>
            [
                new("doc-aecb-report", "AECB_REPORT", "AECB Credit Report (PDF)", "Official Al Etihad Credit Bureau (AECB) report uploaded by candidate or HR prior to clearance", "Credit", true, false, "Before AECB Clearance", true, true, false, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Upload your recent AECB credit report (PDF/image). HR may also upload on your behalf.", 1),
                new("doc-aecb-md", "AECB_MD_APPROVAL", "AECB MD Approval (Exception)", "Signed Managing Director exception approval document required when approving AECB with Exception", "Credit", true, false, "Required for Exception", false, true, false, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Mandatory HR upload when recording AECB decision as Exception.", 2),
            ],
            (_, "AECB_OPTIONAL") =>
            [
                new("doc-aecb-report", "AECB_REPORT", "AECB Credit Report (PDF)", "Official Al Etihad Credit Bureau (AECB) report uploaded by candidate or HR prior to clearance", "Credit", true, false, "Before AECB Clearance", true, true, false, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Upload your recent AECB credit report (PDF/image). HR may also upload on your behalf.", 1),
                new("doc-aecb-md", "AECB_MD_APPROVAL", "AECB MD Approval (Exception)", "Signed Managing Director exception approval document required when approving AECB with Exception", "Credit", true, false, "Required for Exception", false, true, false, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Mandatory HR upload when recording AECB decision as Exception.", 2),
            ],
            (_, "COMPLIANCE") =>
            [
                new("doc-comp-evidence", "COMPLIANCE_EVIDENCE", "Compliance Screening Evidence (Internal)", "Sanctions, PEP, or statutory screening audit attachment", "Compliance", true, false, "Internal Evidence", false, true, true, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Attach authorized compliance screening evidence for audit trail.", 1),
                new("doc-comp-md", "COMPLIANCE_MD_APPROVAL", "Compliance MD Approval (Exception)", "Signed Managing Director exception approval document required when recording Compliance as Exception", "Compliance", true, false, "Required for Exception", false, true, false, false, false, false, false, false, false, "Compliance Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Mandatory HR upload when recording Compliance decision as Exception.", 2),
            ],
            (_, "BACKGROUND_VERIFICATION") =>
            [
                new("doc-bgv-evidence", "BGV_REPORT_EVIDENCE", "BGV Verification Report / Supporting Document", "BGV vendor report or candidate clarification attachment", "Verification", true, false, "If Applicable", true, true, true, false, false, false, false, false, false, "BGV Team", false, ["PDF", "JPG", "PNG"], 10, 0, 5, "Upload supporting verification evidence if requested.", 1),
                new("doc-bgv-md", "BGV_MD_APPROVAL", "BGV MD Approval (Exception)", "Signed Managing Director exception approval document required when recording BGV as Exception", "Verification", true, false, "Required for Exception", false, true, false, false, false, false, false, false, false, "BGV Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Mandatory HR upload when recording BGV decision as Exception.", 2),
            ],
            (_, "PCC_CONDITIONAL") =>
            [
                new("doc-pcc-cert", "MOFA_PCC", "MOFA-Attested Police Clearance Certificate", "Police clearance certificate attested by MOFA", "Compliance", true, true, "Conditional", true, true, false, false, true, true, true, true, true, "Compliance Team", true, ["PDF", "JPG", "PNG"], 10, 1, 2, "Upload valid attested Police Clearance Certificate.", 1),
            ],
            (_, "PAYROLL_SETUP") =>
            [
                new("doc-pay-iban", "PAYROLL_BANK_PROOF", cc == "AE" ? "UAE IBAN Confirmation Letter / Cancelled Cheque" : "Cancelled Cheque / Bank Proof", "Bank proof verifying IBAN or account number for payroll activation", "Finance", true, false, "If Applicable", false, true, false, false, false, false, false, false, false, "Payroll Team", false, ["PDF", "JPG", "PNG"], 10, 0, 2, "Attach IBAN letter or bank verification proof.", 1),
            ],
            (_, "PROTECTION") =>
            [
                new("doc-prot-iloe", "INSURANCE_ILOE_CERTIFICATE", "Medical Insurance & ILOE Certificate (Optional)", "UAE statutory medical insurance card and ILOE certificate", "Benefits & Protection", true, false, "If Applicable", false, true, true, false, true, true, true, true, false, "HR Ops", false, ["PDF", "JPG", "PNG"], 10, 0, 3, "Attach active insurance / ILOE confirmation documents.", 1),
            ],
            _ => [],
        };

        var (sections, sectionConfigs, fields) = BuildStarterForms(cc, sc);
        var capabilities = BuildStarterCapabilities(cc, sc);
        var conditions = BuildStarterConditions(cc, sc);
        var approvals = BuildStarterApprovals(sc);
        var validationRules = BuildStarterValidationRules(cc, sc);

        var baseConfig = new GobStructuredStageConfigDto(
            SchemaVersion: 1,
            Basic: new GobStageBasicSettingsDto(
                AllowMultipleUploads: docs.Count > 0,
                RequireHrReview: sc is not ("OFFER_ACCEPTANCE" or "INDUCTION"),
                CandidateEditable: sc is "OFFER_ACCEPTANCE" or "CANDIDATE_REGISTRATION" or "IDENTITY_DOCUMENTS" or "CREDIT_CHECK_CIBIL" or "EDUCATION" or "EMPLOYMENT" or "POLICIES" or "VIDEOS" or "QUIZ" or "INDUCTION" or "PHOTO_CAPTURE" or "ESIGN" or "PCC_CONDITIONAL" or "FINAL_CHECKLIST",
                HrEditable: true,
                Priority: sc is "FINAL_CHECKLIST" or "COMPLIANCE" or "BACKGROUND_VERIFICATION" or "CREDIT_CHECK_CIBIL" ? "High" : "Normal",
                MandatoryMode: sc is "CREDIT_CHECK_CIBIL" or "AECB_OPTIONAL" or "PCC_CONDITIONAL" ? "Conditional" : "Mandatory"),
            Documents: docs,
            FormFields: fields,
            FormSections: sections,
            FormSectionConfigs: sectionConfigs,
            ValidationRules: validationRules,
            Conditions: conditions,
            Dependencies: new GobStageDependencyDto("Sequential", [], "Completed", null, null),
            Approvals: approvals,
            Instructions: new GobStageInstructionsDto(
                BeforeStage: null,
                DuringStage: instructions,
                AfterSubmission: "Thank you! HR will review your submission and notify you if any clarification is needed.",
                UploadInstructions: docs.Count > 0 ? "Upload clear colour scans in JPG, PNG, or PDF format." : null,
                InternalHrNotes: sc is "CREDIT_CHECK_CIBIL" or "AECB_OPTIONAL"
                    ? "External credit bureau provider API is not connected. Authorized Compliance reviewers must conduct manual verification and record the outcome or exception."
                    : null),
            DocumentRules: new GobStageDocumentRulesDto(docs.Count > 0, 5, ["JPG", "PNG", "PDF"]),
            CompletionCriteria: new GobStageCompletionCriteriaDto(
                Mode: "AllRequired",
                RequireAllMandatoryFields: fields.Any(f => f.Required),
                RequireAllMandatoryDocuments: docs.Any(d => d.Mandatory),
                RequireDocumentApproval: docs.Any(d => d.Mandatory),
                RequireHrReview: sc is not ("OFFER_ACCEPTANCE" or "INDUCTION"),
                RequireApprovalGate: approvals.ApprovalRequired,
                RequireCandidateAcknowledgement: capabilities.Acknowledgement?.Enabled == true || capabilities.Policies?.Enabled == true,
                RequireVideoWatched: capabilities.Videos?.Enabled == true,
                RequireQuizPass: capabilities.Quiz?.Enabled == true,
                MinQuizScorePercent: capabilities.Quiz?.Enabled == true ? capabilities.Quiz.PassingScorePercent : null,
                AllowOptionalStageSkip: true,
                AllowExceptionOverride: true),
            Capabilities: capabilities);

        var explicitActivities = GlobalOnboardingLegacyMappingAdapter.BuildExplicitStarterActivities(sc, resolvedStageType, baseConfig);
        return baseConfig with { Activities = explicitActivities };
    }

    private static string InferStageTypeFromCode(string sc) => sc switch
    {
        "SHORTLISTING" or "OFFER_ACCEPTANCE" => "Approval",
        "OFFER_ROLLOUT" or "IDENTITY_DOCUMENTS" or "PCC_CONDITIONAL" => "Document Upload",
        "CANDIDATE_REGISTRATION" => "Form",
        "EDUCATION" => "Education",
        "EMPLOYMENT" => "Employment",
        "CREDIT_CHECK_CIBIL" or "AECB_OPTIONAL" => "Verification / Check",
        "COMPLIANCE" or "PROTECTION" => "Compliance",
        "BACKGROUND_VERIFICATION" => "Background Verification",
        "POLICIES" => "Policies",
        "VIDEOS" => "Videos",
        "QUIZ" => "Quiz",
        "INDUCTION" => "Induction",
        "PHOTO_CAPTURE" => "Photo Capture",
        "ESIGN" => "eSign",
        "EMPLOYEE_ID" => "Integration",
        "IT_INFRASTRUCTURE" => "IT / Infrastructure",
        "ADMINISTRATION" => "Administration",
        "PAYROLL_SETUP" => "Payroll Setup",
        "FINAL_CHECKLIST" => "Final Checklist",
        _ => "Form",
    };

    private static GobPoliciesCapabilityDto BuildDefaultPoliciesCapability() => new(
        Enabled: true,
        Required: true,
        Order: 1,
        RequireSequentialReading: false,
        AcknowledgementWording: "I confirm that I have read, understood, and agree to comply with this company policy.",
        Policies:
        [
            new("pol-code-conduct", "Code of Conduct & Workplace Ethics", "1.0", "Governance", "All employees are expected to uphold integrity, mutual respect, anti-harassment standards, and ethical business conduct across all global offices.", true, true, 3, 1),
            new("pol-infosec", "Information Security & Data Privacy Policy", "1.0", "Security", "Protect company, customer, and employee confidential data. Never share credentials, store PII on unauthorized devices, or bypass MFA/security controls.", true, true, 3, 2),
            new("pol-wellness", "Employee Wellness & Flexible Work Guide (Optional)", "1.0", "Culture", "Overview of wellness benefits, hybrid collaboration norms, and learning allowances available to team members.", false, false, 0, 3),
        ]);

    private static GobVideosCapabilityDto BuildDefaultVideosCapability(bool requirePoliciesFirst) => new(
        Enabled: true,
        Required: true,
        Order: 1,
        RequirePoliciesFirst: requirePoliciesFirst,
        Videos:
        [
            new("vid-welcome", "Welcome to AETRAM – Culture & Values", "Leadership welcome and overview of company mission, values, and workplace expectations.", "https://www.youtube.com/watch?v=aqz-KE-bpKQ", 120, 80, true, 1),
            new("vid-security", "Workplace Security & Compliance Essentials", "Mandatory briefing on security hygiene, reporting incidents, and compliance obligations.", "https://www.youtube.com/watch?v=aqz-KE-bpKQ", 150, 80, true, 2),
        ]);

    private static GobQuizCapabilityDto BuildDefaultQuizCapability(bool requirePoliciesFirst, bool requireVideosFirst) => new(
        Enabled: true,
        Required: true,
        Order: 1,
        Title: "Global Onboarding Induction Assessment",
        Description: "Verify your understanding of company policies, data security, and workplace ethics.",
        PassingScorePercent: 75,
        MaxAttempts: 3,
        TimeLimitMinutes: 15,
        RequirePoliciesFirst: requirePoliciesFirst,
        RequireVideosFirst: requireVideosFirst,
        AllowHrOverride: true,
        Questions:
        [
            new("q-1", "What should you do if you suspect a data security or phishing incident?", ["Ignore it", "Report immediately to IT Security / Compliance", "Forward it to personal email", "Post it on public chat"], 1, "All suspected incidents must be reported immediately to IT Security / Compliance."),
            new("q-2", "Are employees permitted to share their corporate account passwords with teammates?", ["Yes, within the same team", "Only with a manager", "Never — credentials are strictly personal", "Only during onboarding"], 2, "Credentials must never be shared with anyone."),
            new("q-3", "Which value anchors our workplace Code of Conduct?", ["Integrity and mutual respect", "Informal undocumented exceptions", "Bypassing approvals for speed", "Sharing confidential client files"], 0, "Integrity and mutual respect are foundational to our Code of Conduct."),
            new("q-4", "When must mandatory onboarding policies be acknowledged?", ["After first payroll cycle", "Before completing Induction and Day-1 activation", "Only on request", "After 6 months"], 1, "Mandatory policies must be read and acknowledged before completing Induction."),
        ]);

    private static GobConditionGroupDto BuildStarterConditions(string cc, string sc) => sc switch
    {
        "CREDIT_CHECK_CIBIL" => new GobConditionGroupDto("AND",
            [new GobConditionRuleDto("cond-in-cibil", "Country", "Equals", "IN")],
            "Applies to India onboarding packs according to role credit check policy."),
        "AECB_OPTIONAL" => new GobConditionGroupDto("AND",
            [new GobConditionRuleDto("cond-ae-aecb", "Country", "Equals", "AE")],
            "Optional conditional check for regulated UAE roles."),
        "PCC_CONDITIONAL" => new GobConditionGroupDto("AND",
            [new GobConditionRuleDto("cond-ae-pcc", "Country", "Equals", "AE")],
            "Applies to UAE candidates where Tourist/Visit visa or Outside-UAE condition is met."),
        _ => new GobConditionGroupDto("AND", [], null),
    };

    private static GobStageApprovalDto BuildStarterApprovals(string sc) => sc switch
    {
        "SHORTLISTING" => new GobStageApprovalDto(true, "Sequential", true, true, true, true, "Talent Acquisition",
            [new GobApprovalStepDto("apr-ta", 1, "Talent Acquisition", null, 2)]),
        "OFFER_ROLLOUT" => new GobStageApprovalDto(true, "Sequential", true, true, true, true, "HR Admin",
            [new GobApprovalStepDto("apr-offer", 1, "HR Admin", null, 2)]),
        "COMPLIANCE" => new GobStageApprovalDto(true, "Sequential", true, true, true, true, "Compliance Team",
            [new GobApprovalStepDto("apr-comp", 1, "Compliance Team", null, 3)]),
        "BACKGROUND_VERIFICATION" => new GobStageApprovalDto(true, "Sequential", true, true, true, true, "BGV Team",
            [new GobApprovalStepDto("apr-bgv", 1, "BGV Team", null, 5)]),
        "FINAL_CHECKLIST" => new GobStageApprovalDto(true, "Sequential", true, true, true, true, "HR Admin",
            [new GobApprovalStepDto("apr-final", 1, "HR Admin", null, 2)]),
        _ => new GobStageApprovalDto(false, "Sequential", true, true, true, true, "HR Admin", []),
    };

    private static IReadOnlyList<GobValidationRuleDto> BuildStarterValidationRules(string cc, string sc) => [];

    private static (IReadOnlyList<string> Sections, IReadOnlyList<GobFormSectionConfigDto> SectionConfigs, IReadOnlyList<GobFormFieldDto> Fields)
        BuildStarterForms(string cc, string sc)
    {
        if (sc == "CANDIDATE_REGISTRATION")
            return GlobalOnboardingLegacyMappingAdapter.BuildLegacyPersonalRegistrationForm(cc);

        if (cc == "IN" && sc == "IDENTITY_DOCUMENTS")
            return GlobalOnboardingLegacyMappingAdapter.BuildIndiaIdentityForm();

        if (sc == "EDUCATION")
            return GlobalOnboardingLegacyMappingAdapter.BuildLegacyEducationForm(cc);

        if (sc == "EMPLOYMENT")
            return GlobalOnboardingLegacyMappingAdapter.BuildLegacyEmploymentForm();

        if (sc == "PAYROLL_SETUP")
            return GlobalOnboardingLegacyMappingAdapter.BuildPayrollSetupForm(cc);

        if (sc == "INDUCTION")
            return GlobalOnboardingLegacyMappingAdapter.BuildInductionKitForm(cc);

        return (["General"], [new("sec-gen", "general", "General", null, false, 0, 1, true, null, 1)], []);
    }

    private static GobStageCapabilitiesConfigDto BuildStarterCapabilities(string cc, string sc)
    {
        return sc switch
        {
            "SHORTLISTING" => new GobStageCapabilitiesConfigDto(
                Tasks: new GobTasksCapabilityDto(true, true, 1,
                    [
                        new("tsk-short-review", "SHORTLIST_REVIEW", "Verify Interview Feedback & Shortlist Readiness", "Confirm hiring manager selection and role fit prior to offer rollout", "Talent Acquisition", false, true, 1, false, 1),
                        new("tsk-short-budget", "BUDGET_APPROVAL", "Confirm Requisition & Compensation Band Approval", "Verify approved headcount and compensation range", "Talent Acquisition", false, true, 1, false, 2),
                    ])),

            "OFFER_ROLLOUT" => new GobStageCapabilitiesConfigDto(
                Tasks: new GobTasksCapabilityDto(true, true, 1,
                    [
                        new("tsk-offer-prep", "OFFER_PREPARE", "Prepare Compensation Structure & Offer Letter", "Generate country-compliant offer terms and salary annexure", "HR Admin", false, true, 2, false, 1),
                        new("tsk-offer-issue", "OFFER_ISSUE", "Obtain Offer Approval & Issue Offer to Candidate", "Release approved offer package to candidate", "HR Admin", false, true, 1, false, 2),
                    ])),

            "OFFER_ACCEPTANCE" => new GobStageCapabilitiesConfigDto(
                ESign: new GobESignCapabilityDto(true, true, 1, "Employment Offer Acceptance", "Review your employment offer terms and digitally sign to confirm acceptance.", "By typing my legal name and submitting below, I confirm acceptance of the employment offer.", false, "Candidate"),
                Acknowledgement: new GobAcknowledgementCapabilityDto(true, true, 2, "Offer Terms Acknowledgement", "I acknowledge the joining date, compensation structure, and onboarding terms.", true, true, ["I confirm my expected date of joining.", "I understand that final onboarding is subject to verification."])),

            "CANDIDATE_REGISTRATION" => cc == "IN"
                ? new GobStageCapabilitiesConfigDto()
                : new GobStageCapabilitiesConfigDto(
                    Photo: new GobPhotoCapabilityDto(true, false, 1, true, true, ["JPG", "JPEG", "PNG"], 5, "Upload a recent passport-style headshot against a plain light background."),
                    Acknowledgement: new GobAcknowledgementCapabilityDto(true, true, 2, "Candidate Profile Declaration", "I declare that the personal, contact, address, family, emergency contact, and bank details provided are accurate and complete.", true, true, ["All personal and emergency contact information is accurate."])),

            "PHOTO_CAPTURE" => new GobStageCapabilitiesConfigDto(
                Photo: new GobPhotoCapabilityDto(true, true, 1, true, true, ["JPG", "JPEG", "PNG", "WEBP"], 5, "Capture a live photo using your webcam or upload a clear recent headshot (JPG, PNG, WEBP, max 5 MB).")),

            "ESIGN" => new GobStageCapabilitiesConfigDto(
                ESign: new GobESignCapabilityDto(true, true, 1, "Candidate Onboarding eSign", "Draw your handwritten signature below or upload a clear signature image (PNG, JPEG, WEBP, max 5 MB).", "I hereby certify that this signature represents my legal onboarding acknowledgement.", false, "Candidate")),

            // India candidate flow uses dedicated POLICIES / VIDEOS / QUIZ stages.
            "POLICIES" => new GobStageCapabilitiesConfigDto(
                Policies: BuildDefaultPoliciesCapability()),

            "VIDEOS" => new GobStageCapabilitiesConfigDto(
                Videos: BuildDefaultVideosCapability(requirePoliciesFirst: false)),

            "QUIZ" => new GobStageCapabilitiesConfigDto(
                Quiz: BuildDefaultQuizCapability(requirePoliciesFirst: false, requireVideosFirst: false)),

            "INDUCTION" => cc == "IN"
                ? new GobStageCapabilitiesConfigDto(
                    Acknowledgement: new GobAcknowledgementCapabilityDto(
                        true, true, 1,
                        "Induction Kit & Policy Declaration",
                        "I confirm that Induction Kit details are accurate and that I have completed / will complete mandatory policies, orientation videos, and the induction assessment.",
                        true, true,
                        [
                            "Personal, education, and experience details autofilled from Registration are correct.",
                            "I accept the Email / Internet usage policy terms.",
                            "I confirm authenticity of Induction Kit declarations including PF nominations where applicable.",
                        ]))
                : new GobStageCapabilitiesConfigDto(
                    Policies: BuildDefaultPoliciesCapability(),
                    Videos: BuildDefaultVideosCapability(requirePoliciesFirst: true),
                    Quiz: BuildDefaultQuizCapability(requirePoliciesFirst: true, requireVideosFirst: true),
                    Acknowledgement: new GobAcknowledgementCapabilityDto(
                        true, true, 4,
                        "Induction Kit & Completion Declaration",
                        "I confirm Induction Kit details are accurate and that I completed mandatory orientation policies, videos, and assessment.",
                        true, true,
                        [
                            "Autofilled Registration details on the Induction Kit are correct.",
                            "I accept company Email / Internet policy terms.",
                        ])),

            "CREDIT_CHECK_CIBIL" or "AECB_OPTIONAL" => new GobStageCapabilitiesConfigDto(
                Verification: new GobVerificationCapabilityDto(
                    Enabled: true,
                    Required: true,
                    Order: 1,
                    ProviderType: "Manual",
                    ProviderName: cc == "AE" ? "AECB (Al Etihad Credit Bureau)" : "CIBIL Credit Bureau",
                    RequireCandidateConsent: true,
                    ConsentText: "I consent to the configured credit verification check where required for my role.",
                    AllowExceptionOverride: true,
                    Checks:
                    [
                        new(
                            "chk-credit",
                            "CREDIT_REPORT",
                            cc == "AE" ? "AECB Credit Report Verification" : "CIBIL Score Verification",
                            "Credit",
                            true,
                            cc == "AE"
                                ? "Extract AECB score from uploaded report and evaluate CMA eligibility rules (≥700 / 0 clear)."
                                : "Extract CIBIL score from uploaded report and evaluate configured eligibility rules.",
                            AutoClearMinScore: 700m,
                            AllowZeroScoreClear: true,
                            RequireMdApprovalOnException: true,
                            BlockEmployeeConversion: cc != "AE",
                            ScoreRules: cc == "AE"
                                ? GobCreditScoreEligibilityEvaluator.DefaultUaeCmaRules()
                                : GobCreditScoreEligibilityEvaluator.DefaultIndiaCibilRules()),
                    ],
                    ScreeningKinds: null,
                    RequireMdApprovalForException: true,
                    EnforceCountryConvertGate: true,
                    CibilRuleEngine: cc == "AE" ? null : CibilEligibilityRuleEvaluator.DefaultIndiaEngine(700m)),
                Tasks: new GobTasksCapabilityDto(true, true, 2,
                    [
                        new("tsk-credit-manual", "MANUAL_BUREAU_REVIEW", cc == "AE" ? "Conduct Manual AECB Review & Record Decision" : "Conduct Manual CIBIL Review & Record Decision", "Verify credit report via authorized offline/manual bureau process and record clearance or MD exception.", "Compliance Team", false, true, 3, false, 1),
                    ]),
                Integration: new GobIntegrationCapabilityDto(true, false, 3, "CreditBureauProvider", cc == "AE" ? "AECB Report Extraction + CMA Rules" : "CIBIL Report Extraction + Rule Engine", "Hybrid", "PDF report extraction runs on upload; eligibility is evaluated from configured score rules.")),

            "COMPLIANCE" => new GobStageCapabilitiesConfigDto(
                Verification: new GobVerificationCapabilityDto(true, true, 1, "Manual", "Corporate Compliance", false, null, true,
                    [
                        new("chk-pep", "PEP_SCREENING", "PEP Screening", "Compliance", true, "Verify politically exposed person screening via authorized compliance process.", null, false, true, cc != "AE"),
                        new("chk-sanctions", "SANCTIONS_SCREENING", "Global Sanctions Screening", "Compliance", true, "Verify global sanctions & watchlist clearance.", null, false, true, cc != "AE"),
                        new("chk-stat", "STATUTORY_CHECK", cc == "AE" ? "MOHRE & UAE Legal Verification" : "Legal & E-Court Statutory Verification", "Compliance", true, "Complete applicable statutory and legal compliance review.", null, false, true, cc != "AE"),
                    ],
                    ScreeningKinds: ["PEP", "EcourtAdvance", "EcourtIndividual"],
                    RequireMdApprovalForException: true,
                    EnforceCountryConvertGate: true),
                Tasks: new GobTasksCapabilityDto(true, true, 2,
                    [
                        new("tsk-comp-review", "COMPLIANCE_SIGN_OFF", "Complete Compliance Review & Record Decision", "Review screening evidence and record compliance approval, rejection, or documented exception.", "Compliance Team", false, true, 2, false, 1),
                    ])),

            "BACKGROUND_VERIFICATION" => new GobStageCapabilitiesConfigDto(
                Verification: new GobVerificationCapabilityDto(true, true, 1, "Manual", "BGV Verification (Manual / Vendor Adapter)", true, "I authorize background verification of my identity, address, education, and employment history.", true,
                    [
                        new("chk-bgv-id", "BGV_IDENTITY", "Identity & Address Verification", "BGV", true, "Validate government identity and residential address records.", null, false, true, true),
                        new("chk-bgv-edu", "BGV_EDUCATION", "Education Verification", "BGV", true, "Validate highest qualification and transcripts.", null, false, true, true),
                        new("chk-bgv-emp", "BGV_EMPLOYMENT", "Employment & Reference Verification", "BGV", true, "Validate prior employment tenure and professional references.", null, false, true, true),
                    ],
                    ScreeningKinds: ["EcourtIndividual"],
                    RequireMdApprovalForException: true,
                    EnforceCountryConvertGate: true),
                Tasks: new GobTasksCapabilityDto(true, true, 2,
                    [
                        new("tsk-bgv-initiate", "BGV_INITIATE_REVIEW", "Initiate BGV Case & Resolve Discrepancies", "Track verification checks, review any discrepancies, and record BGV decision.", "BGV Team", false, true, 5, false, 1),
                    ])),

            "PCC_CONDITIONAL" => new GobStageCapabilitiesConfigDto(
                Verification: new GobVerificationCapabilityDto(true, true, 1, "Manual", "UAE MOFA PCC Verification", false, null, true,
                    [
                        new("chk-pcc-mofa", "PCC_MOFA_VERIFY", "Verify MOFA-Attested Police Clearance Certificate", "Compliance", true, "Confirm authenticity and attestation stamp on candidate PCC document."),
                    ])),

            "IT_INFRASTRUCTURE" => new GobStageCapabilitiesConfigDto(
                Tasks: new GobTasksCapabilityDto(true, true, 1,
                    [
                        new("tsk-it-email", "EMAIL_SETUP", "Email Setup", "Create corporate email address, mailbox, and MFA credentials", "IT Admin", false, true, 2, false, 1),
                        new("tsk-it-laptop", "LAPTOP_ALLOCATION", "Laptop Allocation", "Provision and configure company laptop with MDM enrollment", "IT Admin", false, true, 3, true, 2),
                        new("tsk-it-software", "SOFTWARE_ACCESS", "Software Access", "Assign required productivity and role-specific software licenses", "IT Admin", false, true, 2, false, 3),
                        new("tsk-it-system", "SYSTEM_ACCESS", "System Access", "Provision SSO, HRMS, repository, and business application accounts", "IT Admin", false, true, 2, false, 4),
                        new("tsk-it-vpn", "VPN_SETUP", "VPN Setup", "Configure remote VPN access profile and verify connectivity", "IT Admin", false, true, 2, false, 5),
                        new("tsk-it-security", "SECURITY_SETUP", "Security Setup", "Confirm endpoint protection, disk encryption, and security baseline", "IT Admin", false, true, 2, false, 6),
                        new("tsk-it-asset", "ASSET_ALLOCATION", "Asset Allocation", "Record issued hardware serial numbers and accessories in asset log", "IT Admin", false, true, 2, false, 7),
                    ])),

            "ADMINISTRATION" => new GobStageCapabilitiesConfigDto(
                Tasks: new GobTasksCapabilityDto(true, true, 1,
                    [
                        new("tsk-adm-idcard", "ID_CARD", "ID Card", "Prepare physical employee ID card and photo badge", "Admin Team", false, true, 2, false, 1),
                        new("tsk-adm-workspace", "WORKSPACE", "Workspace", "Allocate office floor zone and team seating neighborhood", "Admin Team", false, true, 2, false, 2),
                        new("tsk-adm-desk", "DESK", "Desk", "Confirm desk readiness, docking setup, and power/network checks", "Admin Team", false, true, 2, false, 3),
                        new("tsk-adm-facilities", "FACILITIES", "Facilities", "Arrange locker, parking, or facility amenities as applicable", "Admin Team", false, false, 2, false, 4),
                        new("tsk-adm-welcomekit", "WELCOME_KIT", "Welcome Kit", "Prepare Day-1 branded welcome kit and joining handbook", "Admin Team", false, true, 2, false, 5),
                        new("tsk-adm-access", "OFFICE_ACCESS", "Office Access", "Activate biometric / RFID door access permissions", "Admin Team", false, true, 2, false, 6),
                        new("tsk-adm-visiting", "VISITING_CARD", "Visiting Card (If Applicable)", "Order printed visiting cards for client-facing roles", "Admin Team", false, false, 3, false, 7),
                    ])),

            "PAYROLL_SETUP" => new GobStageCapabilitiesConfigDto(
                Tasks: new GobTasksCapabilityDto(true, true, 1,
                    [
                        new("tsk-pay-bank", "BANK_VALIDATE", cc == "AE" ? "Verify UAE IBAN & Bank Details" : "Verify Bank Account & IFSC", "Validate salary payout details before payroll activation", "Payroll Team", false, true, 2, false, 1),
                        new("tsk-pay-stat", "STATUTORY_SETUP", cc == "AE" ? "Configure WPS Routing & MOHRE Payroll Profile" : "Configure PF / ESI / Tax Regime", "Prepare payroll record without premature payroll generation", "Payroll Team", false, true, 2, false, 2),
                    ]),
                Integration: new GobIntegrationCapabilityDto(true, false, 2, "PayrollSetup", "HRMS Payroll Module", "OnApproval", "Routes validated bank & statutory setup to existing HRMS Payroll module after approval.")),

            "PROTECTION" => new GobStageCapabilitiesConfigDto(
                Tasks: new GobTasksCapabilityDto(true, true, 1,
                    [
                        new("tsk-prot-ins", "MEDICAL_INSURANCE", "UAE Medical Insurance Enrollment", "Enroll eligible employee under mandatory UAE medical insurance plan", "HR Ops", false, true, 3, false, 1),
                        new("tsk-prot-iloe", "ILOE_REGISTRATION", "ILOE Statutory Protection Verification", "Verify Involuntary Loss of Employment (ILOE) registration according to eligibility", "HR Ops", false, true, 3, false, 2),
                        new("tsk-prot-other", "PROTECTION_SIGN_OFF", "Confirm Employee Protection Compliance", "Record protection policy confirmation and coverage effective date", "HR Ops", false, true, 2, false, 3),
                    ])),

            "EMPLOYEE_ID" => new GobStageCapabilitiesConfigDto(
                Tasks: new GobTasksCapabilityDto(true, true, 1,
                    [
                        new("tsk-empid-gen", "EMP_ID_GENERATE", "Generate Unique Employee ID & Validate Format", "Allocate unique HRMS Employee ID according to company numbering format", "HR Ops", false, true, 1, false, 1),
                        new("tsk-empid-link", "EMP_RECORD_LINK", "Convert & Link Approved Candidate in HRMS", "Execute existing HRMS employee conversion without creating duplicate records", "HR Ops", false, true, 1, false, 2),
                    ]),
                Integration: new GobIntegrationCapabilityDto(true, true, 2, "EmployeeIdProvisioning", "HRMS Employee Conversion", "OnApproval", "Provisions Employee ID via existing HRMS Employee Conversion after final approval gate.")),

            "FINAL_CHECKLIST" => new GobStageCapabilitiesConfigDto(
                Acknowledgement: new GobAcknowledgementCapabilityDto(
                    Enabled: true,
                    Required: true,
                    Order: 2,
                    Title: cc == "IN" ? "Acknowledgement & Declaration" : "Final Onboarding Declaration & Acknowledgement",
                    StatementText: cc == "IN"
                        ? "I confirm that the information provided is accurate and complete."
                        : "I confirm that all information, identity records, qualifications, employment history, and onboarding declarations submitted across my onboarding stages are true, accurate, and complete.",
                    RequireTypedName: true,
                    RequireCheckbox: true,
                    ChecklistItems:
                    [
                        "I confirm that the information provided is accurate and complete.",
                        "I understand that false or misleading information may result in revocation of my offer or employment.",
                    ])),

            _ => new GobStageCapabilitiesConfigDto(),
        };
    }

    public static string SerializeStarterConfig(string countryCode, string stageCode, string? instructions = null, string? stageType = null) =>
        JsonSerializer.Serialize(BuildStarterStageConfig(countryCode, stageCode, instructions, stageType), StarterJsonOptions);

    private static StarterStageSeed Stage(
        string stageCode,
        string name,
        string description,
        string stageType,
        string category,
        string iconKey,
        bool isMandatory,
        bool isConditional,
        string? conditionSummary,
        bool candidateVisible,
        string stageOwner,
        string instructions) => new(
            stageCode,
            name,
            description,
            stageType,
            category,
            iconKey,
            isMandatory,
            isConditional,
            conditionSummary,
            candidateVisible,
            stageOwner,
            instructions);
}
