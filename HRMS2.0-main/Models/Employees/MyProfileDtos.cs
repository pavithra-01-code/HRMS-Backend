namespace Hrms.Models.Employees;

public sealed record MyProfileDto(
    bool IsLinked,
    bool CanEdit,
    bool CanEditHrFields,
    ProfileHeaderDto? Header,
    PersonalProfileDto? Personal,
    ProfessionalProfileDto? Professional,
    int CompletionPercent,
    IReadOnlyList<ProfileSectionCompletionDto> Completion);

public sealed record ProfileHeaderDto(
    Guid Id,
    string FullName,
    string Initials,
    string? PhotoUrl,
    bool PhotoIsLocal,
    string EmployeeCode,
    DateOnly JoinDate,
    string? Designation,
    string? Department,
    string? Location,
    string? EmploymentStatus,
    string? EmploymentType);

public sealed record PersonalProfileDto(
    string FirstName,
    string? MiddleName,
    string LastName,
    string? Email,
    string? PersonalEmail,
    string? Phone,
    string? WorkPhone,
    string? WorkExtension,
    DateOnly? DateOfBirth,
    string? Gender,
    string? MaritalStatus,
    string? Nationality,
    string? BloodGroup,
    DateOnly? WeddingAnniversary,
    string? FatherOrSpouseName,
    string? PhotoUrl,
    AddressDto PresentAddress,
    bool SameAsPresentAddress,
    AddressDto PermanentAddress);

public sealed record AddressDto(
    string? Line1,
    string? Line2,
    string? City,
    string? State,
    string? PostalCode,
    string? Country);

public sealed record ProfessionalProfileDto(
    string EmployeeCode,
    Guid? DepartmentId,
    string? DepartmentName,
    Guid? DesignationId,
    string? DesignationName,
    Guid? BranchId,
    string? BranchName,
    Guid? ShiftId,
    string? ShiftName,
    string? Location,
    Guid? ReportingManagerId,
    string? ReportingManagerName,
    Guid? SecondaryManagerId,
    string? SecondaryManagerName,
    DateOnly JoinDate,
    DateOnly? ConfirmationDate,
    DateOnly? ProbationEndDate,
    DateOnly? TerminationDate,
    string EmploymentType,
    string EmploymentStatus,
    bool IsActive);

public sealed record ProfileSectionCompletionDto(
    string Key,
    string Label,
    int Percent,
    IReadOnlyList<string> Pending);

public sealed record UpdateMyProfileDto(
    string FirstName,
    string? MiddleName,
    string LastName,
    string? Email,
    string? PersonalEmail,
    string? Phone,
    string? WorkPhone,
    string? WorkExtension,
    DateOnly? DateOfBirth,
    string? Gender,
    string? MaritalStatus,
    string? Nationality,
    string? BloodGroup,
    DateOnly? WeddingAnniversary,
    string? FatherOrSpouseName,
    string? PhotoUrl,
    AddressDto PresentAddress,
    bool SameAsPresentAddress,
    AddressDto PermanentAddress,
    Guid? DepartmentId,
    Guid? DesignationId,
    Guid? BranchId,
    Guid? ShiftId,
    string? Location,
    Guid? ReportingManagerId,
    Guid? SecondaryManagerId,
    DateOnly? JoinDate,
    DateOnly? ConfirmationDate,
    DateOnly? ProbationEndDate,
    string? EmploymentType,
    string? EmploymentStatus,
    bool? IsActive);

public sealed record ProfileLookupsDto(
    IReadOnlyList<LookupOptionDto> Departments,
    IReadOnlyList<LookupOptionDto> Designations,
    IReadOnlyList<LookupOptionDto> Branches,
    IReadOnlyList<LookupOptionDto> Shifts,
    IReadOnlyList<LookupOptionDto> Managers);

public sealed record LookupOptionDto(Guid Id, string Name);

public sealed record LanguageDto(string Name, bool Read, bool Write, bool Speak);

public sealed record IdentityProfileDto(
    bool CanEdit,
    string? AadhaarNumber,
    string? PanNumber,
    string? UanNumber,
    string? PassportNumber,
    DateOnly? PassportIssueDate,
    DateOnly? PassportExpiryDate,
    string? VisaNumber,
    DateOnly? VisaExpiryDate,
    IReadOnlyList<LanguageDto> Languages);

public sealed record SaveIdentityDto(
    string? AadhaarNumber,
    string? PanNumber,
    string? UanNumber,
    string? PassportNumber,
    DateOnly? PassportIssueDate,
    DateOnly? PassportExpiryDate,
    string? VisaNumber,
    DateOnly? VisaExpiryDate,
    IReadOnlyList<LanguageDto>? Languages);

public sealed record BankProfileDto(
    bool CanEdit,
    string? AccountHolderName,
    string? BankName,
    string? Branch,
    string? AccountType,
    string? AccountNumber,
    string? Ifsc,
    string? TaxId);

public sealed record SaveBankDto(
    string? AccountHolderName,
    string? BankName,
    string? Branch,
    string? AccountType,
    string? AccountNumber,
    string? Ifsc,
    string? TaxId);

public sealed record ExperienceDto(
    Guid Id,
    string CompanyName,
    string JobTitle,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsCurrent,
    decimal? LastCtc,
    string? ReasonForLeaving,
    string? DocumentUrl,
    string? Responsibilities);

public sealed record SaveExperienceDto(
    string CompanyName,
    string JobTitle,
    DateOnly StartDate,
    DateOnly? EndDate,
    bool IsCurrent,
    decimal? LastCtc,
    string? ReasonForLeaving,
    string? DocumentUrl,
    string? Responsibilities);

public sealed record EducationDto(
    Guid Id,
    string Qualification,
    string Institution,
    string? FieldOfStudy,
    short? StartYear,
    short? EndYear,
    string? GradeOrScore);

public sealed record SaveEducationDto(
    string Qualification,
    string Institution,
    string? FieldOfStudy,
    short? StartYear,
    short? EndYear,
    string? GradeOrScore);

public sealed record SkillDto(
    Guid Id,
    string SkillName,
    string SkillCategory,
    string ProficiencyLevel,
    decimal? YearsOfExperience,
    DateOnly? LastAssessedDate);

public sealed record SaveSkillDto(
    string SkillName,
    string? SkillCategory,
    string? ProficiencyLevel,
    decimal? YearsOfExperience,
    DateOnly? LastAssessedDate);

public sealed record TrainingDto(
    Guid Id,
    string CertificationName,
    string? IssuingBody,
    string? CertificateNumber,
    DateOnly IssueDate,
    DateOnly? ExpiryDate,
    string Status,
    string? DocumentUrl);

public sealed record SaveTrainingDto(
    string CertificationName,
    string IssuingBody,
    string? CertificateNumber,
    DateOnly IssueDate,
    DateOnly? ExpiryDate,
    string? Status,
    string? DocumentUrl);

public sealed record DependentDto(
    Guid Id,
    string DependentName,
    string Relationship,
    DateOnly? DateOfBirth,
    string? Gender,
    string? ContactPhone,
    bool IsNominee);

public sealed record SaveDependentDto(
    string DependentName,
    string Relationship,
    DateOnly? DateOfBirth,
    string? Gender,
    string? ContactPhone,
    bool IsNominee);

public sealed record ReferenceDto(
    Guid Id,
    string ReferenceType,
    string ReferenceName,
    string? Organization,
    string? Designation,
    string? Phone,
    string? Email,
    int? YearsKnown);

public sealed record SaveReferenceDto(
    string? ReferenceType,
    string ReferenceName,
    string? Organization,
    string? Designation,
    string Phone,
    string? Email,
    int? YearsKnown);

public sealed record DocumentDto(
    Guid Id,
    string DocumentType,
    string DocumentName,
    DateOnly? ExpiryDate,
    string? FileUrl,
    string? Notes);

public sealed record SaveDocumentDto(
    string DocumentType,
    string DocumentName,
    string? FileUrl,
    DateOnly? ExpiryDate,
    string? Notes);

public sealed record ContactDto(
    Guid Id,
    string ContactName,
    string Relationship,
    string Phone,
    string? AlternatePhone,
    string? Email,
    string? Address,
    bool IsPrimary);

public sealed record SaveContactDto(
    string ContactName,
    string Relationship,
    string Phone,
    string? AlternatePhone,
    string? Email,
    string? Address,
    bool IsPrimary);

public sealed record HistoryDto(
    string ChangeType,
    DateOnly EffectiveDate,
    string? Remarks,
    DateTime LoggedAt);
